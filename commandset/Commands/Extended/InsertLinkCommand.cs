using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// insert_link: Insert tab. link_revit, link_cad, import_cad, image (place a raster image in a 2D view or sheet).
    /// Paths are paths on the computer running Revit.
    /// </summary>
    public class InsertLinkCommand : ExtendedCommandBase
    {
        public override string CommandName => "insert_link";
        public InsertLinkCommand(UIApplication uiApp) : base(uiApp, "Insert Link") { }

        protected override int TimeoutMs => 300000;

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string kind = X.Str(p, "kind") ?? throw new ArgumentException("kind required: link_revit, link_cad, import_cad, image");
            string path = X.Str(p, "path") ?? throw new ArgumentException("path required");
            if (!File.Exists(path)) return X.Fail($"File not found on this computer: {path}");

            switch (kind.ToLowerInvariant())
            {
                case "link_revit":
                {
                    var placement = X.Str(p, "placement", "origin").ToLowerInvariant() == "shared" ? ImportPlacement.Shared : ImportPlacement.Origin;
                    var res = X.Tx(doc, "Link Revit", () =>
                    {
                        var mp = ModelPathUtils.ConvertUserVisiblePathToModelPath(path);
                        var lt = RevitLinkType.Create(doc, mp, new RevitLinkOptions(X.Bool(p, "relativePath", true)));
                        var inst = RevitLinkInstance.Create(doc, lt.ElementId, placement);
                        return new { linkTypeId = X.L(lt.ElementId), instanceId = X.L(inst.Id), status = lt.LoadResult.ToString() };
                    });
                    return X.Ok($"Linked '{Path.GetFileName(path)}'.", res);
                }
                case "link_cad":
                case "import_cad":
                {
                    bool thisViewOnly = X.Bool(p, "currentViewOnly", false);
                    var view = X.ViewOrActive(app, p);
                    var o = new DWGImportOptions
                    {
                        Placement = X.Str(p, "placement", "origin").ToLowerInvariant() == "shared" ? ImportPlacement.Shared
                                  : X.Str(p, "placement", "origin").ToLowerInvariant() == "center" ? ImportPlacement.Centered : ImportPlacement.Origin,
                        ThisViewOnly = thisViewOnly,
                        Unit = ImportUnit.Default,
                        ColorMode = X.Str(p, "colors", "preserve").ToLowerInvariant() == "black" ? ImportColorMode.BlackAndWhite : ImportColorMode.Preserved,
                        OrientToView = true
                    };
                    var u = X.Str(p, "unit");
                    if (u != null) o.Unit = (ImportUnit)Enum.Parse(typeof(ImportUnit), u, true);
                    ElementId id = ElementId.InvalidElementId;
                    var ok = X.Tx(doc, kind, () => kind == "link_cad" ? doc.Link(path, o, view, out id) : doc.Import(path, o, view, out id));
                    return ok ? X.Ok($"{(kind == "link_cad" ? "Linked" : "Imported")} '{Path.GetFileName(path)}'.", new { elementId = X.L(id) })
                              : X.Fail("Revit could not link/import the file.");
                }
                case "image":
                {
                    var view = X.ViewOrActive(app, p);
                    var loc = X.Pt(p["location"]) ?? XYZ.Zero;
                    var id = X.Tx(doc, "Place image", () =>
                    {
                        var it = ImageType.Create(doc, new ImageTypeOptions(path, false, ImageTypeSource.Import));
                        var inst = ImageInstance.Create(doc, view, it.Id, new ImagePlacementOptions(loc, BoxPlacement.Center));
                        var w = X.Num(p, "widthMm");
                        if (w.HasValue) inst.Width = X.Ft(w.Value);
                        return inst.Id;
                    });
                    return X.Ok($"Image placed in '{view.Name}'.", new { elementId = X.L(id) });
                }
                default:
                    return X.Fail("kind must be link_revit, link_cad, import_cad or image.");
            }
        }
    }
}
