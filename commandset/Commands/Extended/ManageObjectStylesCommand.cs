using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using RevitMCPCommandSet.Utils;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// manage_object_styles: Object Styles dialog. list categories/subcategories with projection & cut line weight,
    /// colour, pattern and material; set them; create subcategories.
    /// </summary>
    public class ManageObjectStylesCommand : ExtendedCommandBase
    {
        public override string CommandName => "manage_object_styles";
        public ManageObjectStylesCommand(UIApplication uiApp) : base(uiApp, "Manage Object Styles") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "list").ToLowerInvariant();

            switch (action)
            {
                case "list":
                {
                    string type = X.Str(p, "categoryType", "model").ToLowerInvariant();
                    var filter = X.Strings(p["categories"]);
                    var res = new List<object>();
                    foreach (Category c in doc.Settings.Categories)
                    {
                        if (filter.Count > 0 && !filter.Any(f => c.Name.Equals(f, StringComparison.OrdinalIgnoreCase) || ("OST_" + f).Equals(((BuiltInCategory)(int)X.L(c.Id)).ToString(), StringComparison.OrdinalIgnoreCase))) continue;
                        if (filter.Count == 0 && !c.CategoryType.ToString().Equals(type, StringComparison.OrdinalIgnoreCase)) continue;
                        res.Add(Describe(doc, c, true));
                    }
                    return X.Ok($"{res.Count} categories", res);
                }
                case "set":
                {
                    var name = X.Str(p, "category") ?? throw new ArgumentException("category required (e.g. 'Walls' or 'Doors:Swing')");
                    var c = Resolve(doc, name) ?? throw new ArgumentException($"Category '{name}' not found");
                    var r = X.Tx(doc, "Object style", () => { Apply(doc, c, p); return Describe(doc, c, false); });
                    return X.Ok($"Object style '{name}' updated.", r);
                }
                case "create_subcategory":
                {
                    var parentName = X.Str(p, "category") ?? throw new ArgumentException("category (parent) required");
                    var sub = X.Str(p, "name") ?? throw new ArgumentException("name required");
                    var parent = CategoryResolver.ResolveToCategory(doc, parentName) ?? throw new ArgumentException($"Category '{parentName}' not found");
                    if (!parent.CanAddSubcategory) return X.Fail($"'{parent.Name}' does not allow subcategories.");
                    var r = X.Tx(doc, "Subcategory", () => { var c = doc.Settings.Categories.NewSubcategory(parent, sub); Apply(doc, c, p); return Describe(doc, c, false); });
                    return X.Ok($"Subcategory '{parent.Name}:{sub}' created.", r);
                }
                default:
                    return X.Fail("action must be list, set or create_subcategory.");
            }
        }

        private static void Apply(Document doc, Category c, JObject p)
        {
            var pw = X.Num(p, "projectionWeight"); if (pw.HasValue) c.SetLineWeight((int)pw.Value, GraphicsStyleType.Projection);
            var cw = X.Num(p, "cutWeight"); if (cw.HasValue && c.GetLineWeight(GraphicsStyleType.Cut).HasValue) c.SetLineWeight((int)cw.Value, GraphicsStyleType.Cut);
            var col = ManageLineStylesCommand.ParseColor(p["color"]); if (col != null) c.LineColor = col;
            var pat = X.Str(p, "pattern");
            if (pat != null)
            {
                var id = pat.Equals("Solid", StringComparison.OrdinalIgnoreCase) ? LinePatternElement.GetSolidPatternId()
                    : new FilteredElementCollector(doc).OfClass(typeof(LinePatternElement)).FirstOrDefault(e => e.Name.Equals(pat, StringComparison.OrdinalIgnoreCase))?.Id
                      ?? throw new ArgumentException($"line pattern '{pat}' not found");
                c.SetLinePatternId(id, GraphicsStyleType.Projection);
            }
            var mat = X.Str(p, "material");
            if (mat != null)
                c.Material = new FilteredElementCollector(doc).OfClass(typeof(Material)).Cast<Material>().FirstOrDefault(m => m.Name.Equals(mat, StringComparison.OrdinalIgnoreCase))
                             ?? throw new ArgumentException($"material '{mat}' not found");
        }

        private static object Describe(Document doc, Category c, bool withSubs)
        {
            var col = c.LineColor;
            var patId = c.GetLinePatternId(GraphicsStyleType.Projection);
            return new
            {
                name = c.Parent != null ? $"{c.Parent.Name}:{c.Name}" : c.Name,
                projectionWeight = c.GetLineWeight(GraphicsStyleType.Projection),
                cutWeight = c.GetLineWeight(GraphicsStyleType.Cut),
                color = col != null && col.IsValid ? $"#{col.Red:X2}{col.Green:X2}{col.Blue:X2}" : null,
                pattern = patId == LinePatternElement.GetSolidPatternId() || patId == ElementId.InvalidElementId ? "Solid" : doc.GetElement(patId)?.Name,
                material = c.Material?.Name,
                subcategories = withSubs ? c.SubCategories.Cast<Category>().Select(s => s.Name).OrderBy(s => s).ToList() : null
            };
        }

        private static Category Resolve(Document doc, string name)
        {
            var parts = name.Split(new[] { ':' }, 2);
            var parent = CategoryResolver.ResolveToCategory(doc, parts[0].Trim());
            if (parent == null || parts.Length == 1) return parent;
            return parent.SubCategories.Cast<Category>().FirstOrDefault(s => s.Name.Equals(parts[1].Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}
