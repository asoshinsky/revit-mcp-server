using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// manage_view_settings: callouts, perspective/isometric 3D cameras, scope boxes, phase & phase filter,
    /// detail level, visual style, discipline, underlay, plus listing scope boxes and phase filters.
    /// </summary>
    public class ManageViewSettingsCommand : ExtendedCommandBase
    {
        public override string CommandName => "manage_view_settings";
        public ManageViewSettingsCommand(UIApplication uiApp) : base(uiApp, "Manage View Settings") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var uidoc = app.ActiveUIDocument;
            var doc = uidoc.Document;
            string action = X.Str(p, "action") ?? throw new ArgumentException("action required");
            action = action.ToLowerInvariant();

            switch (action)
            {
                case "list_scope_boxes":
                {
                    var boxes = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_VolumeOfInterest).WhereElementIsNotElementType()
                        .Select(e => { var bb = e.get_BoundingBox(null); return new { id = X.L(e.Id), name = e.Name, min = X.P(bb?.Min), max = X.P(bb?.Max) }; }).ToList();
                    return X.Ok($"{boxes.Count} scope boxes (the API can assign them, not create or resize them)", boxes);
                }
                case "list_phase_filters":
                {
                    var f = new FilteredElementCollector(doc).OfClass(typeof(PhaseFilter)).Select(e => new { id = X.L(e.Id), name = e.Name }).ToList();
                    return X.Ok($"{f.Count} phase filters", f);
                }
                case "callout":
                {
                    var parent = X.ViewOrActive(app, p, "parentViewId");
                    var a = X.Pt(p["min"]) ?? throw new ArgumentException("min required");
                    var b = X.Pt(p["max"]) ?? throw new ArgumentException("max required");
                    string kind = X.Str(p, "calloutType", parent is ViewPlan ? "plan" : "detail").ToLowerInvariant();
                    var fam = kind == "detail" ? ViewFamily.Detail : parent.ViewType == ViewType.CeilingPlan ? ViewFamily.CeilingPlan : ViewFamily.FloorPlan;
                    var vft = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().FirstOrDefault(t => t.ViewFamily == fam)
                              ?? throw new InvalidOperationException($"No {fam} view type.");
                    string name = X.Str(p, "name");
                    var scale = X.Num(p, "scale");
                    var v = X.Tx(doc, "Callout", () =>
                    {
                        var cv = ViewSection.CreateCallout(doc, parent.Id, vft.Id, a, b);
                        if (name != null) cv.Name = name;
                        if (scale.HasValue) cv.Scale = (int)scale.Value;
                        return cv;
                    });
                    return X.Ok($"Callout '{v.Name}' created in '{parent.Name}'.", new { viewId = X.L(v.Id), name = v.Name });
                }
                case "camera":
                {
                    var eye = X.Pt(p["eye"]) ?? throw new ArgumentException("eye (mm) required");
                    var target = X.Pt(p["target"]) ?? throw new ArgumentException("target (mm) required");
                    bool perspective = X.Bool(p, "perspective", true);
                    var fwd = (target - eye).Normalize();
                    var right = fwd.CrossProduct(XYZ.BasisZ);
                    if (right.IsZeroLength()) right = XYZ.BasisX;
                    var up = right.Normalize().CrossProduct(fwd).Normalize();
                    var vft = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().First(t => t.ViewFamily == ViewFamily.ThreeDimensional);
                    string name = X.Str(p, "name");
                    var v = X.Tx(doc, "3D camera", () =>
                    {
                        var v3 = perspective ? View3D.CreatePerspective(doc, vft.Id) : View3D.CreateIsometric(doc, vft.Id);
                        v3.SetOrientation(new ViewOrientation3D(eye, up, fwd));
                        if (name != null) v3.Name = name;
                        return v3;
                    });
                    if (X.Bool(p, "open", true)) uidoc.RequestViewChange(v);
                    return X.Ok($"{(perspective ? "Perspective" : "Isometric")} view '{v.Name}' created.", new { viewId = X.L(v.Id) });
                }
                case "set":
                {
                    var views = X.Longs(p["viewIds"]).Select(i => doc.GetElement(X.Id(i)) as View).Where(v => v != null).ToList();
                    if (views.Count == 0) views.Add(X.ViewOrActive(app, p));
                    var report = new List<object>();
                    X.Tx(doc, "View settings", () =>
                    {
                        foreach (var v in views)
                        {
                            var done = new List<string>();
                            var errs = new List<string>();
                            void Try(string what, Action a) { try { a(); done.Add(what); } catch (Exception ex) { errs.Add($"{what}: {ex.Message}"); } }

                            var sb = X.LongVal(p, "scopeBoxId");
                            if (sb.HasValue) Try("scopeBox", () => v.get_Parameter(BuiltInParameter.VIEWER_VOLUME_OF_INTEREST_CROP).Set(sb.Value <= 0 ? ElementId.InvalidElementId : X.Id(sb.Value)));
                            string phase = X.Str(p, "phase");
                            if (phase != null) Try("phase", () =>
                            {
                                var ph = doc.Phases.Cast<Phase>().FirstOrDefault(x => x.Name.Equals(phase, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException($"phase '{phase}' not found");
                                v.get_Parameter(BuiltInParameter.VIEW_PHASE).Set(ph.Id);
                            });
                            string pf = X.Str(p, "phaseFilter");
                            if (pf != null) Try("phaseFilter", () =>
                            {
                                var f = new FilteredElementCollector(doc).OfClass(typeof(PhaseFilter)).FirstOrDefault(x => x.Name.Equals(pf, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException($"phase filter '{pf}' not found");
                                v.get_Parameter(BuiltInParameter.VIEW_PHASE_FILTER).Set(f.Id);
                            });
                            string dl = X.Str(p, "detailLevel");
                            if (dl != null) Try("detailLevel", () => v.DetailLevel = (ViewDetailLevel)Enum.Parse(typeof(ViewDetailLevel), dl, true));
                            string vs = X.Str(p, "visualStyle");
                            if (vs != null) Try("visualStyle", () => v.DisplayStyle = (DisplayStyle)Enum.Parse(typeof(DisplayStyle), vs, true));
                            string disc = X.Str(p, "discipline");
                            if (disc != null) Try("discipline", () =>
                            {
                                var map = new Dictionary<string, int> { ["architectural"] = 1, ["structural"] = 2, ["mechanical"] = 4, ["electrical"] = 8, ["plumbing"] = 16, ["coordination"] = 4095 };
                                v.get_Parameter(BuiltInParameter.VIEW_DISCIPLINE).Set(map[disc.ToLowerInvariant()]);
                            });
                            var sc = X.Num(p, "scale");
                            if (sc.HasValue) Try("scale", () => v.Scale = (int)sc.Value);
                            var ul = X.LongVal(p, "underlayLevelId");
                            if (ul.HasValue && v is ViewPlan vp) Try("underlay", () => vp.SetUnderlayRange(ul.Value <= 0 ? ElementId.InvalidElementId : X.Id(ul.Value), ElementId.InvalidElementId));
                            if (X.Bool(p, "removeTemplate", false)) Try("removeTemplate", () => v.ViewTemplateId = ElementId.InvalidElementId);
                            report.Add(new { view = v.Name, changed = done, errors = errs });
                        }
                        return 0;
                    });
                    return X.Ok($"Updated {views.Count} view(s).", report);
                }
                default:
                    return X.Fail("action must be callout, camera, set, list_scope_boxes or list_phase_filters.");
            }
        }
    }
}
