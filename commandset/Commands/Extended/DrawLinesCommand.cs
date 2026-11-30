using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// draw_lines: detail lines, model lines, room/space separation lines and area boundary lines.
    /// Shapes: straight segments, 3-point arcs, centre arcs/circles, polylines and rectangles. Units: mm.
    /// </summary>
    public class DrawLinesCommand : ExtendedCommandBase
    {
        public override string CommandName => "draw_lines";
        public DrawLinesCommand(UIApplication uiApp) : base(uiApp, "Draw Lines") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            var view = X.ViewOrActive(app, p);
            string lineType = (X.Str(p, "lineType", "detail")).ToLowerInvariant();
            string styleName = X.Str(p, "lineStyle");

            // Drawing plane
            Plane plane;
            var wpElev = X.Num(p, "workPlaneElevation");
            if (lineType == "model" && wpElev.HasValue)
                plane = Plane.CreateByOriginAndBasis(new XYZ(0, 0, X.Ft(wpElev.Value)), XYZ.BasisX, XYZ.BasisY);
            else
                plane = X.ViewPlane(view);

            if ((lineType == "room_separation" || lineType == "area_boundary" || lineType == "space_separation") && !(view is ViewPlan))
                return X.Fail($"{lineType} lines need a plan view (current view '{view.Name}' is {view.ViewType}).");
            if (lineType == "area_boundary" && view.ViewType != ViewType.AreaPlan)
                return X.Fail("Area boundary lines can only be drawn in an area plan. Create one with create_annotation_view (viewType 'area_plan').");
            if (lineType == "detail" && view is View3D)
                return X.Fail("Detail lines cannot be drawn in a 3D view. Use lineType 'model' or a plan/section/drafting view.");

            var curves = BuildCurves(p, plane, doc);
            if (curves.Count == 0)
                return X.Fail("Nothing to draw. Provide 'segments', 'polyline' or 'rectangle'.");

            var gs = X.FindLineStyle(doc, styleName);

            var created = X.Tx(doc, "Draw lines", () =>
            {
                var ids = new List<long>();
                SketchPlane sp = null;
                if (lineType != "detail")
                    sp = SketchPlane.Create(doc, plane);

                switch (lineType)
                {
                    case "detail":
                        foreach (var c in curves)
                        {
                            var dc = doc.Create.NewDetailCurve(view, c);
                            if (gs != null) dc.LineStyle = gs;
                            ids.Add(X.L(dc.Id));
                        }
                        break;
                    case "model":
                        foreach (var c in curves)
                        {
                            var mc = doc.Create.NewModelCurve(c, sp);
                            if (gs != null) mc.LineStyle = gs;
                            ids.Add(X.L(mc.Id));
                        }
                        break;
                    case "room_separation":
                    {
                        var arr = new CurveArray();
                        foreach (var c in curves) arr.Append(c);
                        var res = doc.Create.NewRoomBoundaryLines(sp, arr, view);
                        foreach (ModelCurve mc in res) ids.Add(X.L(mc.Id));
                        break;
                    }
                    case "space_separation":
                    {
                        var arr = new CurveArray();
                        foreach (var c in curves) arr.Append(c);
                        var res = doc.Create.NewSpaceBoundaryLines(sp, arr, view);
                        foreach (ModelCurve mc in res) ids.Add(X.L(mc.Id));
                        break;
                    }
                    case "area_boundary":
                        foreach (var c in curves)
                        {
                            var mc = doc.Create.NewAreaBoundaryLine(sp, c, (ViewPlan)view);
                            ids.Add(X.L(mc.Id));
                        }
                        break;
                    default:
                        throw new ArgumentException($"Unknown lineType '{lineType}'. Use detail, model, room_separation, space_separation or area_boundary.");
                }
                return ids;
            });

            return X.Ok($"Created {created.Count} {lineType} line(s) in view '{view.Name}'.",
                new { viewId = X.L(view.Id), lineType, elementIds = created });
        }

        private static List<Curve> BuildCurves(JObject p, Plane plane, Document doc)
        {
            var curves = new List<Curve>();
            double tol = doc.Application.ShortCurveTolerance;
            XYZ Proj(JToken t) => X.ProjectToPlane(plane, X.Pt(t, X.Mm(plane.Origin.Z)));

            void AddLine(XYZ a, XYZ b)
            {
                if (a.DistanceTo(b) < tol) throw new ArgumentException($"Segment too short ({X.Mm(a.DistanceTo(b))} mm).");
                curves.Add(Line.CreateBound(a, b));
            }

            // Segments: {start,end} | {start,end,mid} | {center,radius,startAngle,endAngle}
            if (p["segments"] is JArray segs)
            {
                foreach (JObject s in segs)
                {
                    if (s["center"] != null)
                    {
                        var c = Proj(s["center"]);
                        double r = X.Ft(s["radius"]?.Value<double>() ?? throw new ArgumentException("radius required with center"));
                        double a0 = (s["startAngle"]?.Value<double>() ?? 0) * Math.PI / 180.0;
                        double a1 = (s["endAngle"]?.Value<double>() ?? 360) * Math.PI / 180.0;
                        var arcPlane = Plane.CreateByOriginAndBasis(c, plane.XVec, plane.YVec);
                        if (Math.Abs(a1 - a0) >= 2 * Math.PI - 1e-9)
                        {
                            // Full circle as two half arcs (works for every line type)
                            curves.Add(Arc.Create(arcPlane, r, 0, Math.PI));
                            curves.Add(Arc.Create(arcPlane, r, Math.PI, 2 * Math.PI));
                        }
                        else
                        {
                            curves.Add(Arc.Create(arcPlane, r, a0, a1));
                        }
                    }
                    else if (s["mid"] != null)
                    {
                        curves.Add(Arc.Create(Proj(s["start"]), Proj(s["end"]), Proj(s["mid"])));
                    }
                    else
                    {
                        AddLine(Proj(s["start"]), Proj(s["end"]));
                    }
                }
            }

            // Polyline: {points:[...], closed:bool}
            if (p["polyline"] is JObject pl && pl["points"] is JArray pts && pts.Count > 1)
            {
                var list = pts.Select(Proj).ToList();
                for (int i = 0; i < list.Count - 1; i++) AddLine(list[i], list[i + 1]);
                if (pl["closed"]?.Value<bool>() == true) AddLine(list[list.Count - 1], list[0]);
            }

            // Rectangle (in the drawing plane's own X/Y directions): {origin, width, height} or {min, max} for plans
            if (p["rectangle"] is JObject rc)
            {
                XYZ o, u = plane.XVec, v = plane.YVec;
                double w, h;
                if (rc["min"] != null && rc["max"] != null)
                {
                    var a = Proj(rc["min"]); var b = Proj(rc["max"]);
                    o = a; var d = b - a;
                    w = d.DotProduct(u); h = d.DotProduct(v);
                }
                else
                {
                    o = Proj(rc["origin"]);
                    w = X.Ft(rc["width"]?.Value<double>() ?? 0);
                    h = X.Ft(rc["height"]?.Value<double>() ?? 0);
                }
                var p1 = o; var p2 = o + u * w; var p3 = p2 + v * h; var p4 = o + v * h;
                AddLine(p1, p2); AddLine(p2, p3); AddLine(p3, p4); AddLine(p4, p1);
            }

            return curves;
        }
    }
}
