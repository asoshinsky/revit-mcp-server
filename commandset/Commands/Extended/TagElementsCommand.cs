using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// tag_elements: tag any taggable elements (doors, windows, equipment, keynotes, materials...) in a view,
    /// by element ids or by category, optionally only the untagged ones. Action 'list_tag_types' lists loaded tags.
    /// </summary>
    public class TagElementsCommand : ExtendedCommandBase
    {
        public override string CommandName => "tag_elements";
        public TagElementsCommand(UIApplication uiApp) : base(uiApp, "Tag Elements") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "tag").ToLowerInvariant();

            if (action == "list_tag_types")
            {
                string search = X.Str(p, "search");
                var tags = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                    .Where(s => s.Category != null && s.Category.IsTagCategory)
                    .Where(s => search == null || (s.FamilyName + " " + s.Name + " " + s.Category.Name).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(s => new { typeId = X.L(s.Id), family = s.FamilyName, type = s.Name, tagCategory = s.Category.Name })
                    .OrderBy(s => s.tagCategory).ThenBy(s => s.family).Take(300).ToList();
                return X.Ok($"{tags.Count} tag types", tags);
            }

            var view = X.ViewOrActive(app, p);
            bool onlyUntagged = X.Bool(p, "onlyUntagged", true);
            bool leader = X.Bool(p, "addLeader", false);
            var orientation = (X.Str(p, "orientation", "horizontal").ToLowerInvariant()) == "vertical"
                ? TagOrientation.Vertical : TagOrientation.Horizontal;
            var offTok = p["offset"];
            XYZ offset = offTok != null ? X.Pt(offTok) : XYZ.Zero;
            var tagTypeId = X.LongVal(p, "tagTypeId");
            string mode = X.Str(p, "tagMode", "category").ToLowerInvariant();
            var tagMode = mode == "material" ? TagMode.TM_ADDBY_MATERIAL
                        : mode == "multicategory" ? TagMode.TM_ADDBY_MULTICATEGORY
                        : TagMode.TM_ADDBY_CATEGORY;

            // Targets
            List<Element> targets;
            var ids = X.Longs(p["elementIds"]);
            if (ids.Count > 0)
                targets = ids.Select(i => doc.GetElement(X.Id(i))).Where(e => e != null).ToList();
            else
            {
                var cats = X.Strings(p["categories"]);
                if (cats.Count == 0) throw new ArgumentException("Give elementIds or categories (e.g. ['Doors','Windows']).");
                targets = new List<Element>();
                foreach (var c in cats)
                {
                    var catId = RevitMCPCommandSet.Utils.CategoryResolver.ResolveToId(doc, c)
                        ?? throw new ArgumentException($"Unknown category '{c}'.");
                    targets.AddRange(new FilteredElementCollector(doc, view.Id).OfCategoryId(catId).WhereElementIsNotElementType().ToElements());
                }
            }

            // Already tagged in this view
            var tagged = new HashSet<long>();
            if (onlyUntagged)
            {
                foreach (IndependentTag t in new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)))
                {
                    foreach (var tid in t.GetTaggedLocalElementIds()) tagged.Add(X.L(tid));
                }
            }

            var skipped = new List<object>();
            var created = X.Tx(doc, "Tag elements", () =>
            {
                var result = new List<object>();
                foreach (var e in targets)
                {
                    if (onlyUntagged && tagged.Contains(X.L(e.Id))) { skipped.Add(new { id = X.L(e.Id), reason = "already tagged" }); continue; }
                    if (e is Autodesk.Revit.DB.Architecture.Room) { skipped.Add(new { id = X.L(e.Id), reason = "rooms: use tag_all_rooms" }); continue; }
                    var pt = Anchor(e, view);
                    if (pt == null) { skipped.Add(new { id = X.L(e.Id), reason = "no location in this view" }); continue; }
                    pt = pt + offset;
                    try
                    {
                        IndependentTag tag = tagTypeId.HasValue
                            ? IndependentTag.Create(doc, X.Id(tagTypeId.Value), view.Id, new Reference(e), leader, orientation, pt)
                            : IndependentTag.Create(doc, view.Id, new Reference(e), leader, tagMode, orientation, pt);
                        result.Add(new { elementId = X.L(e.Id), tagId = X.L(tag.Id) });
                    }
                    catch (Exception ex)
                    {
                        skipped.Add(new { id = X.L(e.Id), reason = ex.Message });
                    }
                }
                return result;
            });

            return X.Ok($"Created {created.Count} tag(s) in '{view.Name}', skipped {skipped.Count}.",
                new { viewId = X.L(view.Id), tags = created, skipped = skipped.Take(50) });
        }

        private static XYZ Anchor(Element e, View view)
        {
            if (e.Location is LocationPoint lp) return lp.Point;
            if (e.Location is LocationCurve lc) return lc.Curve.Evaluate(0.5, true);
            var bb = e.get_BoundingBox(view);
            return bb == null ? null : (bb.Min + bb.Max) / 2;
        }
    }
}
