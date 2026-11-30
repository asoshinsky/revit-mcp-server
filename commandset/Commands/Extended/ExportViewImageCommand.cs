using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// export_view_image: export a view or sheet to PNG so Claude can look at the result.
    /// The MCP server reads the file and returns it as an image.
    /// </summary>
    public class ExportViewImageCommand : ExtendedCommandBase
    {
        public override string CommandName => "export_view_image";
        public ExportViewImageCommand(UIApplication uiApp) : base(uiApp, "Export View Image") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            var view = X.ViewOrActive(app, p);
            if (view.IsTemplate) return X.Fail("Cannot export a view template.");

            int px = (int)Math.Max(400, Math.Min(4000, X.Num(p, "pixelSize") ?? 1600));
            string folder = X.Str(p, "folder") ?? Path.Combine(Path.GetTempPath(), "revit-mcp-images");
            Directory.CreateDirectory(folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string baseName = "mcp_" + stamp;

            var opts = new ImageExportOptions
            {
                ExportRange = ExportRange.SetOfViews,
                FilePath = Path.Combine(folder, baseName),
                HLRandWFViewsFileType = ImageFileType.PNG,
                ShadowViewsFileType = ImageFileType.PNG,
                ImageResolution = ImageResolution.DPI_150,
                ZoomType = ZoomFitType.FitToPage,
                FitDirection = FitDirectionType.Horizontal,
                PixelSize = px
            };
            opts.SetViewsAndSheets(new List<ElementId> { view.Id });

            doc.ExportImage(opts);

            var file = new DirectoryInfo(folder).GetFiles(baseName + "*.png")
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
            if (file == null) return X.Fail($"Revit did not produce an image for '{view.Name}'.");

            return X.Ok($"Exported '{view.Name}' ({view.ViewType}) to PNG.",
                new { path = file.FullName, viewId = X.L(view.Id), viewName = view.Name, pixelSize = px, bytes = file.Length });
        }
    }
}
