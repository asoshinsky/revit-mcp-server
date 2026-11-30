using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// create_spot_dimension: spot elevation or spot coordinate on an element face near a given point.
    /// </summary>
    public class CreateSpotDimensionCommand : ExtendedCommandBase
    {
        public override string CommandName => "create_spot_dimension";
        public CreateSpotDimensionCommand(UIApplication uiApp) : base(uiApp, "Create Spot Dimension") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            var view = X.ViewOrActive(app, p);
            string kind = X.Str(p, "kind", "elevation").ToLowerInvariant();
            bool leader = X.Bool(p, "hasLeader", true);
            var elemId = X.LongVal(p, "elementId") ?? throw new ArgumentException("elementId is required");
            var element = doc.GetElement(X.Id(elemId)) ?? throw new ArgumentException($"Element {elemId} not found");
            var point = X.Pt(p["point"]);

            // Find the reference: top face for floors/roofs/ceilings, otherwise the face closest to the point.
            Reference reference = null;
            XYZ refPt = null;
            if (element is HostObject host && (element is Floor || element is RoofBase || element is Ceiling) && view is ViewPlan)
            {
                foreach (var r in HostObjectUtils.GetTopFaces(host))
                {
                    if (!(element.GetGeometryObjectFromReference(r) is Face f)) continue;
                    var probe = point ?? Centre(element, view);
                    var proj = f.Project(probe);
                    if (proj == null) continue;
                    reference = r; refPt = proj.XYZPoint; break;
                }
            }
            if (reference == null)
            {
                var opts = new Options { ComputeReferences = true, View = view };
                var probe = point ?? Centre(element, view);
                double best = double.MaxValue;
                foreach (var face in Faces(element.get_Geometry(opts)))
                {
                    if (face.Reference == null) continue;
                    var proj = face.Project(probe);
                    if (proj == null || proj.Distance >= best) continue;
                    best = proj.Distance; reference = face.Reference; refPt = proj.XYZPoint;
                }
            }
            if (reference == null) return X.Fail("Could not find a face on that element visible in this view to dimension.");

            var bendOff = p["bendOffset"] != null ? X.Pt(p["bendOffset"]) : (view.RightDirection + view.UpDirection) * X.Ft(500);
            var endOff = p["endOffset"] != null ? X.Pt(p["endOffset"]) : view.RightDirection * X.Ft(800);
            var origin = refPt;
            var bend = origin + bendOff;
            var end = bend + endOff;

            var id = X.Tx(doc, "Spot dimension", () =>
            {
                SpotDimension sd = kind == "coordinate"
                    ? doc.Create.NewSpotCoordinate(view, reference, origin, bend, end, refPt, leader)
                    : doc.Create.NewSpotElevation(view, reference, origin, bend, end, refPt, leader);
                var typeId = X.LongVal(p, "typeId");
                if (typeId.HasValue) sd.ChangeTypeId(X.Id(typeId.Value));
                return sd.Id;
            });

            return X.Ok($"Spot {kind} created on element {elemId}.", new { elementId = X.L(id), at = X.P(refPt) });
        }

        private static XYZ Centre(Element e, View v)
        {
            var bb = e.get_BoundingBox(v) ?? e.get_BoundingBox(null);
            if (bb == null) throw new ArgumentException("point is required for this element");
            var c = (bb.Min + bb.Max) / 2;
            return new XYZ(c.X, c.Y, bb.Max.Z);
        }

        private static IEnumerable<Face> Faces(GeometryElement ge)
        {
            if (ge == null) yield break;
            foreach (var go in ge)
            {
                if (go is Solid s && s.Faces.Size > 0)
                    foreach (Face f in s.Faces) yield return f;
                else if (go is GeometryInstance gi)
                    foreach (var f in Faces(gi.GetInstanceGeometry())) yield return f;
            }
        }
    }
}
