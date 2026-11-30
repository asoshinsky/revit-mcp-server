using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// create_revision_cloud: draw a revision cloud (rectangle, polygon, or around elements) assigned to a revision.
    /// </summary>
    public class CreateRevisionCloudCommand : ExtendedCommandBase
    {
        public override string CommandName => "create_revision_cloud";
        public CreateRevisionCloudCommand(UIApplication uiApp) : base(uiApp, "Create Revision Cloud") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            var view = X.ViewOrActive(app, p);
            if (view is View3D) return X.Fail("Revision clouds cannot be placed in 3D views.");

            ElementId revId;
            var rid = X.LongVal(p, "revisionId");
            if (rid.HasValue) revId = X.Id(rid.Value);
            else
            {
                var all = Revision.GetAllRevisionIds(doc);
                if (all.Count == 0) return X.Fail("The project has no revisions. Create one first with create_revision (action 'create').");
                revId = all.Last();
            }

            var plane = X.ViewPlane(view);
            var pts = new List<XYZ>();

            if (p["points"] is JArray arr && arr.Count >= 3)
            {
                pts = arr.Select(t => X.ProjectToPlane(plane, X.Pt(t))).ToList();
            }
            else
            {
                XYZ min, max;
                var around = X.Longs(p["aroundElementIds"]);
                if (around.Count > 0)
                {
                    BoundingBoxXYZ bb = null;
                    foreach (var id in around)
                    {
                        var e = doc.GetElement(X.Id(id));
                        var b = e?.get_BoundingBox(view) ?? e?.get_BoundingBox(null);
                        if (b == null) continue;
                        if (bb == null) bb = new BoundingBoxXYZ { Min = b.Min, Max = b.Max };
                        else
                        {
                            bb.Min = new XYZ(Math.Min(bb.Min.X, b.Min.X), Math.Min(bb.Min.Y, b.Min.Y), Math.Min(bb.Min.Z, b.Min.Z));
                            bb.Max = new XYZ(Math.Max(bb.Max.X, b.Max.X), Math.Max(bb.Max.Y, b.Max.Y), Math.Max(bb.Max.Z, b.Max.Z));
                        }
                    }
                    if (bb == null) return X.Fail("Could not get a bounding box for those elements in this view.");
                    double margin = X.Ft(X.Num(p, "marginMm") ?? 300);
                    // Work in view coordinates (right/up) so it also works in sections and elevations.
                    var corners = new[] { bb.Min, bb.Max, new XYZ(bb.Min.X, bb.Max.Y, bb.Min.Z), new XYZ(bb.Max.X, bb.Min.Y, bb.Max.Z),
                                          new XYZ(bb.Min.X, bb.Min.Y, bb.Max.Z), new XYZ(bb.Max.X, bb.Max.Y, bb.Min.Z),
                                          new XYZ(bb.Min.X, bb.Max.Y, bb.Max.Z), new XYZ(bb.Max.X, bb.Min.Y, bb.Min.Z) };
                    var o = plane.Origin;
                    double u0 = corners.Min(c => (c - o).DotProduct(plane.XVec)) - margin;
                    double u1 = corners.Max(c => (c - o).DotProduct(plane.XVec)) + margin;
                    double v0 = corners.Min(c => (c - o).DotProduct(plane.YVec)) - margin;
                    double v1 = corners.Max(c => (c - o).DotProduct(plane.YVec)) + margin;
                    min = o + plane.XVec * u0 + plane.YVec * v0;
                    max = o + plane.XVec * u1 + plane.YVec * v1;
                }
                else
                {
                    var r = p["rectangle"] as JObject ?? throw new ArgumentException("Give 'rectangle' {min,max}, 'points' (3+), or 'aroundElementIds'.");
                    min = X.ProjectToPlane(plane, X.Pt(r["min"]));
                    max = X.ProjectToPlane(plane, X.Pt(r["max"]));
                }
                var d = max - min;
                var a = min;
                var b2 = min + plane.XVec * d.DotProduct(plane.XVec);
                var c2 = max;
                var d2 = min + plane.YVec * d.DotProduct(plane.YVec);
                pts = new List<XYZ> { a, b2, c2, d2 };
            }

            var curves = new List<Curve>();
            for (int i = 0; i < pts.Count; i++)
                curves.Add(Line.CreateBound(pts[i], pts[(i + 1) % pts.Count]));

            var cloudId = X.Tx(doc, "Revision cloud", () => RevisionCloud.Create(doc, view, revId, curves).Id);
            var rev = doc.GetElement(revId) as Revision;
            return X.Ok($"Revision cloud created in '{view.Name}' for revision {rev?.SequenceNumber} ({rev?.Description}).",
                new { elementId = X.L(cloudId), revisionId = X.L(revId), viewId = X.L(view.Id) });
        }
    }
}
