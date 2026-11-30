using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using RevitMCPCommandSet.Models.Common;
using RevitMCPCommandSet.Utils;
using RevitMCPSDK.API.Base;
using RevitMCPSDK.API.Interfaces;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// Generic external-event handler: runs a delegate on Revit's API thread and stores the result.
    /// Shared by all "Extended" commands so each command only has to describe its own work.
    /// </summary>
    public class FuncEventHandler : IExternalEventHandler, IWaitableExternalEventHandler
    {
        private readonly ManualResetEvent _resetEvent = new ManualResetEvent(false);
        private readonly string _name;

        public FuncEventHandler(string name) { _name = name; }

        public Func<UIApplication, object> Work { get; set; }
        public object Result { get; private set; }
        public Exception Error { get; private set; }

        /// <summary>Called by the command before raising the event, so a previous result can never leak.</summary>
        public void Prepare()
        {
            Result = null;
            Error = null;
            _resetEvent.Reset();
        }

        public bool WaitForCompletion(int timeoutMilliseconds = 10000)
        {
            return _resetEvent.WaitOne(timeoutMilliseconds);
        }

        public void Execute(UIApplication app)
        {
            try
            {
                Result = Work?.Invoke(app);
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                Result = new AIResult<object> { Success = false, Message = "Cancelled by the user (Esc pressed)." };
            }
            catch (Exception ex)
            {
                Error = ex;
            }
            finally
            {
                _resetEvent.Set();
            }
        }

        public string GetName() => _name;
    }

    /// <summary>
    /// Base class for the Extended commands. Subclasses implement Run(); threading,
    /// timeouts and error wrapping are handled here.
    /// </summary>
    public abstract class ExtendedCommandBase : ExternalEventCommandBase
    {
        private readonly object _executionLock = new object();
        private FuncEventHandler Fh => (FuncEventHandler)Handler;

        protected ExtendedCommandBase(UIApplication uiApp, string name)
            : base(new FuncEventHandler(name), uiApp)
        {
        }

        /// <summary>Milliseconds to wait for Revit. Override for interactive commands.</summary>
        protected virtual int TimeoutMs => 120000;

        /// <summary>Runs on the Revit API thread.</summary>
        protected abstract object Run(UIApplication app, JObject p);

        public override object Execute(JObject parameters, string requestId)
        {
            lock (_executionLock)
            {
                var p = parameters ?? new JObject();
                Fh.Prepare();
                Fh.Work = app => Run(app, p);

                if (!RaiseAndWaitForCompletion(TimeoutMs))
                    throw new TimeoutException($"{CommandName} timed out after {TimeoutMs / 1000}s");

                if (Fh.Error != null)
                {
                    return new AIResult<object>
                    {
                        Success = false,
                        Message = $"{CommandName} failed: {Fh.Error.Message}"
                    };
                }
                return Fh.Result;
            }
        }
    }

    /// <summary>Small helpers shared by Extended commands. All public lengths are millimetres.</summary>
    internal static class X
    {
        public const double MmPerFt = 304.8;

        public static double Ft(double mm) => mm / MmPerFt;
        public static double Mm(double ft) => Math.Round(ft * MmPerFt, 2);

        public static AIResult<object> Ok(string message, object response = null) =>
            new AIResult<object> { Success = true, Message = message, Response = response };

        public static AIResult<object> Fail(string message, object response = null) =>
            new AIResult<object> { Success = false, Message = message, Response = response };

        public static string Str(JObject p, string key, string def = null)
        {
            var t = p[key];
            if (t == null || t.Type == JTokenType.Null) return def;
            var s = t.ToString();
            return string.IsNullOrWhiteSpace(s) ? def : s;
        }

        public static double? Num(JObject p, string key)
        {
            var t = p[key];
            if (t == null || t.Type == JTokenType.Null) return null;
            return t.Value<double>();
        }

        public static bool Bool(JObject p, string key, bool def)
        {
            var t = p[key];
            if (t == null || t.Type == JTokenType.Null) return def;
            return t.Value<bool>();
        }

        public static long? LongVal(JObject p, string key)
        {
            var t = p[key];
            if (t == null || t.Type == JTokenType.Null) return null;
            return t.Value<long>();
        }

        public static List<long> Longs(JToken t)
        {
            if (t == null || t.Type != JTokenType.Array) return new List<long>();
            return t.Select(v => v.Value<long>()).ToList();
        }

        public static List<string> Strings(JToken t)
        {
            if (t == null) return new List<string>();
            if (t.Type == JTokenType.String) return new List<string> { t.ToString() };
            if (t.Type != JTokenType.Array) return new List<string>();
            return t.Select(v => v.ToString()).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        }

        public static ElementId Id(long v) => RevitMCPCommandSet.Utils.ElementIdExtensions.FromLong(v);
        public static long L(ElementId id) => id.GetValue();

        /// <summary>Point in mm: {x,y,z} or [x,y,z]. Returns feet.</summary>
        public static XYZ Pt(JToken t, double defaultZmm = 0)
        {
            if (t == null || t.Type == JTokenType.Null) return null;
            if (t.Type == JTokenType.Array)
            {
                var a = (JArray)t;
                double z = a.Count > 2 ? a[2].Value<double>() : defaultZmm;
                return new XYZ(Ft(a[0].Value<double>()), Ft(a[1].Value<double>()), Ft(z));
            }
            double xx = t["x"]?.Value<double>() ?? 0;
            double yy = t["y"]?.Value<double>() ?? 0;
            double zz = t["z"] != null && t["z"].Type != JTokenType.Null ? t["z"].Value<double>() : defaultZmm;
            return new XYZ(Ft(xx), Ft(yy), Ft(zz));
        }

        public static object P(XYZ p) => p == null ? null : new { x = Mm(p.X), y = Mm(p.Y), z = Mm(p.Z) };

        /// <summary>View from p[key] or the active view.</summary>
        public static View ViewOrActive(UIApplication app, JObject p, string key = "viewId")
        {
            var doc = app.ActiveUIDocument.Document;
            var id = LongVal(p, key);
            if (id.HasValue && id.Value > 0)
            {
                var v = doc.GetElement(Id(id.Value)) as View;
                if (v == null) throw new ArgumentException($"Element {id} is not a view.");
                return v;
            }
            return app.ActiveUIDocument.ActiveView;
        }

        /// <summary>Project a point onto the plane of a view (through its origin).</summary>
        public static XYZ ToViewPlane(View view, XYZ pt)
        {
            var n = view.ViewDirection.Normalize();
            var o = view.Origin;
            double d = (pt - o).DotProduct(n);
            return pt - n * d;
        }

        /// <summary>Plane of a view for drawing 2D content; plans use the generating level's elevation.</summary>
        public static Plane ViewPlane(View view)
        {
            if (view is ViewPlan vp && vp.GenLevel != null)
                return Plane.CreateByOriginAndBasis(new XYZ(0, 0, vp.GenLevel.Elevation), XYZ.BasisX, XYZ.BasisY);
            return Plane.CreateByOriginAndBasis(view.Origin, view.RightDirection, view.UpDirection);
        }

        public static XYZ ProjectToPlane(Plane plane, XYZ pt)
        {
            double d = (pt - plane.Origin).DotProduct(plane.Normal);
            return pt - plane.Normal * d;
        }

        /// <summary>Run work in a transaction that silently dismisses warnings (so no modal dialog blocks Revit).</summary>
        public static T Tx<T>(Document doc, string name, Func<T> work)
        {
            using (var t = new Transaction(doc, "MCP: " + name))
            {
                var opts = t.GetFailureHandlingOptions();
                opts.SetFailuresPreprocessor(new WarningSwallower());
                opts.SetClearAfterRollback(true);
                t.SetFailureHandlingOptions(opts);
                t.Start();
                try
                {
                    T result = work();
                    var status = t.Commit();
                    if (status != TransactionStatus.Committed)
                        throw new InvalidOperationException($"Revit rejected the change (transaction status: {status}).");
                    return result;
                }
                catch
                {
                    if (t.GetStatus() == TransactionStatus.Started) t.RollBack();
                    throw;
                }
            }
        }

        public static GraphicsStyle FindLineStyle(Document doc, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var lines = doc.Settings.Categories.get_Item(BuiltInCategory.OST_Lines);
            foreach (Category sub in lines.SubCategories)
            {
                if (sub.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return sub.GetGraphicsStyle(GraphicsStyleType.Projection);
            }
            throw new ArgumentException($"Line style '{name}' not found. Use manage_line_styles action 'list' to see available styles.");
        }

        public static string CatName(Element e) => e?.Category?.Name ?? "";
    }

    internal class WarningSwallower : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
        {
            foreach (var f in fa.GetFailureMessages())
            {
                if (f.GetSeverity() == FailureSeverity.Warning)
                    fa.DeleteWarning(f);
            }
            return FailureProcessingResult.Continue;
        }
    }
}
