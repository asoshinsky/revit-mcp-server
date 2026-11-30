using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Newtonsoft.Json.Linq;
using RevitMCPCommandSet.Utils;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// pick_in_revit: ask the user to click something in Revit (element(s), point, face, edge or box)
    /// and return what was picked. Waits up to 3 minutes; Esc cancels.
    /// </summary>
    public class PickInRevitCommand : ExtendedCommandBase
    {
        public override string CommandName => "pick_in_revit";
        public PickInRevitCommand(UIApplication uiApp) : base(uiApp, "Pick In Revit") { }

        protected override int TimeoutMs => 180000;

        protected override object Run(UIApplication app, JObject p)
        {
            var uidoc = app.ActiveUIDocument;
            var doc = uidoc.Document;
            var sel = uidoc.Selection;
            string mode = X.Str(p, "mode", "element").ToLowerInvariant();
            string prompt = X.Str(p, "prompt", "Claude: please pick in Revit (Esc to cancel)");
            var cats = X.Strings(p["categories"]);
            ISelectionFilter filter = cats.Count > 0 ? new CategoryFilter(doc, cats) : null;

            object Elem(Element e) => new
            {
                id = X.L(e.Id),
                category = X.CatName(e),
                name = e.Name,
                type = (doc.GetElement(e.GetTypeId()) as ElementType)?.Name
            };

            switch (mode)
            {
                case "element":
                {
                    var r = filter != null ? sel.PickObject(ObjectType.Element, filter, prompt) : sel.PickObject(ObjectType.Element, prompt);
                    var e = doc.GetElement(r);
                    return X.Ok("Picked 1 element.", new { element = Elem(e), clickPoint = X.P(r.GlobalPoint) });
                }
                case "elements":
                {
                    var rs = filter != null ? sel.PickObjects(ObjectType.Element, filter, prompt) : sel.PickObjects(ObjectType.Element, prompt);
                    var list = rs.Select(r => Elem(doc.GetElement(r))).ToList();
                    return X.Ok($"Picked {list.Count} elements.", new { elements = list });
                }
                case "point":
                {
                    if (uidoc.ActiveView is View3D v3 && !v3.IsPerspective && uidoc.ActiveView.SketchPlane == null)
                        return X.Fail("Picking a point in a 3D view needs a work plane. Switch to a plan/section or set a work plane.");
                    var snaps = ObjectSnapTypes.Endpoints | ObjectSnapTypes.Midpoints | ObjectSnapTypes.Nearest
                              | ObjectSnapTypes.Intersections | ObjectSnapTypes.Centers | ObjectSnapTypes.Perpendicular;
                    var pt = sel.PickPoint(snaps, prompt);
                    return X.Ok("Picked a point.", new { point = X.P(pt), viewId = X.L(uidoc.ActiveView.Id) });
                }
                case "points":
                {
                    int max = (int)(X.Num(p, "maxPoints") ?? 20);
                    var pts = new List<object>();
                    var snaps = ObjectSnapTypes.Endpoints | ObjectSnapTypes.Midpoints | ObjectSnapTypes.Nearest
                              | ObjectSnapTypes.Intersections | ObjectSnapTypes.Centers | ObjectSnapTypes.Perpendicular;
                    try
                    {
                        for (int i = 0; i < max; i++)
                            pts.Add(X.P(sel.PickPoint(snaps, $"{prompt} — point {i + 1} (Esc to finish)")));
                    }
                    catch (Autodesk.Revit.Exceptions.OperationCanceledException) { /* Esc ends the sequence */ }
                    return X.Ok($"Picked {pts.Count} point(s).", new { points = pts });
                }
                case "face":
                case "edge":
                {
                    var ot = mode == "face" ? ObjectType.Face : ObjectType.Edge;
                    var r = filter != null ? sel.PickObject(ot, filter, prompt) : sel.PickObject(ot, prompt);
                    var e = doc.GetElement(r);
                    object extra = null;
                    var geo = e.GetGeometryObjectFromReference(r);
                    if (geo is PlanarFace pf) extra = new { normal = new { x = Math.Round(pf.FaceNormal.X, 4), y = Math.Round(pf.FaceNormal.Y, 4), z = Math.Round(pf.FaceNormal.Z, 4) }, areaM2 = Math.Round(pf.Area * 0.09290304, 3) };
                    else if (geo is Edge ed) { var c = ed.AsCurve(); extra = new { start = X.P(c.GetEndPoint(0)), end = X.P(c.GetEndPoint(1)), lengthMm = X.Mm(c.Length) }; }
                    return X.Ok($"Picked a {mode}.", new
                    {
                        element = Elem(e),
                        clickPoint = X.P(r.GlobalPoint),
                        stableReference = r.ConvertToStableRepresentation(doc),
                        detail = extra
                    });
                }
                case "box":
                {
                    var box = sel.PickBox(PickBoxStyle.Enclosing, prompt);
                    return X.Ok("Picked a box.", new { min = X.P(box.Min), max = X.P(box.Max) });
                }
                case "current_selection":
                {
                    var ids = sel.GetElementIds();
                    return X.Ok($"{ids.Count} element(s) currently selected.", new { elements = ids.Select(id => Elem(doc.GetElement(id))).ToList() });
                }
                default:
                    return X.Fail($"Unknown mode '{mode}'. Use element, elements, point, points, face, edge, box, current_selection.");
            }
        }

        private class CategoryFilter : ISelectionFilter
        {
            private readonly HashSet<long> _ids = new HashSet<long>();
            public CategoryFilter(Document doc, IEnumerable<string> cats)
            {
                foreach (var c in cats)
                {
                    var id = CategoryResolver.ResolveToId(doc, c);
                    if (id != null) _ids.Add(X.L(id));
                }
            }
            public bool AllowElement(Element e) => e.Category != null && _ids.Contains(X.L(e.Category.Id));
            public bool AllowReference(Reference r, XYZ p) => true;
        }
    }
}
