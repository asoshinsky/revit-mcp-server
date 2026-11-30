using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// manage_line_styles: list / create / modify line styles, list / create line patterns, list fill patterns.
    /// </summary>
    public class ManageLineStylesCommand : ExtendedCommandBase
    {
        public override string CommandName => "manage_line_styles";
        public ManageLineStylesCommand(UIApplication uiApp) : base(uiApp, "Manage Line Styles") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "list").ToLowerInvariant();
            var linesCat = doc.Settings.Categories.get_Item(BuiltInCategory.OST_Lines);

            switch (action)
            {
                case "list":
                {
                    var list = linesCat.SubCategories.Cast<Category>()
                        .OrderBy(c => c.Name)
                        .Select(c => Describe(doc, c))
                        .ToList();
                    return X.Ok($"{list.Count} line styles", list);
                }
                case "create":
                case "modify":
                {
                    string name = X.Str(p, "name") ?? throw new ArgumentException("name is required");
                    Category sub = null;
                    foreach (Category c in linesCat.SubCategories)
                        if (c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) sub = c;

                    if (action == "create" && sub != null)
                        return X.Fail($"Line style '{name}' already exists (use action 'modify').", Describe(doc, sub));
                    if (action == "modify" && sub == null)
                        return X.Fail($"Line style '{name}' not found.");

                    var result = X.Tx(doc, action + " line style", () =>
                    {
                        if (sub == null) sub = doc.Settings.Categories.NewSubcategory(linesCat, name);
                        var w = X.Num(p, "weight");
                        if (w.HasValue) sub.SetLineWeight((int)w.Value, GraphicsStyleType.Projection);
                        var col = ParseColor(p["color"]);
                        if (col != null) sub.LineColor = col;
                        string pat = X.Str(p, "pattern");
                        if (pat != null) sub.SetLinePatternId(FindPattern(doc, pat), GraphicsStyleType.Projection);
                        return Describe(doc, sub);
                    });
                    return X.Ok($"Line style {(action == "create" ? "created" : "updated")}.", result);
                }
                case "list_patterns":
                {
                    var pats = new FilteredElementCollector(doc).OfClass(typeof(LinePatternElement))
                        .Cast<LinePatternElement>()
                        .Select(e => new
                        {
                            id = X.L(e.Id),
                            name = e.Name,
                            segments = e.GetLinePattern().GetSegments()
                                .Select(s => new { type = s.Type.ToString(), lengthMm = X.Mm(s.Length) })
                        })
                        .OrderBy(e => e.name).ToList();
                    return X.Ok($"{pats.Count} line patterns (plus built-in 'Solid')", pats);
                }
                case "create_pattern":
                {
                    string name = X.Str(p, "name") ?? throw new ArgumentException("name is required");
                    if (!(p["segments"] is JArray segs) || segs.Count < 2)
                        throw new ArgumentException("segments required: e.g. [{type:'dash',lengthMm:6},{type:'space',lengthMm:3}]. Must start with dash/dot and alternate with space.");
                    var list = new List<LinePatternSegment>();
                    foreach (JObject s in segs)
                    {
                        var t = (s["type"]?.ToString() ?? "dash").ToLowerInvariant();
                        var st = t == "space" ? LinePatternSegmentType.Space
                               : t == "dot" ? LinePatternSegmentType.Dot
                               : LinePatternSegmentType.Dash;
                        double len = st == LinePatternSegmentType.Dot ? 0 : X.Ft(s["lengthMm"]?.Value<double>() ?? 3);
                        list.Add(new LinePatternSegment(st, len));
                    }
                    var id = X.Tx(doc, "Create line pattern", () =>
                    {
                        var lp = new LinePattern(name);
                        lp.SetSegments(list);
                        return LinePatternElement.Create(doc, lp).Id;
                    });
                    return X.Ok($"Line pattern '{name}' created.", new { id = X.L(id), name });
                }
                case "list_fill_patterns":
                {
                    var fills = new FilteredElementCollector(doc).OfClass(typeof(FillPatternElement))
                        .Cast<FillPatternElement>()
                        .Select(e => { var fp = e.GetFillPattern(); return new { id = X.L(e.Id), name = e.Name, target = fp.Target.ToString(), solid = fp.IsSolidFill }; })
                        .OrderBy(e => e.target).ThenBy(e => e.name).ToList();
                    return X.Ok($"{fills.Count} fill patterns", fills);
                }
                default:
                    return X.Fail($"Unknown action '{action}'. Use list, create, modify, list_patterns, create_pattern, list_fill_patterns.");
            }
        }

        private static object Describe(Document doc, Category sub)
        {
            var patId = sub.GetLinePatternId(GraphicsStyleType.Projection);
            string patName = patId == LinePatternElement.GetSolidPatternId() ? "Solid"
                : (doc.GetElement(patId) as LinePatternElement)?.Name ?? "Solid";
            var c = sub.LineColor;
            return new
            {
                name = sub.Name,
                graphicsStyleId = X.L(sub.GetGraphicsStyle(GraphicsStyleType.Projection).Id),
                weight = sub.GetLineWeight(GraphicsStyleType.Projection),
                color = c != null && c.IsValid ? $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}" : null,
                pattern = patName
            };
        }

        private static ElementId FindPattern(Document doc, string name)
        {
            if (name.Equals("Solid", StringComparison.OrdinalIgnoreCase)) return LinePatternElement.GetSolidPatternId();
            var e = new FilteredElementCollector(doc).OfClass(typeof(LinePatternElement)).Cast<LinePatternElement>()
                .FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (e == null) throw new ArgumentException($"Line pattern '{name}' not found (action 'list_patterns' shows them).");
            return e.Id;
        }

        internal static Color ParseColor(JToken t)
        {
            if (t == null || t.Type == JTokenType.Null) return null;
            if (t.Type == JTokenType.String)
            {
                var s = t.ToString().TrimStart('#');
                if (s.Length != 6) throw new ArgumentException("color must be '#RRGGBB' or {r,g,b}");
                return new Color(Convert.ToByte(s.Substring(0, 2), 16), Convert.ToByte(s.Substring(2, 2), 16), Convert.ToByte(s.Substring(4, 2), 16));
            }
            return new Color((byte)(t["r"]?.Value<int>() ?? 0), (byte)(t["g"]?.Value<int>() ?? 0), (byte)(t["b"]?.Value<int>() ?? 0));
        }
    }
}
