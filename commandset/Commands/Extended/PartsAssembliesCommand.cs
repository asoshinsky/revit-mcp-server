using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// parts_assemblies: create parts from layered elements, create assemblies and their shop-drawing views
    /// (sections, 3D, parts list, sheet).
    /// </summary>
    public class PartsAssembliesCommand : ExtendedCommandBase
    {
        public override string CommandName => "parts_assemblies";
        public PartsAssembliesCommand(UIApplication uiApp) : base(uiApp, "Parts & Assemblies") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action") ?? throw new ArgumentException("action required");
            var ids = X.Longs(p["elementIds"]).Select(X.Id).ToList();

            switch (action.ToLowerInvariant())
            {
                case "create_parts":
                {
                    if (ids.Count == 0) throw new ArgumentException("elementIds required");
                    var ok = ids.Where(i => PartUtils.AreElementsValidForCreateParts(doc, new List<ElementId> { i })).ToList();
                    if (ok.Count == 0) return X.Fail("None of these elements can be divided into parts.");
                    X.Tx(doc, "Create parts", () => { PartUtils.CreateParts(doc, ok); return 0; });
                    var parts = ok.SelectMany(i => PartUtils.GetAssociatedParts(doc, i, false, true)).Select(X.L).ToList();
                    return X.Ok($"Parts created for {ok.Count} element(s).", new { partIds = parts });
                }
                case "create_assembly":
                {
                    if (ids.Count == 0) throw new ArgumentException("elementIds required");
                    var naming = doc.GetElement(ids[0]).Category.Id;
                    string name = X.Str(p, "name");
                    var res = X.Tx(doc, "Create assembly", () =>
                    {
                        var ai = AssemblyInstance.Create(doc, ids, naming);
                        return ai;
                    });
                    if (name != null) X.Tx(doc, "Rename assembly", () => { res.AssemblyTypeName = name; return 0; });
                    return X.Ok($"Assembly '{res.AssemblyTypeName}' created.", new { assemblyId = X.L(res.Id) });
                }
                case "assembly_views":
                {
                    var aid = X.LongVal(p, "assemblyId") ?? throw new ArgumentException("assemblyId required");
                    var asm = doc.GetElement(X.Id(aid)) as AssemblyInstance ?? throw new ArgumentException("not an assembly");
                    var created = X.Tx(doc, "Assembly views", () =>
                    {
                        var list = new Dictionary<string, long>();
                        list["front"] = X.L(AssemblyViewUtils.CreateDetailSection(doc, asm.Id, AssemblyDetailViewOrientation.ElevationFront).Id);
                        list["top"] = X.L(AssemblyViewUtils.CreateDetailSection(doc, asm.Id, AssemblyDetailViewOrientation.ElevationTop).Id);
                        list["left"] = X.L(AssemblyViewUtils.CreateDetailSection(doc, asm.Id, AssemblyDetailViewOrientation.ElevationLeft).Id);
                        list["3d"] = X.L(AssemblyViewUtils.Create3DOrthographic(doc, asm.Id).Id);
                        list["partsList"] = X.L(AssemblyViewUtils.CreatePartList(doc, asm.Id).Id);
                        var tb = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsElementType().FirstElementId();
                        if (tb != null && tb != ElementId.InvalidElementId) list["sheet"] = X.L(AssemblyViewUtils.CreateSheet(doc, asm.Id, tb).Id);
                        return list;
                    });
                    return X.Ok("Assembly views created (use place_viewport to arrange them on the sheet).", created);
                }
                default:
                    return X.Fail("action must be create_parts, create_assembly or assembly_views.");
            }
        }
    }
}
