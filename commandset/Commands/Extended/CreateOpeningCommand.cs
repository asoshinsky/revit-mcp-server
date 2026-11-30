using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// create_opening: wall opening (rectangular), opening in a floor/roof/ceiling (by face/vertical, from a boundary),
    /// and shaft openings between two levels.
    /// </summary>
    public class CreateOpeningCommand : ExtendedCommandBase
    {
        public override string CommandName => "create_opening";
        public CreateOpeningCommand(UIApplication uiApp) : base(uiApp, "Create Opening") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string kind = X.Str(p, "kind", "wall").ToLowerInvariant();

            switch (kind)
            {
                case "wall":
                {
                    var wall = doc.GetElement(X.Id(X.LongVal(p, "hostId") ?? throw new ArgumentException("hostId (wall) required"))) as Wall
                               ?? throw new ArgumentException("hostId is not a wall");
                    var lc = (LocationCurve)wall.Location;
                    var line = lc.Curve as Line ?? throw new ArgumentException("Only straight walls are supported.");
                    var dir = (line.GetEndPoint(1) - line.GetEndPoint(0)).Normalize();
                    double baseZ = (doc.GetElement(wall.LevelId) as Level)?.Elevation ?? 0;
                    baseZ += wall.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET)?.AsDouble() ?? 0;

                    XYZ p1, p2;
                    if (p["min"] != null && p["max"] != null) { p1 = X.Pt(p["min"]); p2 = X.Pt(p["max"]); }
                    else
                    {
                        // centre distance along wall from its start, width, height, sill height above wall base
                        double along = X.Ft(X.Num(p, "distanceAlongWall") ?? throw new ArgumentException("give min/max points or distanceAlongWall + width + height"));
                        double w = X.Ft(X.Num(p, "width") ?? 1000), h = X.Ft(X.Num(p, "height") ?? 2100), sill = X.Ft(X.Num(p, "sillHeight") ?? 0);
                        var c = line.GetEndPoint(0) + dir * along;
                        p1 = new XYZ(c.X, c.Y, baseZ + sill) - dir * (w / 2);
                        p2 = new XYZ(c.X, c.Y, baseZ + sill + h) + dir * (w / 2);
                    }
                    var id = X.Tx(doc, "Wall opening", () => doc.Create.NewOpening(wall, p1, p2).Id);
                    return X.Ok("Wall opening created.", new { elementId = X.L(id) });
                }
                case "host_face":
                case "host_vertical":
                {
                    var host = doc.GetElement(X.Id(X.LongVal(p, "hostId") ?? throw new ArgumentException("hostId (floor/roof/ceiling) required")))
                               ?? throw new ArgumentException("host not found");
                    var curves = Boundary(p);
                    var id = X.Tx(doc, "Opening", () => doc.Create.NewOpening(host, curves, kind == "host_face").Id);
                    return X.Ok($"Opening cut in {X.CatName(host)}.", new { elementId = X.L(id) });
                }
                case "shaft":
                {
                    Level L(string idKey, string nameKey)
                    {
                        var id = X.LongVal(p, idKey);
                        if (id.HasValue) return doc.GetElement(X.Id(id.Value)) as Level;
                        var n = X.Str(p, nameKey);
                        return new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().FirstOrDefault(l => l.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
                    }
                    var bottom = L("baseLevelId", "baseLevelName") ?? throw new ArgumentException("baseLevelId or baseLevelName required");
                    var top = L("topLevelId", "topLevelName") ?? throw new ArgumentException("topLevelId or topLevelName required");
                    var curves = Boundary(p, bottom.Elevation);
                    var id = X.Tx(doc, "Shaft opening", () => doc.Create.NewOpening(bottom, top, curves).Id);
                    return X.Ok($"Shaft opening from '{bottom.Name}' to '{top.Name}'.", new { elementId = X.L(id) });
                }
                default:
                    return X.Fail("kind must be wall, host_face, host_vertical or shaft.");
            }
        }

        /// <summary>Closed boundary from 'points' (polygon) or 'rectangle' {min,max}.</summary>
        private static CurveArray Boundary(JObject p, double zFt = double.NaN)
        {
            var pts = new List<XYZ>();
            if (p["points"] is JArray arr && arr.Count >= 3) pts = arr.Select(t => X.Pt(t)).ToList();
            else if (p["rectangle"] is JObject r)
            {
                var a = X.Pt(r["min"]); var b = X.Pt(r["max"]);
                pts = new List<XYZ> { a, new XYZ(b.X, a.Y, a.Z), new XYZ(b.X, b.Y, a.Z), new XYZ(a.X, b.Y, a.Z) };
            }
            else throw new ArgumentException("boundary required: 'points' (3+) or 'rectangle' {min,max}");
            if (!double.IsNaN(zFt)) pts = pts.Select(q => new XYZ(q.X, q.Y, zFt)).ToList();
            var ca = new CurveArray();
            for (int i = 0; i < pts.Count; i++) ca.Append(Line.CreateBound(pts[i], pts[(i + 1) % pts.Count]));
            return ca;
        }
    }
}
