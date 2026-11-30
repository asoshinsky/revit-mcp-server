using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// create_annotation_view: drafting views, legends (by duplicating an existing legend, the only way the
    /// API allows) and area plans. Optionally opens the new view.
    /// </summary>
    public class CreateAnnotationViewCommand : ExtendedCommandBase
    {
        public override string CommandName => "create_annotation_view";
        public CreateAnnotationViewCommand(UIApplication uiApp) : base(uiApp, "Create Annotation View") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var uidoc = app.ActiveUIDocument;
            var doc = uidoc.Document;
            string vt = X.Str(p, "viewType", "drafting").ToLowerInvariant();
            string name = X.Str(p, "name");
            int? scale = X.Num(p, "scale").HasValue ? (int?)(int)X.Num(p, "scale").Value : null;

            if (vt == "list_area_schemes")
            {
                var schemes = new FilteredElementCollector(doc).OfClass(typeof(AreaScheme)).Cast<AreaScheme>()
                    .Select(s => new { id = X.L(s.Id), name = s.Name }).ToList();
                return X.Ok($"{schemes.Count} area schemes", schemes);
            }

            View view = null;
            string note = null;
            view = X.Tx(doc, "Create " + vt + " view", () =>
            {
                View v;
                switch (vt)
                {
                    case "drafting":
                    {
                        var vft = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                            .FirstOrDefault(t => t.ViewFamily == ViewFamily.Drafting)
                            ?? throw new InvalidOperationException("No drafting view type in this project.");
                        v = ViewDrafting.Create(doc, vft.Id);
                        break;
                    }
                    case "legend":
                    {
                        var seedId = X.LongVal(p, "seedLegendId");
                        var seed = seedId.HasValue
                            ? doc.GetElement(X.Id(seedId.Value)) as View
                            : new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>()
                                .FirstOrDefault(x => x.ViewType == ViewType.Legend && !x.IsTemplate);
                        if (seed == null || seed.ViewType != ViewType.Legend)
                            throw new InvalidOperationException("The Revit API cannot create a legend from scratch. Create one empty legend manually once (View > Legends > Legend); after that I can make as many as you need by duplicating it.");
                        bool withContent = X.Bool(p, "copyContent", false);
                        var newId = seed.Duplicate(withContent ? ViewDuplicateOption.WithDetailing : ViewDuplicateOption.Duplicate);
                        v = doc.GetElement(newId) as View;
                        note = $"Duplicated from legend '{seed.Name}'" + (withContent ? " with its content." : " (empty).");
                        break;
                    }
                    case "area_plan":
                    {
                        AreaScheme scheme;
                        var schemeName = X.Str(p, "areaScheme");
                        var schemes = new FilteredElementCollector(doc).OfClass(typeof(AreaScheme)).Cast<AreaScheme>().ToList();
                        scheme = schemeName == null ? schemes.FirstOrDefault()
                            : schemes.FirstOrDefault(s => s.Name.Equals(schemeName, StringComparison.OrdinalIgnoreCase));
                        if (scheme == null) throw new ArgumentException($"Area scheme '{schemeName}' not found. Existing: {string.Join(", ", schemes.Select(s => s.Name))}");

                        Level level = null;
                        var levelId = X.LongVal(p, "levelId");
                        if (levelId.HasValue) level = doc.GetElement(X.Id(levelId.Value)) as Level;
                        var levelName = X.Str(p, "levelName");
                        if (level == null && levelName != null)
                            level = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>()
                                .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
                        if (level == null) throw new ArgumentException("levelId or levelName required for an area plan.");
                        v = ViewPlan.CreateAreaPlan(doc, scheme.Id, level.Id);
                        break;
                    }
                    default:
                        throw new ArgumentException($"Unknown viewType '{vt}'. Use drafting, legend, area_plan or list_area_schemes.");
                }

                if (name != null) v.Name = name;
                if (scale.HasValue) v.Scale = scale.Value;
                return v;
            });

            if (X.Bool(p, "open", true)) uidoc.RequestViewChange(view);

            return X.Ok($"Created {vt} view '{view.Name}'." + (note != null ? " " + note : ""),
                new { viewId = X.L(view.Id), name = view.Name, scale = view.Scale });
        }
    }
}
