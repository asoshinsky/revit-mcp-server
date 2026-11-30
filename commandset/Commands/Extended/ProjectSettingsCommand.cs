using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// project_settings: units, project information, global parameters, base/survey points and true north (read),
    /// design options (read), starting view, keynote table reload.
    /// </summary>
    public class ProjectSettingsCommand : ExtendedCommandBase
    {
        public override string CommandName => "project_settings";
        public ProjectSettingsCommand(UIApplication uiApp) : base(uiApp, "Project Settings") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action") ?? throw new ArgumentException("action required");
            action = action.ToLowerInvariant();

            switch (action)
            {
                case "get_units":
                {
                    var units = doc.GetUnits();
                    var specs = new Dictionary<string, ForgeTypeId> { ["length"] = SpecTypeId.Length, ["area"] = SpecTypeId.Area, ["volume"] = SpecTypeId.Volume, ["angle"] = SpecTypeId.Angle };
                    var res = specs.ToDictionary(kv => kv.Key, kv => { var fo = units.GetFormatOptions(kv.Value); return new { unit = fo.UseDefault ? "default" : fo.GetUnitTypeId().TypeId, accuracy = fo.UseDefault ? (double?)null : fo.Accuracy }; });
                    return X.Ok("Project units", res);
                }
                case "set_units":
                {
                    // spec: length|area|volume|angle ; unit: millimeters|meters|centimeters|feetFractionalInches|squareMeters|cubicMeters|degrees ; accuracy e.g. 1, 0.01
                    string spec = X.Str(p, "spec", "length").ToLowerInvariant();
                    string unit = X.Str(p, "unit") ?? throw new ArgumentException("unit required");
                    var specId = spec == "area" ? SpecTypeId.Area : spec == "volume" ? SpecTypeId.Volume : spec == "angle" ? SpecTypeId.Angle : SpecTypeId.Length;
                    var unitProp = typeof(UnitTypeId).GetProperties().FirstOrDefault(pr => pr.Name.Equals(unit, StringComparison.OrdinalIgnoreCase))
                                   ?? throw new ArgumentException($"Unknown unit '{unit}' (use a UnitTypeId name like Millimeters, Meters, SquareMeters, Degrees).");
                    var unitId = (ForgeTypeId)unitProp.GetValue(null);
                    X.Tx(doc, "Units", () =>
                    {
                        var units = doc.GetUnits();
                        var fo = new FormatOptions(unitId);
                        var acc = X.Num(p, "accuracy");
                        if (acc.HasValue) fo.Accuracy = acc.Value;
                        units.SetFormatOptions(specId, fo);
                        doc.SetUnits(units);
                        return 0;
                    });
                    return X.Ok($"{spec} units set to {unitProp.Name}.");
                }
                case "set_project_info":
                {
                    if (!(p["values"] is JObject vals)) throw new ArgumentException("values required, e.g. {\"Project Name\":\"...\",\"Client Name\":\"...\"}");
                    var pi = doc.ProjectInformation;
                    var log = new List<string>();
                    X.Tx(doc, "Project information", () =>
                    {
                        foreach (var kv in vals)
                        {
                            var par = pi.LookupParameter(kv.Key);
                            if (par == null || par.IsReadOnly) { log.Add($"'{kv.Key}' not found or read-only"); continue; }
                            if (par.StorageType == StorageType.String) par.Set(kv.Value.ToString());
                            else if (par.StorageType == StorageType.Integer) par.Set(kv.Value.Value<int>());
                            else if (par.StorageType == StorageType.Double) par.Set(kv.Value.Value<double>());
                            log.Add($"'{kv.Key}' set");
                        }
                        return 0;
                    });
                    return X.Ok("Project information updated.", log);
                }
                case "list_global_parameters":
                {
                    var res = GlobalParametersManager.GetAllGlobalParameters(doc).Select(id => doc.GetElement(id) as GlobalParameter).Where(g => g != null)
                        .Select(g => new { id = X.L(g.Id), name = g.Name, formula = g.GetFormula(), value = GpValue(g), spec = g.GetDefinition().GetDataType()?.TypeId, isReporting = g.IsReporting }).ToList();
                    return X.Ok($"{res.Count} global parameters", res);
                }
                case "set_global_parameter":
                {
                    string name = X.Str(p, "name") ?? throw new ArgumentException("name required");
                    var id = GlobalParametersManager.FindByName(doc, name);
                    var r = X.Tx(doc, "Global parameter", () =>
                    {
                        GlobalParameter g;
                        if (id == ElementId.InvalidElementId)
                        {
                            string type = X.Str(p, "type", "length").ToLowerInvariant();
                            var spec = type == "number" ? SpecTypeId.Number : type == "integer" ? SpecTypeId.Int.Integer : type == "text" ? SpecTypeId.String.Text
                                     : type == "yesno" ? SpecTypeId.Boolean.YesNo : type == "area" ? SpecTypeId.Area : type == "angle" ? SpecTypeId.Angle : SpecTypeId.Length;
                            g = GlobalParameter.Create(doc, name, spec);
                        }
                        else g = (GlobalParameter)doc.GetElement(id);

                        string formula = X.Str(p, "formula");
                        if (formula != null) g.SetFormula(formula);
                        else if (p["value"] != null)
                        {
                            var v = p["value"];
                            var dt = g.GetDefinition().GetDataType();
                            if (dt == SpecTypeId.String.Text) g.SetValue(new StringParameterValue(v.ToString()));
                            else if (dt == SpecTypeId.Int.Integer || dt == SpecTypeId.Boolean.YesNo) g.SetValue(new IntegerParameterValue(v.Type == JTokenType.Boolean ? (v.Value<bool>() ? 1 : 0) : v.Value<int>()));
                            else if (dt == SpecTypeId.Length) g.SetValue(new DoubleParameterValue(X.Ft(v.Value<double>())));
                            else if (dt == SpecTypeId.Angle) g.SetValue(new DoubleParameterValue(v.Value<double>() * Math.PI / 180));
                            else g.SetValue(new DoubleParameterValue(v.Value<double>()));
                        }

                        // associate: [{elementId, parameter}]
                        if (p["associate"] is JArray assoc)
                            foreach (JObject a in assoc)
                            {
                                var e = doc.GetElement(X.Id(a["elementId"].Value<long>()));
                                var par = e?.LookupParameter(a["parameter"].ToString()) ?? throw new ArgumentException($"parameter '{a["parameter"]}' not found on {a["elementId"]}");
                                par.AssociateWithGlobalParameter(g.Id);
                            }
                        return new { id = X.L(g.Id), name = g.Name, value = GpValue(g) };
                    });
                    return X.Ok($"Global parameter '{name}' saved.", r);
                }
                case "get_location":
                {
                    var pbp = BasePoint.GetProjectBasePoint(doc);
                    var sp = BasePoint.GetSurveyPoint(doc);
                    var pos = doc.ActiveProjectLocation.GetProjectPosition(XYZ.Zero);
                    return X.Ok("Project location", new
                    {
                        location = doc.ActiveProjectLocation.Name,
                        siteName = doc.SiteLocation?.PlaceName,
                        projectBasePoint = X.P(pbp.Position),
                        surveyPoint = X.P(sp.Position),
                        sharedCoordinatesAtOrigin = new { eastWest = X.Mm(pos.EastWest), northSouth = X.Mm(pos.NorthSouth), elevation = X.Mm(pos.Elevation), angleToTrueNorthDeg = Math.Round(pos.Angle * 180 / Math.PI, 4) }
                    });
                }
                case "list_design_options":
                {
                    var opts = new FilteredElementCollector(doc).OfClass(typeof(DesignOption)).Cast<DesignOption>()
                        .Select(o => new { id = X.L(o.Id), name = o.Name, isPrimary = o.IsPrimary, set = doc.GetElement(o.get_Parameter(BuiltInParameter.OPTION_SET_ID)?.AsElementId() ?? ElementId.InvalidElementId)?.Name }).ToList();
                    return X.Ok($"{opts.Count} design options (read-only: the API can't create options or option sets)", opts);
                }
                case "set_starting_view":
                {
                    var view = X.ViewOrActive(app, p);
                    X.Tx(doc, "Starting view", () => { StartingViewSettings.GetStartingViewSettings(doc).ViewId = view.Id; return 0; });
                    return X.Ok($"Starting view set to '{view.Name}'.");
                }
                case "reload_keynotes":
                {
                    var kt = KeynoteTable.GetKeynoteTable(doc);
                    var res = X.Tx(doc, "Reload keynotes", () => kt.Reload(null));
                    return X.Ok($"Keynote table reload: {res}.");
                }
                default:
                    return X.Fail("Unknown action.");
            }
        }

        private static object GpValue(GlobalParameter g)
        {
            var v = g.GetValue();
            if (v is DoubleParameterValue d) return g.GetDefinition().GetDataType() == SpecTypeId.Length ? X.Mm(d.Value) : Math.Round(d.Value, 6);
            if (v is IntegerParameterValue i) return i.Value;
            if (v is StringParameterValue s) return s.Value;
            if (v is ElementIdParameterValue e) return X.L(e.Value);
            return null;
        }
    }
}
