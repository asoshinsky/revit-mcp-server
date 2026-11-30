using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// modify_geometry: the Modify-tab tools that the original set lacks.
    /// trim_extend_corner, extend_to_point, set_endpoints, split, offset, align,
    /// join / unjoin / switch_join, cut / uncut, wall_join (allow/disallow/type), flip, paint / remove_paint.
    /// </summary>
    public class ModifyGeometryCommand : ExtendedCommandBase
    {
        public override string CommandName => "modify_geometry";
        public ModifyGeometryCommand(UIApplication uiApp) : base(uiApp, "Modify Geometry") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action") ?? throw new ArgumentException("action is required");
            action = action.ToLowerInvariant();

            Element E(string key)
            {
                var id = X.LongVal(p, key) ?? throw new ArgumentException($"{key} is required");
                return doc.GetElement(X.Id(id)) ?? throw new ArgumentException($"Element {id} not found");
            }
            List<Element> Many(string key)
            {
                var ids = X.Longs(p[key]);
                if (ids.Count == 0 && X.LongVal(p, "elementId").HasValue) ids.Add(X.LongVal(p, "elementId").Value);
                if (ids.Count == 0) throw new ArgumentException($"{key} is required");
                return ids.Select(i => doc.GetElement(X.Id(i)) ?? throw new ArgumentException($"Element {i} not found")).ToList();
            }

            switch (action)
            {
                case "trim_extend_corner":
                {
                    var a = E("elementId"); var b = E("otherElementId");
                    var la = LineOf(a); var lb = LineOf(b);
                    var ip = Intersect2D(la, lb) ?? throw new InvalidOperationException("The two elements are parallel; they can't form a corner.");
                    X.Tx(doc, "Trim/extend to corner", () =>
                    {
                        SetLine(a, MoveNearestEnd(la, new XYZ(ip.X, ip.Y, la.GetEndPoint(0).Z)));
                        SetLine(b, MoveNearestEnd(lb, new XYZ(ip.X, ip.Y, lb.GetEndPoint(0).Z)));
                        return 0;
                    });
                    return X.Ok("Corner formed.", new { corner = X.P(ip) });
                }
                case "extend_to_point":
                {
                    var a = E("elementId");
                    var la = LineOf(a);
                    var pt = X.Pt(p["point"]) ?? throw new ArgumentException("point required");
                    // project onto the element's own line so it only lengthens/shortens
                    var dir = (la.GetEndPoint(1) - la.GetEndPoint(0)).Normalize();
                    var o = la.GetEndPoint(0);
                    var proj = o + dir * (pt - o).DotProduct(dir);
                    X.Tx(doc, "Extend", () => { SetLine(a, MoveNearestEnd(la, proj)); return 0; });
                    return X.Ok("Element end moved.", new { newEnd = X.P(proj) });
                }
                case "set_endpoints":
                {
                    var a = E("elementId");
                    var lc = a.Location as LocationCurve ?? throw new ArgumentException("Element is not curve-based.");
                    var s = X.Pt(p["start"]) ?? lc.Curve.GetEndPoint(0);
                    var e = X.Pt(p["end"]) ?? lc.Curve.GetEndPoint(1);
                    X.Tx(doc, "Set endpoints", () => { lc.Curve = Line.CreateBound(s, e); return 0; });
                    return X.Ok("Endpoints set.", new { start = X.P(s), end = X.P(e) });
                }
                case "split":
                {
                    var a = E("elementId");
                    var la = LineOf(a);
                    var pt = X.Pt(p["point"]) ?? throw new ArgumentException("point (mm) on the element is required");
                    var res = la.Project(pt) ?? throw new ArgumentException("Point is not near the element.");
                    var sp = res.XYZPoint;
                    var s0 = la.GetEndPoint(0); var s1 = la.GetEndPoint(1);
                    double tol = doc.Application.ShortCurveTolerance;
                    if (sp.DistanceTo(s0) < tol || sp.DistanceTo(s1) < tol) throw new ArgumentException("Split point is at an end of the element.");
                    var newId = X.Tx(doc, "Split", () =>
                    {
                        var copyId = ElementTransformUtils.CopyElement(doc, a.Id, XYZ.Zero).First();
                        SetLine(a, Line.CreateBound(s0, sp));
                        SetLine(doc.GetElement(copyId), Line.CreateBound(sp, s1));
                        return copyId;
                    });
                    return X.Ok("Element split in two. Note: hosted doors/windows in the second part may need to be re-hosted.",
                        new { firstId = X.L(a.Id), secondId = X.L(newId), splitAt = X.P(sp) });
                }
                case "offset":
                {
                    var els = Many("elementIds");
                    double dist = X.Ft(X.Num(p, "distance") ?? throw new ArgumentException("distance (mm) required; positive = to the left of the element direction"));
                    bool copy = X.Bool(p, "copy", true);
                    var ids = X.Tx(doc, "Offset", () =>
                    {
                        var outIds = new List<long>();
                        foreach (var el in els)
                        {
                            var l = LineOf(el);
                            var dir = (l.GetEndPoint(1) - l.GetEndPoint(0)).Normalize();
                            var n = XYZ.BasisZ.CrossProduct(dir).Normalize() * dist;
                            if (copy) outIds.AddRange(ElementTransformUtils.CopyElement(doc, el.Id, n).Select(X.L));
                            else { ElementTransformUtils.MoveElement(doc, el.Id, n); outIds.Add(X.L(el.Id)); }
                        }
                        return outIds;
                    });
                    return X.Ok($"Offset {els.Count} element(s) by {X.Num(p, "distance")} mm{(copy ? " (copies)" : "")}.", new { elementIds = ids });
                }
                case "align":
                {
                    // Geometric align: move elements so their location matches a target along chosen axes.
                    var els = Many("elementIds");
                    var target = X.Pt(p["targetPoint"]);
                    if (target == null && X.LongVal(p, "targetElementId").HasValue) target = Anchor(E("targetElementId"));
                    if (target == null) throw new ArgumentException("targetPoint or targetElementId required");
                    string axes = (X.Str(p, "axes", "x")).ToLowerInvariant();
                    X.Tx(doc, "Align", () =>
                    {
                        foreach (var el in els)
                        {
                            var a = Anchor(el);
                            var mv = new XYZ(axes.Contains("x") ? target.X - a.X : 0, axes.Contains("y") ? target.Y - a.Y : 0, axes.Contains("z") ? target.Z - a.Z : 0);
                            if (!mv.IsZeroLength()) ElementTransformUtils.MoveElement(doc, el.Id, mv);
                        }
                        return 0;
                    });
                    return X.Ok($"Aligned {els.Count} element(s) on axis '{axes}'. (Positions only; Revit's padlock constraints are not created.)");
                }
                case "join":
                case "unjoin":
                case "switch_join":
                {
                    var a = E("elementId");
                    var others = Many("otherElementIds");
                    int n = X.Tx(doc, action, () =>
                    {
                        int c = 0;
                        foreach (var b in others)
                        {
                            bool joined = JoinGeometryUtils.AreElementsJoined(doc, a, b);
                            if (action == "join" && !joined) { JoinGeometryUtils.JoinGeometry(doc, a, b); c++; }
                            else if (action == "unjoin" && joined) { JoinGeometryUtils.UnjoinGeometry(doc, a, b); c++; }
                            else if (action == "switch_join" && joined) { JoinGeometryUtils.SwitchJoinOrder(doc, a, b); c++; }
                        }
                        return c;
                    });
                    return X.Ok($"{action}: {n} pair(s) changed.");
                }
                case "cut":
                case "uncut":
                {
                    var host = E("elementId");
                    var cutters = Many("otherElementIds");
                    int n = X.Tx(doc, action, () =>
                    {
                        int c = 0;
                        foreach (var cutter in cutters)
                        {
                            bool isVoidInst = cutter is FamilyInstance fi && InstanceVoidCutUtils.CanBeCutWithVoid(host) && InstanceVoidCutUtils.IsVoidInstanceCuttingElement(cutter);
                            if (action == "cut")
                            {
                                if (isVoidInst) { InstanceVoidCutUtils.AddInstanceVoidCut(doc, host, cutter); c++; }
                                else { SolidSolidCutUtils.AddCutBetweenSolids(doc, host, cutter); c++; }
                            }
                            else
                            {
                                if (isVoidInst && InstanceVoidCutUtils.InstanceVoidCutExists(host, cutter)) { InstanceVoidCutUtils.RemoveInstanceVoidCut(doc, host, cutter); c++; }
                                else { SolidSolidCutUtils.RemoveCutBetweenSolids(doc, host, cutter); c++; }
                            }
                        }
                        return c;
                    });
                    return X.Ok($"{action}: {n} cut(s) changed.");
                }
                case "wall_join":
                {
                    var walls = Many("elementIds").OfType<Wall>().ToList();
                    if (walls.Count == 0) throw new ArgumentException("elementIds must be walls");
                    int end = (int)(X.Num(p, "wallEnd") ?? -1); // 0, 1 or -1 for both
                    string mode = X.Str(p, "mode", "disallow").ToLowerInvariant(); // allow | disallow | miter | butt | square_off
                    X.Tx(doc, "Wall joins", () =>
                    {
                        foreach (var w in walls)
                        {
                            foreach (int i in end < 0 ? new[] { 0, 1 } : new[] { end })
                            {
                                switch (mode)
                                {
                                    case "allow": WallUtils.AllowWallJoinAtEnd(w, i); break;
                                    case "disallow": WallUtils.DisallowWallJoinAtEnd(w, i); break;
                                    default:
                                        var lc = (LocationCurve)w.Location;
                                        lc.set_JoinType(i, mode == "miter" ? JoinType.Miter : mode == "square_off" ? JoinType.SquareOff : JoinType.Abut);
                                        break;
                                }
                            }
                        }
                        return 0;
                    });
                    return X.Ok($"Wall join '{mode}' applied to {walls.Count} wall(s).");
                }
                case "flip":
                {
                    var els = Many("elementIds");
                    string what = X.Str(p, "flip", "facing").ToLowerInvariant(); // facing | hand | both | wall
                    int n = X.Tx(doc, "Flip", () =>
                    {
                        int c = 0;
                        foreach (var el in els)
                        {
                            if (el is Wall w) { w.Flip(); c++; continue; }
                            if (el is FamilyInstance fi)
                            {
                                if ((what == "facing" || what == "both") && fi.CanFlipFacing) { fi.flipFacing(); c++; }
                                if ((what == "hand" || what == "both") && fi.CanFlipHand) { fi.flipHand(); c++; }
                            }
                        }
                        return c;
                    });
                    return X.Ok($"Flipped {n} time(s).");
                }
                case "paint":
                case "remove_paint":
                {
                    var el = E("elementId");
                    ElementId matId = ElementId.InvalidElementId;
                    if (action == "paint")
                    {
                        string matName = X.Str(p, "material") ?? throw new ArgumentException("material name required");
                        matId = new FilteredElementCollector(doc).OfClass(typeof(Material)).Cast<Material>()
                            .FirstOrDefault(m => m.Name.Equals(matName, StringComparison.OrdinalIgnoreCase))?.Id
                            ?? throw new ArgumentException($"Material '{matName}' not found");
                    }
                    string faceSel = X.Str(p, "faces", "all").ToLowerInvariant(); // all | top | bottom | side | +x | -x | +y | -y
                    var pick = X.Pt(p["nearPoint"]);
                    var faces = SolidFaces(el).ToList();
                    if (pick != null)
                    {
                        var best = faces.Select(f => new { f, r = f.Project(pick) }).Where(t => t.r != null).OrderBy(t => t.r.Distance).FirstOrDefault();
                        faces = best == null ? new List<Face>() : new List<Face> { best.f };
                    }
                    else if (faceSel != "all") faces = faces.Where(f => FaceMatches(f, faceSel)).ToList();
                    int n = X.Tx(doc, action, () =>
                    {
                        int c = 0;
                        foreach (var f in faces)
                        {
                            if (action == "paint") { doc.Paint(el.Id, f, matId); c++; }
                            else if (doc.IsPainted(el.Id, f)) { doc.RemovePaint(el.Id, f); c++; }
                        }
                        return c;
                    });
                    return X.Ok($"{action}: {n} face(s).");
                }
                default:
                    return X.Fail($"Unknown action '{action}'.");
            }
        }

        private static Line LineOf(Element e)
        {
            if (e.Location is LocationCurve lc && lc.Curve is Line l) return l;
            if (e is CurveElement ce && ce.GeometryCurve is Line l2) return l2;
            throw new ArgumentException($"Element {X.L(e.Id)} is not a straight curve-based element.");
        }

        private static void SetLine(Element e, Line l)
        {
            if (e.Location is LocationCurve lc) { lc.Curve = l; return; }
            if (e is CurveElement ce) { ce.SetGeometryCurve(l, true); return; }
            throw new ArgumentException($"Element {X.L(e.Id)} can't be reshaped.");
        }

        private static Line MoveNearestEnd(Line l, XYZ p)
        {
            var a = l.GetEndPoint(0); var b = l.GetEndPoint(1);
            return a.DistanceTo(p) < b.DistanceTo(p) ? Line.CreateBound(p, b) : Line.CreateBound(a, p);
        }

        private static XYZ Intersect2D(Line a, Line b)
        {
            XYZ p = a.GetEndPoint(0), r = a.GetEndPoint(1) - p;
            XYZ q = b.GetEndPoint(0), s = b.GetEndPoint(1) - q;
            double denom = r.X * s.Y - r.Y * s.X;
            if (Math.Abs(denom) < 1e-9) return null;
            double t = ((q.X - p.X) * s.Y - (q.Y - p.Y) * s.X) / denom;
            return new XYZ(p.X + t * r.X, p.Y + t * r.Y, p.Z);
        }

        private static XYZ Anchor(Element e)
        {
            if (e.Location is LocationPoint lp) return lp.Point;
            if (e.Location is LocationCurve lc) return lc.Curve.Evaluate(0.5, true);
            var bb = e.get_BoundingBox(null) ?? throw new ArgumentException($"Element {X.L(e.Id)} has no location");
            return (bb.Min + bb.Max) / 2;
        }

        private static IEnumerable<Face> SolidFaces(Element e)
        {
            var ge = e.get_Geometry(new Options { ComputeReferences = true });
            foreach (var go in ge)
            {
                if (go is Solid s) foreach (Face f in s.Faces) yield return f;
                else if (go is GeometryInstance gi)
                    foreach (var g2 in gi.GetInstanceGeometry())
                        if (g2 is Solid s2) foreach (Face f in s2.Faces) yield return f;
            }
        }

        private static bool FaceMatches(Face f, string sel)
        {
            if (!(f is PlanarFace pf)) return sel == "side";
            var n = pf.FaceNormal;
            switch (sel)
            {
                case "top": return n.Z > 0.9;
                case "bottom": return n.Z < -0.9;
                case "side": return Math.Abs(n.Z) < 0.1;
                case "+x": return n.X > 0.9;
                case "-x": return n.X < -0.9;
                case "+y": return n.Y > 0.9;
                case "-y": return n.Y < -0.9;
                default: return true;
            }
        }
    }
}
