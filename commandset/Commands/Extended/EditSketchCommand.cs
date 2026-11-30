using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// edit_sketch: read or replace the sketch boundary of sketch-based elements
    /// (floors, ceilings, footprint roofs, openings, slab-shaped elements) using SketchEditScope.
    /// </summary>
    public class EditSketchCommand : ExtendedCommandBase
    {
        public override string CommandName => "edit_sketch";
        public EditSketchCommand(UIApplication uiApp) : base(uiApp, "Edit Sketch") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "get").ToLowerInvariant();
            var id = X.LongVal(p, "elementId") ?? throw new ArgumentException("elementId required");
            var el = doc.GetElement(X.Id(id)) ?? throw new ArgumentException($"Element {id} not found");

            var sketch = el.GetDependentElements(new ElementClassFilter(typeof(Sketch)))
                .Select(i => doc.GetElement(i) as Sketch).FirstOrDefault(s => s != null)
                ?? throw new ArgumentException($"{X.CatName(el)} {id} has no editable sketch.");

            if (action == "get")
            {
                var loops = new List<object>();
                foreach (CurveArray ca in sketch.Profile)
                {
                    var pts = new List<object>();
                    foreach (Curve c in ca) pts.Add(new { start = X.P(c.GetEndPoint(0)), end = X.P(c.GetEndPoint(1)), arc = c is Arc });
                    loops.Add(pts);
                }
                return X.Ok($"Sketch of {X.CatName(el)} {id}: {loops.Count} loop(s).", new { sketchId = X.L(sketch.Id), loops });
            }

            if (action != "replace" && action != "add_loop")
                return X.Fail("action must be get, replace or add_loop.");

            // New loops: [[p1,p2,p3,...], [...]] (closed polygons, mm)
            if (!(p["loops"] is JArray jloops) || jloops.Count == 0)
                throw new ArgumentException("loops required: array of closed polygons, each an array of points (mm). The first is the outer boundary; others become holes.");

            var plane = sketch.SketchPlane.GetPlane();
            var newCurves = new List<Curve>();
            foreach (JArray loop in jloops)
            {
                var pts = loop.Select(t => X.ProjectToPlane(plane, X.Pt(t, X.Mm(plane.Origin.Z)))).ToList();
                if (pts.Count < 3) throw new ArgumentException("Each loop needs 3+ points.");
                for (int i = 0; i < pts.Count; i++) newCurves.Add(Line.CreateBound(pts[i], pts[(i + 1) % pts.Count]));
            }

            using (var scope = new SketchEditScope(doc, "MCP: Edit sketch"))
            {
                scope.Start(sketch.Id);
                using (var t = new Transaction(doc, "MCP: Sketch curves"))
                {
                    t.Start();
                    if (action == "replace")
                    {
                        var old = sketch.GetAllElements().Where(i => doc.GetElement(i) is CurveElement).ToList();
                        if (old.Count > 0) doc.Delete(old);
                    }
                    foreach (var c in newCurves) doc.Create.NewModelCurve(c, sketch.SketchPlane);
                    t.Commit();
                }
                scope.Commit(new WarningSwallower());
            }
            return X.Ok($"Sketch of {X.CatName(el)} {id} updated ({jloops.Count} loop(s) {(action == "replace" ? "replaced" : "added")}).");
        }
    }
}
