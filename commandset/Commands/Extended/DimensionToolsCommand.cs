using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// dimension_tools: chain dimension along a line across grids / walls / levels, radial and diameter dimensions on arcs,
    /// dimension text overrides (prefix, suffix, above, below, value override).
    /// </summary>
    public class DimensionToolsCommand : ExtendedCommandBase
    {
        public override string CommandName => "dimension_tools";
        public DimensionToolsCommand(UIApplication uiApp) : base(uiApp, "Dimension Tools") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "chain").ToLowerInvariant();
            var view = X.ViewOrActive(app, p);

            switch (action)
            {
                case "chain":
                {
                    var plane = X.ViewPlane(view);
                    var a = X.ProjectToPlane(plane, X.Pt(p["start"]) ?? throw new ArgumentException("start required"));
                    var b = X.ProjectToPlane(plane, X.Pt(p["end"]) ?? throw new ArgumentException("end required"));
                    var dimLine = Line.CreateBound(a, b);
                    var dir = dimLine.Direction;
                    var cats = X.Strings(p["categories"]);
                    if (cats.Count == 0) cats = new List<string> { "Grids", "Walls" };
                    string wallFaces = X.Str(p, "wallFaces", "both").ToLowerInvariant(); // both | exterior | interior

                    var hits = new List<(double t, Reference r)>();
                    foreach (var c in cats.Select(x => x.ToLowerInvariant()))
                    {
                        if (c == "grids")
                            foreach (Grid g in new FilteredElementCollector(doc, view.Id).OfClass(typeof(Grid)))
                            {
                                var gl = g.Curve as Line; if (gl == null) continue;
                                var ip = Cross(dimLine, gl); if (ip == null) continue;
                                hits.Add(((ip - a).DotProduct(dir), new Reference(g)));
                            }
                        else if (c == "walls")
                            foreach (Wall w in new FilteredElementCollector(doc, view.Id).OfClass(typeof(Wall)))
                            {
                                var wl = (w.Location as LocationCurve)?.Curve as Line; if (wl == null) continue;
                                if (Cross(dimLine, wl) == null) continue;
                                var sides = wallFaces == "exterior" ? new[] { ShellLayerType.Exterior } : wallFaces == "interior" ? new[] { ShellLayerType.Interior } : new[] { ShellLayerType.Exterior, ShellLayerType.Interior };
                                foreach (var side in sides)
                                    foreach (var r in HostObjectUtils.GetSideFaces(w, side))
                                    {
                                        if (!(w.GetGeometryObjectFromReference(r) is PlanarFace pf)) continue;
                                        if (Math.Abs(pf.FaceNormal.DotProduct(dir)) < 0.99) continue; // face must be perpendicular to the dimension line
                                        double t = (pf.Origin - a).DotProduct(dir);
                                        hits.Add((t, r));
                                    }
                            }
                        else if (c == "levels" && !(view is ViewPlan))
                            foreach (Level l in new FilteredElementCollector(doc).OfClass(typeof(Level)))
                            {
                                if (Math.Abs(dir.Z) < 0.99) continue;
                                double t = (new XYZ(a.X, a.Y, l.Elevation) - a).DotProduct(dir);
                                if (t < 0 || t > dimLine.Length) continue;
                                hits.Add((t, l.GetPlaneReference()));
                            }
                    }
                    var ordered = hits.OrderBy(h => h.t).ToList();
                    if (ordered.Count < 2) return X.Fail($"Only {ordered.Count} reference(s) found along that line; need at least 2.");
                    var ra = new ReferenceArray();
                    foreach (var h in ordered) ra.Append(h.r);
                    var typeId = X.LongVal(p, "typeId");
                    var id = X.Tx(doc, "Chain dimension", () =>
                    {
                        var d = doc.Create.NewDimension(view, dimLine, ra);
                        if (typeId.HasValue) d.ChangeTypeId(X.Id(typeId.Value));
                        return d.Id;
                    });
                    return X.Ok($"Chain dimension with {ordered.Count} references created.", new { elementId = X.L(id) });
                }
                case "radial":
                case "diameter":
                {
                    var el = doc.GetElement(X.Id(X.LongVal(p, "elementId") ?? throw new ArgumentException("elementId (an arc line or curved element) required")));
                    Reference arcRef = null; Arc arc = null;
                    if (el is CurveElement ce && ce.GeometryCurve is Arc a1) { arc = a1; arcRef = a1.Reference ?? ce.GeometryCurve.Reference; }
                    if (arcRef == null)
                        foreach (var go in el.get_Geometry(new Options { ComputeReferences = true, View = view }))
                            if (go is Arc a2 && a2.Reference != null) { arc = a2; arcRef = a2.Reference; break; }
                    if (arcRef == null) return X.Fail("No arc reference found on that element in this view.");
                    var origin = X.Pt(p["textPoint"]) ?? arc.Evaluate(0.5, true);
                    var id = X.Tx(doc, action, () => action == "radial"
                        ? (Element)RadialDimension.Create(doc, view, arcRef, origin, false)
                        : DiameterDimension.Create(doc, view, arcRef, origin));
                    return X.Ok($"{action} dimension created.", new { elementId = X.L(id.Id) });
                }
                case "override_text":
                {
                    var ids = X.Longs(p["dimensionIds"]);
                    if (ids.Count == 0) throw new ArgumentException("dimensionIds required");
                    X.Tx(doc, "Dimension text", () =>
                    {
                        foreach (var i in ids)
                        {
                            var d = doc.GetElement(X.Id(i)) as Dimension ?? throw new ArgumentException($"{i} is not a dimension");
                            if (d.NumberOfSegments > 1)
                            {
                                int idx = (int)(X.Num(p, "segmentIndex") ?? -1);
                                var segs = d.Segments.Cast<DimensionSegment>().ToList();
                                foreach (var s in idx >= 0 ? new List<DimensionSegment> { segs[idx] } : segs)
                                {
                                    if (X.Str(p, "prefix") != null) s.Prefix = X.Str(p, "prefix");
                                    if (X.Str(p, "suffix") != null) s.Suffix = X.Str(p, "suffix");
                                    if (X.Str(p, "above") != null) s.Above = X.Str(p, "above");
                                    if (X.Str(p, "below") != null) s.Below = X.Str(p, "below");
                                    if (p["valueOverride"] != null) s.ValueOverride = X.Str(p, "valueOverride") ?? "";
                                }
                            }
                            else
                            {
                                if (X.Str(p, "prefix") != null) d.Prefix = X.Str(p, "prefix");
                                if (X.Str(p, "suffix") != null) d.Suffix = X.Str(p, "suffix");
                                if (X.Str(p, "above") != null) d.Above = X.Str(p, "above");
                                if (X.Str(p, "below") != null) d.Below = X.Str(p, "below");
                                if (p["valueOverride"] != null) d.ValueOverride = X.Str(p, "valueOverride") ?? "";
                            }
                        }
                        return 0;
                    });
                    return X.Ok($"Text updated on {ids.Count} dimension(s).");
                }
                default:
                    return X.Fail("action must be chain, radial, diameter or override_text.");
            }
        }

        /// <summary>2D intersection of two lines (in plan) if it lies within both.</summary>
        private static XYZ Cross(Line dim, Line other)
        {
            XYZ p = dim.GetEndPoint(0), r = dim.GetEndPoint(1) - p;
            XYZ q = other.GetEndPoint(0), s = other.GetEndPoint(1) - q;
            double den = r.X * s.Y - r.Y * s.X;
            if (Math.Abs(den) < 1e-9) return null;
            double t = ((q.X - p.X) * s.Y - (q.Y - p.Y) * s.X) / den;
            double u = ((q.X - p.X) * r.Y - (q.Y - p.Y) * r.X) / den;
            if (t < 0 || t > 1 || u < -0.001 || u > 1.001) return null;
            return new XYZ(p.X + t * r.X, p.Y + t * r.Y, p.Z);
        }
    }
}
