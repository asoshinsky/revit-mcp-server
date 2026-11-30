using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// run_revit_command: start any built-in Revit command (PostableCommand) the way clicking its ribbon button would.
    /// It runs after this call returns; dialogs and picks are for the user to complete.
    /// </summary>
    public class RunRevitCommandCommand : ExtendedCommandBase
    {
        public override string CommandName => "run_revit_command";
        public RunRevitCommandCommand(UIApplication uiApp) : base(uiApp, "Run Revit Command") { }

        protected override object Run(UIApplication app, JObject p)
        {
            string action = X.Str(p, "action", "run").ToLowerInvariant();
            if (action == "list")
            {
                string search = X.Str(p, "search");
                var names = Enum.GetNames(typeof(PostableCommand))
                    .Where(n => search == null || n.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(n => n).ToList();
                return X.Ok($"{names.Count} postable commands", names.Take(400));
            }

            string cmd = X.Str(p, "command") ?? throw new ArgumentException("command required (a PostableCommand name such as 'Linework', 'ThinLines', 'AcquireCoordinates', or a command id string)");
            RevitCommandId id = null;
            if (Enum.TryParse(cmd, true, out PostableCommand pc)) id = RevitCommandId.LookupPostableCommandId(pc);
            if (id == null) id = RevitCommandId.LookupCommandId(cmd);
            if (id == null) return X.Fail($"Unknown command '{cmd}'. Use action 'list' with a search word.");
            if (!app.CanPostCommand(id)) return X.Fail($"Revit can't run '{cmd}' right now (wrong view type or another command is active).");
            app.PostCommand(id);
            return X.Ok($"'{cmd}' started in Revit. Finish it there (clicks/dialogs are for the user).");
        }
    }
}
