using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// place_detail_component: list or place view-specific families (detail components, generic annotation symbols)
    /// at a point, or along a line for line-based detail components.
    /// </summary>
    public class PlaceDetailComponentCommand : ExtendedCommandBase
    {
        public override string CommandName => "place_detail_component";
        public PlaceDetailComponentCommand(UIApplication uiApp) : base(uiApp, "Place Detail Component") { }

        private static readonly BuiltInCategory[] Cats =
        {
            BuiltInCategory.OST_DetailComponents,
            BuiltInCategory.OST_GenericAnnotation
        };

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "place").ToLowerInvariant();
            string search = X.Str(p, "search");

            if (action == "list")
            {
                var types = Symbols(doc)
                    .Where(s => search == null
                        || s.FamilyName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                        || s.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(s => new
                    {
                        typeId = X.L(s.Id),
                        family = s.FamilyName,
                        type = s.Name,
                        category = X.CatName(s),
                        lineBased = s.Family.FamilyPlacementType == FamilyPlacementType.CurveBasedDetail
                    })
                    .OrderBy(s => s.family).ThenBy(s => s.type).Take(300).ToList();
                return X.Ok($"{types.Count} detail component / annotation types", types);
            }

            var view = X.ViewOrActive(app, p);
            if (view is View3D) return X.Fail("Detail components cannot be placed in 3D views.");
            var symbol = ResolveSymbol(doc, p);

            var loc = X.Pt(p["location"]) ?? throw new ArgumentException("location {x,y} (mm) is required");
            var plane = X.ViewPlane(view);
            loc = X.ProjectToPlane(plane, loc);
            var endTok = p["end"];
            double rot = X.Num(p, "rotation") ?? 0;

            var id = X.Tx(doc, "Place detail component", () =>
            {
                if (!symbol.IsActive) { symbol.Activate(); doc.Regenerate(); }
                FamilyInstance fi;
                if (endTok != null && endTok.Type != JTokenType.Null)
                {
                    var end = X.ProjectToPlane(plane, X.Pt(endTok));
                    fi = doc.Create.NewFamilyInstance(Line.CreateBound(loc, end), symbol, view);
                }
                else
                {
                    fi = doc.Create.NewFamilyInstance(loc, symbol, view);
                    if (Math.Abs(rot) > 1e-6)
                    {
                        var axis = Line.CreateBound(loc, loc + view.ViewDirection);
                        ElementTransformUtils.RotateElement(doc, fi.Id, axis, rot * Math.PI / 180.0);
                    }
                }
                return fi.Id;
            });

            return X.Ok($"Placed '{symbol.FamilyName} : {symbol.Name}' in '{view.Name}'.",
                new { elementId = X.L(id), viewId = X.L(view.Id), typeId = X.L(symbol.Id) });
        }

        private static IEnumerable<FamilySymbol> Symbols(Document doc)
        {
            var filter = new ElementMulticategoryFilter(Cats.ToList());
            return new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).WherePasses(filter).Cast<FamilySymbol>();
        }

        private static FamilySymbol ResolveSymbol(Document doc, JObject p)
        {
            var typeId = X.LongVal(p, "typeId");
            if (typeId.HasValue)
                return doc.GetElement(X.Id(typeId.Value)) as FamilySymbol
                    ?? throw new ArgumentException($"typeId {typeId} is not a family type.");

            string fam = X.Str(p, "familyName");
            string type = X.Str(p, "typeName");
            if (fam == null && type == null)
                throw new ArgumentException("Give typeId, or familyName (and optionally typeName). Use action 'list' to find them.");

            var match = Symbols(doc).FirstOrDefault(s =>
                (fam == null || s.FamilyName.Equals(fam, StringComparison.OrdinalIgnoreCase)) &&
                (type == null || s.Name.Equals(type, StringComparison.OrdinalIgnoreCase)));
            return match ?? throw new ArgumentException($"No detail component / annotation type matching family '{fam}' type '{type}'. It may need loading first (load_family).");
        }
    }
}
