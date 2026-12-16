using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace X11App
{
    internal interface IWindowController
    {
        WindowStateDto GetWindowState();
        void StartDrag();
        void Minimize();
        WindowStateDto ToggleMaximize();
        void CloseWindow();
        void ShowSystemMenu(int? screenX, int? screenY);
        void SetTrayAppearance(string appearance);
        void RetryEmergencyHotkey();
    }

    internal sealed class BridgeRouter
    {
        private readonly DriverCoordinator coordinator;
        private readonly IWindowController window;
        private readonly ManualUpdateService updates = new ManualUpdateService(Program.ReleaseVersion);
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };

        internal BridgeRouter(DriverCoordinator coordinator, IWindowController window = null)
        {
            this.coordinator = coordinator;
            this.window = window;
        }

        internal string SerializeMessage(string type, object payload)
        {
            return json.Serialize(new HostPushMessage { type = type, payload = payload });
        }

        internal async Task<string> HandleRawAsync(string rawJson)
        {
            RpcRequest req = null;
            try
            {
                req = json.Deserialize<RpcRequest>(rawJson);
                if (req == null || String.IsNullOrEmpty(req.action))
                    return SerializeError(req == null ? "" : req.id, "无效的通信请求。");

                object result = await DispatchAsync(req.action, req.payload);
                return json.Serialize(new RpcResponse { id = req.id, ok = true, data = result });
            }
            catch (Exception ex)
            {
                return SerializeError(req == null ? "" : req.id, ex.Message);
            }
        }

        private string SerializeError(string id, string error)
        {
            return json.Serialize(new RpcResponse { id = id ?? "", ok = false, error = error ?? "未知错误" });
        }

        private async Task<object> DispatchAsync(string action, Dictionary<string, object> p)
        {
            switch (action)
            {
                case "session/getSnapshot":
                    return coordinator.BuildSnapshot();

                case "updates/check":
                    return await updates.CheckAsync();

                case "updates/openReleasePage":
                    await Task.Run(() => ManualUpdateService.OpenReleasePage(Str(p, "source")));
                    return true;

                case "window/getState":
                    return window == null
                        ? new WindowStateDto { maximized = false, width = 1380, height = 860, dpiScale = 1.0 }
                        : window.GetWindowState();

                case "window/startDrag":
                    if (window != null) window.StartDrag();
                    return true;

                case "window/minimize":
                    if (window != null) window.Minimize();
                    return true;

                case "window/toggleMaximize":
                    return window == null
                        ? new WindowStateDto { maximized = false, width = 1380, height = 860, dpiScale = 1.0 }
                        : window.ToggleMaximize();

                case "window/close":
                    if (p != null && p.ContainsKey("macroDirty"))
                        coordinator.MacroDraftDirty = Bool(p, "macroDirty", false);
                    if (window != null) window.CloseWindow();
                    return true;

                case "ui/setMacroDirty":
                    coordinator.MacroDraftDirty = Bool(p, "dirty", false);
                    return true;

                case "ui/setTrayAppearance":
                    if (window != null) window.SetTrayAppearance(Str(p, "appearance"));
                    return true;

                case "window/systemMenu":
                    if (window != null) window.ShowSystemMenu(NullableInt(p, "x"), NullableInt(p, "y"));
                    return true;

                case "ui/draftSync":
                    coordinator.SaveUiDraft(Str(p, "draftJson"));
                    return true;

                case "diagnostics/markSystemBeep":
                    coordinator.MarkSystemBeep();
                    return true;

                case "diagnostics/getRuntime":
                    return coordinator.BuildDiagnosticsRuntime();

                case "diagnostics/incident":
                    return coordinator.GetIncident(Bool(p, "mark", false));
                case "diagnostics/exportIncident":
                    return coordinator.ExportIncident();
                case "diagnostics/getProbeHistory":
                    return coordinator.GetProbeHistory();

                case "device/getBatteryHistory":
                    return coordinator.GetBatteryHistory();

                case "diagnostics/copyReport":
                    System.Windows.Forms.Clipboard.SetDataObject(coordinator.BuildDiagnosticReport(), true, 5, 40);
                    return true;

                case "diagnostics/copyLog":
                {
                    int id = Int(p, "id", -1);
                    var entry = coordinator.BuildSnapshot().diagnostics.FirstOrDefault(log => log.id == id);
                    if (entry == null) throw new InvalidOperationException("该事件已离开会话日志保留范围。");
                    string detail = String.Format("{0}  [{1}/{2}]  {3}", entry.timestamp, entry.level, entry.category, entry.message);
                    System.Windows.Forms.Clipboard.SetDataObject(detail, true, 5, 40);
                    return true;
                }

                case "diagnostics/exportReport":
                    // Show the native modal after WebView2 releases the message callback.
                    await Task.Yield();
                    return coordinator.ExportDiagnosticReport();

                case "diagnostics/retryHotkey":
                    if (window != null) window.RetryEmergencyHotkey();
                    return coordinator.BuildEngineDto();

                case "engine/togglePause":
                    coordinator.TogglePause();
                    return coordinator.BuildEngineDto();

                case "engine/emergencyStop":
                    coordinator.EmergencyStop();
                    return coordinator.BuildEngineDto();

                case "macro/save":
                    return coordinator.SaveMacro(ParseMacro(Map(p, "macro")), Str(p, "previousName"));

                case "macro/delete":
                    coordinator.DeleteMacro(Str(p, "name"));
                    return true;

                case "macro/validateStep":
                    return new { normalized = coordinator.ValidateStepLine(Str(p, "line")) };

                case "macro/resolveKey":
                    return new { keyName = coordinator.ResolveVirtualKeyName(Int(p, "vk", 0)) };

                case "macro/testRun":
                    coordinator.TestRunMacro(ParseMacro(Map(p, "macro")));
                    return true;

                case "macro/stopRun":
                    coordinator.StopMacroRun();
                    return true;

                case "macro/setRecording":
                    return new { trailingLines = coordinator.SetRecording(Bool(p, "recording", false)) };

                case "macro/recordEvent":
                    return new
                    {
                        lines = coordinator.HandleRecordEvent(
                            Str(p, "kind"),
                            Int(p, "vk", 0),
                            Int(p, "mouseButton", -1))
                    };

                case "binding/assign":
                    coordinator.AssignBinding(
                        Str(p, "profileName"),
                        Int(p, "slot", -1),
                        Str(p, "macroName"),
                        Str(p, "shortcut"));
                    return true;

                case "binding/startCapture":
                    coordinator.StartButtonCapture();
                    return true;

                case "binding/cancelCapture":
                    coordinator.CancelCapture();
                    return true;

                case "profile/select":
                    coordinator.SelectProfile(Str(p, "name"));
                    return true;

                case "profile/copy":
                    coordinator.CopyProfile(Str(p, "name"));
                    return true;

                case "profile/reset":
                    coordinator.ResetProfile(Str(p, "name"));
                    return true;

                case "profile/setMatchApp":
                    coordinator.SetMatchApp(Bool(p, "matchApp", false));
                    return true;

                case "profile/pickAppExe":
                    return new { path = coordinator.PickApplicationExe() };

                case "profile/saveAppExe":
                    coordinator.SaveProfileApp(Str(p, "profileName"), Str(p, "exePath"));
                    return true;

                case "config/exportXml":
                    return new { path = coordinator.ExportConfigDialog() };

                case "config/importXml":
                    return new { imported = coordinator.ImportConfigDialog() };

                case "legacy/pickAndParseG502":
                    return await coordinator.PickMacroPackAsync(Bool(p, "folder", false), Str(p, "target"));

                case "packs/check":
                    return await coordinator.CheckPackAsync(Str(p, "name"));
                case "packs/origins":
                    return await coordinator.FindPackOriginsAsync(Str(p, "name"));
                case "packs/plan":
                    return coordinator.PlanPack(Str(p, "token"), StrArray(p, "indices").Select(x => Int32.Parse(x)).ToArray());
                case "packs/commit":
                    return await coordinator.CommitPackAsync(Str(p, "token"), StrArray(p, "indices").Select(x => Int32.Parse(x)).ToArray(),
                        Str(p, "packName"), Int(p, "revision", -1), Bool(p, "linkOnly", false));
                case "packs/export":
                    return coordinator.ExportPackDialog(Str(p, "name"));
                case "packs/undo":
                    return coordinator.UndoPack(Str(p, "id"), Int(p, "revision", -1), Bool(p, "confirm", false));
                case "packs/organize":
                    coordinator.OrganizePack(Str(p, "action"), Str(p, "name"), Str(p, "value"), StrArray(p, "names"), Int(p, "revision", -1));
                    return true;

                case "legacy/commitImport":
                    return coordinator.CommitLegacyImport(ParseMacroArray(p, "macros"), Str(p, "packName"));

                case "macro/openPackFolder":
                    coordinator.OpenMacroPackFolder();
                    return true;

                case "device/refresh":
                    await coordinator.RefreshDeviceAsync(false);
                    return coordinator.BuildDeviceDto();

                case "device/applyHardware":
                    int? activeStage = HardwareInteger(p, "activeStage", "生效 DPI 档位必须是整数。");
                    int? hertz = HardwareInteger(p, "hertz", "请选择有效的回报率档位。");
                    if (hertz.HasValue && !MouseConfig.SupportsRate(hertz.Value))
                        throw new ArgumentException("请选择有效的回报率档位。");
                    int[] dpis = HardwareDpis(p);
                    if (!activeStage.HasValue && !hertz.HasValue && dpis == null)
                        throw new ArgumentException("没有可应用的硬件参数改动。");
                    await coordinator.ApplyHardwareEditsAsync(dpis, hertz, activeStage);
                    return coordinator.BuildDeviceDto();

                case "device/restoreBackup":
                    await coordinator.RestoreDeviceAsync();
                    return coordinator.BuildDeviceDto();

                case "device/checkOnboard":
                    await coordinator.CheckOnboardAsync();
                    return coordinator.BuildDeviceDto();

                case "device/startTargetPick":
                    coordinator.ChooseTarget();
                    return coordinator.BuildDeviceDto();

                case "motion/startRateSample":
                    await coordinator.StartRateSampleAsync();
                    return coordinator.BuildMotionDto();

                case "lab/run":
                    return await coordinator.RunHardwareLabAsync(Str(p, "mode"), Str(p, "axis"),
                        HardwareInteger(p, "distanceMm", "请输入整数毫米数。") ?? 50);

                case "lab/history":
                    return HardwareLabReports.Read();

                case "lab/export":
                    return coordinator.ExportHardwareLab(Str(p, "id"));

                case "lab/cancel":
                    coordinator.AbortHardwareLab("已离开硬件实验室，采样已取消。");
                    return true;

                case "motion/toggleDisplacement":
                    coordinator.ToggleDisplacementSample();
                    return coordinator.BuildMotionDto();

                case "motion/cancel":
                    coordinator.CancelMotionSample();
                    return coordinator.BuildMotionDto();

                default:
                    throw new ArgumentException("不支持的操作类型：" + action);
            }
        }

        private static string Str(Dictionary<string, object> p, string key)
        {
            if (p == null || !p.ContainsKey(key) || p[key] == null) return null;
            return Convert.ToString(p[key]);
        }

        private static int Int(Dictionary<string, object> p, string key, int fallback)
        {
            if (p == null || !p.ContainsKey(key) || p[key] == null) return fallback;
            return Convert.ToInt32(p[key]);
        }

        private static int? NullableInt(Dictionary<string, object> p, string key)
        {
            if (p == null || !p.ContainsKey(key) || p[key] == null) return null;
            return Convert.ToInt32(p[key]);
        }

        private static bool Bool(Dictionary<string, object> p, string key, bool fallback)
        {
            if (p == null || !p.ContainsKey(key) || p[key] == null) return fallback;
            return Convert.ToBoolean(p[key]);
        }

        private static Dictionary<string, object> Map(Dictionary<string, object> p, string key)
        {
            if (p == null || !p.ContainsKey(key) || p[key] == null) return null;
            return p[key] as Dictionary<string, object>;
        }

        private static int? HardwareInteger(Dictionary<string, object> p, string key, string error)
        {
            object value;
            if (p == null || !p.TryGetValue(key, out value)) return null;
            if (!(value is int)) throw new ArgumentException(error);
            return (int)value;
        }

        private static int[] HardwareDpis(Dictionary<string, object> p)
        {
            object value;
            if (p == null || !p.TryGetValue("dpis", out value)) return null;
            var list = value as IList;
            if (list == null || list.Count < 1 || list.Count > 6 || list.Cast<object>().Any(item => !(item is int)))
                throw new ArgumentException("DPI 档位必须是由整数构成的档位表。");
            return list.Cast<int>().ToArray();
        }

        private static string[] StrArray(Dictionary<string, object> p, string key)
        {
            if (p == null || !p.ContainsKey(key) || p[key] == null) return new string[0];
            var list = p[key] as IEnumerable;
            if (list == null) return new string[0];
            return list.Cast<object>().Select(x => x == null ? "" : Convert.ToString(x)).ToArray();
        }

        private static MacroDto ParseMacro(Dictionary<string, object> m)
        {
            if (m == null) return null;
            return new MacroDto
            {
                name = Str(m, "name"),
                category = Str(m, "category"),
                mode = Str(m, "mode"),
                repeat = Int(m, "repeat", 1),
                sideSwitchTakeover = Bool(m, "sideSwitchTakeover", false),
                switchDelayMs = Int(m, "switchDelayMs", Macro.DefaultSwitchDelayMs),
                lines = StrArray(m, "lines")
            };
        }

        private static MacroDto[] ParseMacroArray(Dictionary<string, object> p, string key)
        {
            if (p == null || !p.ContainsKey(key) || p[key] == null) return new MacroDto[0];
            var list = p[key] as IEnumerable;
            if (list == null) return new MacroDto[0];
            return list.Cast<object>()
                .Select(item => ParseMacro(item as Dictionary<string, object>))
                .Where(m => m != null)
                .ToArray();
        }
    }
}
