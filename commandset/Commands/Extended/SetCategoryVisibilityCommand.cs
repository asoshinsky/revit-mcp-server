using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using RevitMCPCommandSet.Utils;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// set_category_visibility: the category part of Visibility/Graphics. Hide/show categories and
    /// subcategories ("Doors:Swing") in one or more views or view templates, or list what is hidden.
    /// </summary>
    public class SetCategoryVisibilityCommand : ExtendedCommandBase
    {
        public override string CommandName => "set_category_visibility";
        public SetCategoryVisibilityCommand(UIApplication uiApp) : base(uiApp, "Set Category Visibility") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "set").ToLowerInvariant();

            var views = X.Longs(p["viewIds"]).Select(i => doc.GetElement(X.Id(i)) as View).Where(v => v != null).ToList();
            if (views.Count == 0) views.Add(X.ViewOrActive(app, p));

            if (action == "list_hidden")
            {
                var res = views.Select(v => new
                {
                    viewId = X.L(v.Id),
                    view = v.Name,
                    controlledByTemplate = v.ViewTemplateId != ElementId.InvalidElementId ? (doc.GetElement(v.ViewTemplateId)?.Name) : null,
                    hidden = AllCategories(doc).Where(c => v.CanCategoryBeHidden(c.Id) && v.GetCategoryHidden(c.Id)).Select(c => Label(c)).OrderBy(s => s).ToList()
                }).ToList();
                return X.Ok("Hidden categories per view", res);
            }

            bool visible = X.Bool(p, "visible", false);
            var names = X.Strings(p["categories"]);
            if (names.Count == 0) throw new ArgumentException("categories required, e.g. ['Furniture', 'Doors:Swing']");
            var cats = names.Select(n => Resolve(doc, n) ?? throw new ArgumentException($"Category '{n}' not found")).ToList();

            var report = new List<object>();
            int ok = 0;
            X.Tx(doc, visible ? "Show categories" : "Hide categories", () =>
            {
                foreach (var v in views)
                {
                    var target = v;
                    // If V/G is controlled by a template, the view itself can't change; say so instead of failing silently.
                    if (!v.IsTemplate && v.ViewTemplateId != ElementId.InvalidElementId && X.Bool(p, "applyToTemplate", false))
                        target = doc.GetElement(v.ViewTemplateId) as View ?? v;

                    foreach (var c in cats)
                    {
                        if (!target.CanCategoryBeHidden(c.Id))
                        {
                            string why = !target.IsTemplate && target.ViewTemplateId != ElementId.InvalidElementId
                                ? $"controlled by view template '{doc.GetElement(target.ViewTemplateId)?.Name}' (pass applyToTemplate:true to change the template)"
                                : "this category can't be hidden in this view";
                            report.Add(new { view = target.Name, category = Label(c), ok = false, reason = why });
                            continue;
                        }
                        try
                        {
                            target.SetCategoryHidden(c.Id, !visible);
                            report.Add(new { view = target.Name, category = Label(c), ok = true });
                            ok++;
                        }
                        catch (Exception ex)
                        {
                            report.Add(new { view = target.Name, category = Label(c), ok = false, reason = ex.Message });
                        }
                    }
                }
                return 0;
            });
            return X.Ok($"{(visible ? "Shown" : "Hidden")}: {ok} of {report.Count} category/view combinations.", report);
        }

        private static string Label(Category c) => c.Parent != null ? $"{c.Parent.Name}:{c.Name}" : c.Name;

        private static IEnumerable<Category> AllCategories(Document doc)
        {
            foreach (Category c in doc.Settings.Categories)
            {
                yield return c;
                foreach (Category s in c.SubCategories) yield return s;
            }
        }

        private static Category Resolve(Document doc, string name)
        {
            var parts = name.Split(new[] { ':' }, 2);
            var parent = CategoryResolver.ResolveToCategory(doc, parts[0].Trim());
            if (parent == null || parts.Length == 1) return parent;
            foreach (Category s in parent.SubCategories)
                if (s.Name.Equals(parts[1].Trim(), StringComparison.OrdinalIgnoreCase)) return s;
            return null;
        }
    }
}
