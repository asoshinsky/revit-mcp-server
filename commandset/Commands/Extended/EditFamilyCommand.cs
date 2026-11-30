using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// edit_family: open a loaded family in the background, read or change its types and parameters,
    /// then load it back into the project (overwriting). In-place families can't be edited through the API.
    /// Operations run in order: add_parameters, add_types, rename_types, set_formulas, set_values, delete_types.
    /// </summary>
    public class EditFamilyCommand : ExtendedCommandBase
    {
        public override string CommandName => "edit_family";
        public EditFamilyCommand(UIApplication uiApp) : base(uiApp, "Edit Family") { }

        protected override int TimeoutMs => 300000;

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            if (doc.IsFamilyDocument) return X.Fail("Run this from a project, not from the family editor.");

            Family fam = null;
            var fid = X.LongVal(p, "familyId");
            if (fid.HasValue)
            {
                var e = doc.GetElement(X.Id(fid.Value));
                fam = e as Family ?? (e as FamilySymbol)?.Family ?? (e as FamilyInstance)?.Symbol?.Family;
            }
            var fname = X.Str(p, "familyName");
            if (fam == null && fname != null)
                fam = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>()
                    .FirstOrDefault(f => f.Name.Equals(fname, StringComparison.OrdinalIgnoreCase));
            if (fam == null) throw new ArgumentException("familyId (family, type or instance) or familyName required");
            if (fam.IsInPlace) return X.Fail("In-place families cannot be edited through the Revit API.");
            if (!fam.IsEditable) return X.Fail($"Family '{fam.Name}' is not editable (system or protected family).");

            string action = X.Str(p, "action", "read").ToLowerInvariant();
            var famDoc = doc.EditFamily(fam);
            try
            {
                var fm = famDoc.FamilyManager;
                if (action == "read") return X.Ok($"Family '{fam.Name}'", Read(famDoc));
                if (action != "modify") return X.Fail("action must be read or modify.");

                var log = new List<string>();
                using (var t = new Transaction(famDoc, "MCP: Edit family"))
                {
                    t.Start();

                    if (p["add_parameters"] is JArray addP)
                        foreach (JObject a in addP)
                        {
                            string n = a["name"].ToString();
                            if (fm.get_Parameter(n) != null) { log.Add($"parameter '{n}' already exists"); continue; }
                            fm.AddParameter(n, Group(a["group"]?.ToString()), Spec(a["type"]?.ToString()), a["isInstance"]?.Value<bool>() ?? false);
                            log.Add($"added parameter '{n}'");
                        }

                    if (p["add_types"] is JArray addT)
                        foreach (var n in addT.Select(x => x.ToString()))
                        {
                            if (fm.Types.Cast<FamilyType>().Any(ft => ft.Name == n)) { log.Add($"type '{n}' exists"); continue; }
                            fm.NewType(n); log.Add($"added type '{n}'");
                        }

                    if (p["rename_types"] is JObject ren)
                        foreach (var kv in ren)
                        {
                            fm.CurrentType = TypeNamed(fm, kv.Key);
                            fm.RenameCurrentType(kv.Value.ToString());
                            log.Add($"renamed type '{kv.Key}' -> '{kv.Value}'");
                        }

                    if (p["set_formulas"] is JObject forms)
                        foreach (var kv in forms)
                        {
                            var fp = fm.get_Parameter(kv.Key) ?? throw new ArgumentException($"parameter '{kv.Key}' not found");
                            fm.SetFormula(fp, string.IsNullOrEmpty(kv.Value?.ToString()) ? null : kv.Value.ToString());
                            log.Add($"formula '{kv.Key}' = {kv.Value}");
                        }

                    // set_values: { "TypeName" or "*": { "Width": 900, "Material": "Oak" } }  (lengths in mm)
                    if (p["set_values"] is JObject vals)
                        foreach (var tv in vals)
                        {
                            var types = tv.Key == "*" ? fm.Types.Cast<FamilyType>().ToList() : new List<FamilyType> { TypeNamed(fm, tv.Key) };
                            foreach (var ft in types)
                            {
                                fm.CurrentType = ft;
                                foreach (var pv in (JObject)tv.Value)
                                {
                                    var fp = fm.get_Parameter(pv.Key) ?? throw new ArgumentException($"parameter '{pv.Key}' not found");
                                    SetValue(famDoc, fm, fp, pv.Value);
                                }
                                log.Add($"values set on type '{ft.Name}'");
                            }
                        }

                    if (p["delete_types"] is JArray delT)
                        foreach (var n in delT.Select(x => x.ToString()))
                        {
                            fm.CurrentType = TypeNamed(fm, n);
                            fm.DeleteCurrentType();
                            log.Add($"deleted type '{n}'");
                        }

                    t.Commit();
                }

                famDoc.LoadFamily(doc, new OverwriteLoadOptions());
                return X.Ok($"Family '{fam.Name}' updated and reloaded into the project.", new { changes = log });
            }
            finally
            {
                famDoc.Close(false);
            }
        }

        private static object Read(Document famDoc)
        {
            var fm = famDoc.FamilyManager;
            var pars = fm.GetParameters().Select(fp => new
            {
                name = fp.Definition.Name,
                isInstance = fp.IsInstance,
                isShared = fp.IsShared,
                formula = fp.Formula,
                storage = fp.StorageType.ToString(),
                spec = fp.Definition.GetDataType()?.TypeId
            }).OrderBy(x => x.name).ToList();

            var types = new List<object>();
            foreach (FamilyType ft in fm.Types)
            {
                var values = new Dictionary<string, object>();
                foreach (FamilyParameter fp in fm.GetParameters())
                {
                    if (!ft.HasValue(fp)) continue;
                    switch (fp.StorageType)
                    {
                        case StorageType.Double:
                            var d = ft.AsDouble(fp) ?? 0;
                            values[fp.Definition.Name] = fp.Definition.GetDataType() == SpecTypeId.Length ? X.Mm(d) : Math.Round(d, 6);
                            break;
                        case StorageType.Integer: values[fp.Definition.Name] = ft.AsInteger(fp); break;
                        case StorageType.String: values[fp.Definition.Name] = ft.AsString(fp); break;
                        case StorageType.ElementId:
                            var id = ft.AsElementId(fp);
                            values[fp.Definition.Name] = id == null || id == ElementId.InvalidElementId ? null : famDoc.GetElement(id)?.Name;
                            break;
                    }
                }
                types.Add(new { name = ft.Name, values });
            }
            return new { category = famDoc.OwnerFamily?.FamilyCategory?.Name, parameters = pars, types };
        }

        private static FamilyType TypeNamed(FamilyManager fm, string name) =>
            fm.Types.Cast<FamilyType>().FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"family type '{name}' not found");

        private static void SetValue(Document famDoc, FamilyManager fm, FamilyParameter fp, JToken v)
        {
            switch (fp.StorageType)
            {
                case StorageType.Double:
                    double d = v.Value<double>();
                    fm.Set(fp, fp.Definition.GetDataType() == SpecTypeId.Length ? X.Ft(d) : fp.Definition.GetDataType() == SpecTypeId.Angle ? d * Math.PI / 180 : d);
                    break;
                case StorageType.Integer:
                    fm.Set(fp, v.Type == JTokenType.Boolean ? (v.Value<bool>() ? 1 : 0) : v.Value<int>());
                    break;
                case StorageType.String:
                    fm.Set(fp, v.ToString());
                    break;
                case StorageType.ElementId:
                    // material (by name) or element id
                    if (v.Type == JTokenType.Integer) { fm.Set(fp, X.Id(v.Value<long>())); break; }
                    var mat = new FilteredElementCollector(famDoc).OfClass(typeof(Material)).FirstOrDefault(m => m.Name.Equals(v.ToString(), StringComparison.OrdinalIgnoreCase))
                              ?? throw new ArgumentException($"material '{v}' not found in the family");
                    fm.Set(fp, mat.Id);
                    break;
            }
        }

        private static ForgeTypeId Spec(string s)
        {
            switch ((s ?? "length").ToLowerInvariant())
            {
                case "length": return SpecTypeId.Length;
                case "area": return SpecTypeId.Area;
                case "volume": return SpecTypeId.Volume;
                case "angle": return SpecTypeId.Angle;
                case "number": return SpecTypeId.Number;
                case "integer": return SpecTypeId.Int.Integer;
                case "text": return SpecTypeId.String.Text;
                case "yesno": return SpecTypeId.Boolean.YesNo;
                case "material": return SpecTypeId.Reference.Material;
                case "url": return SpecTypeId.String.Url;
                default: throw new ArgumentException($"Unknown parameter type '{s}'. Use length, area, volume, angle, number, integer, text, yesno, material, url.");
            }
        }

        private static ForgeTypeId Group(string s)
        {
            switch ((s ?? "data").ToLowerInvariant())
            {
                case "dimensions": case "geometry": return GroupTypeId.Geometry;
                case "constraints": return GroupTypeId.Constraints;
                case "materials": return GroupTypeId.Materials;
                case "identity": case "identitydata": return GroupTypeId.IdentityData;
                case "text": return GroupTypeId.Text;
                case "construction": return GroupTypeId.Construction;
                case "graphics": return GroupTypeId.Graphics;
                case "visibility": return GroupTypeId.Visibility;
                default: return GroupTypeId.Data;
            }
        }

        private class OverwriteLoadOptions : IFamilyLoadOptions
        {
            public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues) { overwriteParameterValues = true; return true; }
            public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
            {
                source = FamilySource.Family; overwriteParameterValues = true; return true;
            }
        }
    }
}
