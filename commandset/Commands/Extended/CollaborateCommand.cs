using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// collaborate: worksharing operations. status, sync, reload_latest, relinquish, ownership, checkout.
    /// </summary>
    public class CollaborateCommand : ExtendedCommandBase
    {
        public override string CommandName => "collaborate";
        public CollaborateCommand(UIApplication uiApp) : base(uiApp, "Collaborate") { }

        protected override int TimeoutMs => 600000; // syncing big models takes a while

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "status").ToLowerInvariant();

            if (action == "status")
            {
                string central = null;
                if (doc.IsWorkshared)
                {
                    var mp = doc.GetWorksharingCentralModelPath();
                    central = mp == null ? null : ModelPathUtils.ConvertModelPathToUserVisiblePath(mp);
                }
                return X.Ok(doc.IsWorkshared ? "Model is workshared." : "Model is not workshared.", new
                {
                    title = doc.Title,
                    path = doc.PathName,
                    isWorkshared = doc.IsWorkshared,
                    centralPath = central,
                    isModified = doc.IsModified,
                    user = app.Application.Username
                });
            }

            if (!doc.IsWorkshared) return X.Fail("This model is not workshared.");

            switch (action)
            {
                case "sync":
                {
                    var twc = new TransactWithCentralOptions();
                    var swc = new SynchronizeWithCentralOptions
                    {
                        Comment = X.Str(p, "comment", "Synced via Claude MCP"),
                        Compact = X.Bool(p, "compact", false),
                        SaveLocalBefore = true,
                        SaveLocalAfter = true
                    };
                    swc.SetRelinquishOptions(new RelinquishOptions(X.Bool(p, "relinquish", true)));
                    doc.SynchronizeWithCentral(twc, swc);
                    return X.Ok("Synchronized with central.");
                }
                case "reload_latest":
                    doc.ReloadLatest(new ReloadLatestOptions());
                    return X.Ok("Reloaded latest changes from central.");
                case "relinquish":
                    WorksharingUtils.RelinquishOwnership(doc, new RelinquishOptions(true), new TransactWithCentralOptions());
                    return X.Ok("Relinquished all borrowed elements and worksets.");
                case "ownership":
                {
                    var ids = X.Longs(p["elementIds"]);
                    if (ids.Count == 0) throw new ArgumentException("elementIds required");
                    var res = ids.Select(i =>
                    {
                        var id = X.Id(i);
                        var status = WorksharingUtils.GetCheckoutStatus(doc, id, out string owner);
                        var info = WorksharingUtils.GetWorksharingTooltipInfo(doc, id);
                        return new { id = i, status = status.ToString(), owner, creator = info.Creator, lastChangedBy = info.LastChangedBy, upToDate = WorksharingUtils.GetModelUpdatesStatus(doc, id).ToString() };
                    }).ToList();
                    return X.Ok("Ownership info", res);
                }
                case "checkout":
                {
                    var ids = X.Longs(p["elementIds"]).Select(X.Id).ToList();
                    if (ids.Count == 0) throw new ArgumentException("elementIds required");
                    var got = WorksharingUtils.CheckoutElements(doc, ids);
                    return X.Ok($"Borrowed {got.Count} of {ids.Count} element(s).", new { borrowed = got.Select(X.L) });
                }
                default:
                    return X.Fail("action must be status, sync, reload_latest, relinquish, ownership or checkout.");
            }
        }
    }
}
