using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// manage_documents: list open documents, save, save_as, open (background or active), close (non-active),
    /// and copy_elements between open documents (types, drafting views, schedules, detail items...).
    /// </summary>
    public class ManageDocumentsCommand : ExtendedCommandBase
    {
        public override string CommandName => "manage_documents";
        public ManageDocumentsCommand(UIApplication uiApp) : base(uiApp, "Manage Documents") { }

        protected override int TimeoutMs => 300000;

        protected override object Run(UIApplication app, JObject p)
        {
            var active = app.ActiveUIDocument?.Document;
            string action = X.Str(p, "action", "list").ToLowerInvariant();

            Document Doc(string key)
            {
                var title = X.Str(p, key);
                if (title == null) return active;
                foreach (Document d in app.Application.Documents)
                    if (d.Title.Equals(title, StringComparison.OrdinalIgnoreCase) || d.Title.Equals(title + ".rvt", StringComparison.OrdinalIgnoreCase)
                        || (d.PathName ?? "").Equals(title, StringComparison.OrdinalIgnoreCase))
                        return d;
                throw new ArgumentException($"Open document '{title}' not found (action 'list' shows open documents).");
            }

            switch (action)
            {
                case "list":
                {
                    var docs = new List<object>();
                    foreach (Document d in app.Application.Documents)
                        docs.Add(new { title = d.Title, path = d.PathName, isActive = active != null && d.Equals(active), isFamily = d.IsFamilyDocument, isLink = d.IsLinked, isModified = d.IsModified, isWorkshared = d.IsWorkshared });
                    return X.Ok($"{docs.Count} open document(s)", docs);
                }
                case "save":
                {
                    var d = Doc("document");
                    if (string.IsNullOrEmpty(d.PathName)) return X.Fail("Document has never been saved; use save_as with a path.");
                    d.Save();
                    return X.Ok($"Saved '{d.Title}'.");
                }
                case "save_as":
                {
                    var d = Doc("document");
                    var path = X.Str(p, "path") ?? throw new ArgumentException("path required");
                    var opts = new SaveAsOptions { OverwriteExistingFile = X.Bool(p, "overwrite", false) };
                    if (d.IsWorkshared) opts.SetWorksharingOptions(new WorksharingSaveAsOptions { SaveAsCentral = X.Bool(p, "asCentral", false) });
                    d.SaveAs(path, opts);
                    return X.Ok($"Saved as '{path}'.");
                }
                case "open":
                {
                    var path = X.Str(p, "path") ?? throw new ArgumentException("path required");
                    if (X.Bool(p, "activate", false))
                    {
                        var u = app.OpenAndActivateDocument(path);
                        return X.Ok($"Opened and activated '{u.Document.Title}'.");
                    }
                    var mp = ModelPathUtils.ConvertUserVisiblePathToModelPath(path);
                    var oo = new OpenOptions();
                    if (X.Bool(p, "detach", false)) oo.DetachFromCentralOption = DetachFromCentralOption.DetachAndPreserveWorksets;
                    var d = app.Application.OpenDocumentFile(mp, oo);
                    return X.Ok($"Opened '{d.Title}' in the background (use its title with copy_elements or close).", new { title = d.Title });
                }
                case "close":
                {
                    var d = Doc("document");
                    if (active != null && d.Equals(active)) return X.Fail("The Revit API cannot close the active document. Switch to another document first.");
                    string title = d.Title;
                    d.Close(X.Bool(p, "save", false));
                    return X.Ok($"Closed '{title}'.");
                }
                case "copy_elements":
                {
                    var src = Doc("sourceDocument");
                    var dst = Doc("targetDocument");
                    if (src.Equals(dst)) return X.Fail("Source and target are the same document; use copy_elements instead.");
                    var ids = X.Longs(p["elementIds"]).Select(X.Id).ToList();
                    if (ids.Count == 0)
                    {
                        // Convenience: copy element types by name
                        var names = X.Strings(p["typeNames"]);
                        ids = new FilteredElementCollector(src).WhereElementIsElementType().Where(t => names.Contains(t.Name)).Select(t => t.Id).ToList();
                    }
                    if (ids.Count == 0) throw new ArgumentException("elementIds (in the source document) or typeNames required");
                    var opts = new CopyPasteOptions();
                    opts.SetDuplicateTypeNamesHandler(new UseDestinationTypes());
                    var newIds = X.Tx(dst, "Copy from " + src.Title, () =>
                    {
                        // Views (drafting, legends, schedules) need view-to-view copying of their content; the view element itself copies as a whole.
                        return ElementTransformUtils.CopyElements(src, ids, dst, Transform.Identity, opts).Select(X.L).ToList();
                    });
                    return X.Ok($"Copied {ids.Count} element(s) from '{src.Title}' to '{dst.Title}' ({newIds.Count} created).", new { newIds });
                }
                default:
                    return X.Fail("action must be list, save, save_as, open, close or copy_elements.");
            }
        }

        private class UseDestinationTypes : IDuplicateTypeNamesHandler
        {
            public DuplicateTypeAction OnDuplicateTypeNamesFound(DuplicateTypeNamesHandlerArgs args) => DuplicateTypeAction.UseDestinationTypes;
        }
    }
}
