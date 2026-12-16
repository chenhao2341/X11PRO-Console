using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace X11App
{
    internal sealed partial class DriverCoordinator : IDisposable
    {
        private static readonly string[] ButtonNames = { "中键", "后退侧键", "前进侧键" };
        private readonly IntPtr hostHandle;
        private readonly bool uiTest;
        private readonly Action<string, object> push;
        private readonly Action<Action> marshalToUi;
        private readonly Func<WindowStateDto> windowStateProvider;
        private readonly Func<Action<int>, Action<string>, InputEngine> createEngine;
        private readonly Func<string, DeviceCandidate, IHardwareDevice> connectDevice;
        private readonly Func<DeviceCandidate, Func<bool>, IHardwareDevice> connectForRefresh;
        private readonly Func<X11Connection[]> readInputInterfaces;
        private readonly Func<string[]> findBluetoothPaths;
        private readonly Func<string[], BluetoothReading, bool, bool, Func<bool>, Task<BluetoothReading>> readBluetooth;
        private readonly Func<IntPtr> getForegroundWindow;

        private Preferences settings;
        private Profile activeProfile;
        private Reading reading;
        private BluetoothReading bluetoothReading;
        private DeviceProbeDto deviceProbe;
        private readonly Queue<DeviceProbeDto> probeHistory = new Queue<DeviceProbeDto>();
        private MotionCapture motion, previousStroke;
        private NativeRateSampleForm nativeSampleForm;
        private IntPtr sampleDevice, previousStrokeDevice;
        private int? previousDpi, sampleDpi;
        private X11Connection sampleConnection;
        private bool measuringRate, rawReady;
        private const string RatePrompt = "连续移动鼠标可估算主机收到的移动报告频率。";
        private const string DisplacementPrompt = "对比灵敏度时，用直尺水平移动相同距离后结束。";
        private const string OnboardPrompt = "点击「检测板载按键」以核对 2.4G 固件响应。";
        private string[] onboardSlots;
        private string rateText = RatePrompt;
        private string displacementText = DisplacementPrompt;
        private readonly Stopwatch sampleWatch = new Stopwatch();
        private long lastMotionPushMs;

        private readonly Stopwatch deviceReadClock = Stopwatch.StartNew();
        private long nextDeviceReadAt = 5000, nextWakeProbeAt, settleUntil;
        private bool rawAwaitingActivity;
        private string lastConfigSource, lastConfigAt;
        private bool busy, writingHardware, connectionRefreshPending, sleeping;
        private bool disposed;
        private int connectionGeneration;
        private Task activeRefreshTask;
        private IntPtr lastRawDevice, lastX11Device, lastWindow;
        private long nextRawMotion;
        private readonly byte[] rawMouseBuffer = new byte[1024];
        private string shownInputPause, inputSource, lastReadAt = "—", lastWriteStatus = "尚未执行硬件写入", onboardStatus = OnboardPrompt;
        private string recoveryState = "None", recoveryNote = "";
        private string deviceStatusText = "等待连接", deviceInfoText = "", deviceNoteText = "连接鼠标后可读取当前 DPI 与回报率。";
        private string initialRecoveryNotice;

        private X11Connection lastX11Connection;
        private string lastX11Path;
        private string lastX11SeenAt;
        private long lastX11EvidenceQpc;
        private X11Connection[] inputInterfaces;
        private int? lastReportedBattery;
        private DateTimeOffset? lastReportedBatteryAt;
        private readonly BatteryHistory batteryHistory;
        private readonly BatteryHistory bluetoothBatteryHistory;
        private string lastRawPath;
        private readonly Stopwatch buttonCapture = new Stopwatch();
        private readonly Stopwatch targetCapture = new Stopwatch();
        private DeviceCandidate[] targetChoices = new DeviceCandidate[0];
        private DeviceCandidate targetSelection;
        private Guid? lastRawContainer;

        private InputEngine engine;
        private bool hotkeyRegistered;
        private int hotkeyError;
        private bool recording;
        private readonly HashSet<Keys> recordedDown = new HashSet<Keys>();
        private readonly Stopwatch recordClock = new Stopwatch();
        private readonly List<DiagnosticLogDto> diagnostics = new List<DiagnosticLogDto>();
        private long diagnosticSequence;
        private string uiDraftJson;

        internal bool MacroDraftDirty { get; set; }
        internal bool HotkeyRegistered { get { return hotkeyRegistered; } }
        internal string RecoveryNotice { get { return initialRecoveryNotice; } }

        internal DriverCoordinator(IntPtr hostHandle, bool uiTest, Action<string, object> push, Action<Action> marshalToUi,
            Func<WindowStateDto> windowStateProvider = null, Func<Action<int>, Action<string>, InputEngine> createEngine = null,
            Func<string, DeviceCandidate, IHardwareDevice> connectDevice = null, Func<X11Connection[]> readInputInterfaces = null,
            Func<IntPtr> getForegroundWindow = null, Func<string[]> findBluetoothPaths = null,
            Func<string[], BluetoothReading, bool, bool, Func<bool>, Task<BluetoothReading>> readBluetooth = null)
        {
            this.hostHandle = hostHandle;
            this.uiTest = uiTest;
            this.push = push;
            this.marshalToUi = marshalToUi;
            this.windowStateProvider = windowStateProvider;
            this.createEngine = createEngine ?? ((button, status) => new InputEngine(button, status));
            this.connectDevice = connectDevice ?? ((path, selected) => Device.Connect(path, selected));
            this.connectForRefresh = (selected, allowed) => connectDevice == null
                ? Device.Connect(null, selected, allowed) : connectDevice(null, selected);
            this.readInputInterfaces = readInputInterfaces ?? EnumerateInputInterfaces;
            this.findBluetoothPaths = findBluetoothPaths ?? (connectDevice == null
                ? (Func<string[]>)EnumerateBluetoothPaths : () => new string[0]);
            this.readBluetooth = readBluetooth ?? BluetoothReader.ReadAsync;
            this.getForegroundWindow = getForegroundWindow ?? InputEngine.GetForegroundWindow;
            batteryHistory = new BatteryHistory(Disk.Folder);
            bluetoothBatteryHistory = new BatteryHistory(Disk.Folder, bluetooth: true);

            string recovery;
            settings = Disk.LoadSettings(out recovery);
            activeProfile = settings.SelectedProfile;
            initialRecoveryNotice = recovery;
            AddDiagnostic(recovery != null ? "warn" : "info", "settings", recovery ?? "已从本地配置加载方案：" + settings.Selected);
            TraceMapping("settings.load recovery=" + (recovery ?? "none"));
        }

        private bool CanWrite
        {
            get
            {
                return !sleeping && !targetCapture.IsRunning && !connectionRefreshPending && labWindow == null &&
                    reading != null && reading.VerifiedReceiver &&
                    (lastX11Connection == X11Connection.Other || lastX11Connection == X11Connection.Receiver);
            }
        }

        internal void Start(bool registerHotkeySuccess, int registrationError = 0)
        {
            EnsureInputEngine();
            RegisterRaw();
            SetHotkeyRegistration(registerHotkeySuccess, registrationError);
            UpdateRuntimeStatus();
            TraceMapping("startup");
        }

        internal void SetHotkeyRegistration(bool registered, int error)
        {
            hotkeyRegistered = registered;
            hotkeyError = registered ? 0 : error;
            InputTrace.Write("hotkey.register ready=" + hotkeyRegistered + " error=" + hotkeyError);
            AddDiagnostic(registered ? "info" : "warn", "hotkey", registered
                ? "已注册全局紧急停止快捷键 Ctrl + Shift + F12。"
                : (error == 1409 ? "全局紧急停止快捷键已被占用。" : "全局紧急停止快捷键注册失败。") +
                    " 可用界面或托盘的紧急停止按钮。Windows 错误 " + error);
            Push("engine/state", BuildEngineDto());
        }

        internal void OnTimerTick(bool windowVisible)
        {
            UpdateForeground();
            CheckButtonCapture();
            MonitorConnection(windowVisible);
            if (engine != null) engine.RecoverReleasedInput();
            if (motion != null && windowVisible && sampleWatch.ElapsedMilliseconds - lastMotionPushMs >= 160)
            {
                lastMotionPushMs = sampleWatch.ElapsedMilliseconds;
                Push("motion/sample", BuildMotionDto());
            }
        }

        internal void OnHideToTray()
        {
            CancelCapture(false);
            StopRecording();
            CancelMotionSample();
            StopChoosingTarget("识别已取消。");
            if (engine != null) engine.Stop("window-hide");
        }

        internal bool CanExitCleanly(out string reason)
        {
            if (writingHardware)
            {
                reason = "正在验证鼠标硬件写入。请等待回读结束后再退出。";
                return false;
            }
            if (engine != null)
            {
                engine.Stop("exit");
                if (engine.ReleasePending)
                {
                    reason = "Windows 暂未允许释放宏输入。切回普通桌面后会自动重试，再退出软件。";
                    AddDiagnostic("warn", "exit", reason);
                    return false;
                }
            }
            if (writingHardware)
            {
                reason = "正在确认硬件写入或恢复，请等待读回后退出。";
                return false;
            }
            reason = null;
            return true;
        }

        internal bool PauseInputOnError(Exception error)
        {
            if (engine == null) return false;
            try
            {
                engine.EmergencyCleanup(error);
                AddDiagnostic("error", "engine", "发生未处理界面异常，已触发安全暂停：" + error.Message);
                return true;
            }
            catch (Exception cleanup)
            {
                InputTrace.Write("thread.exception source=emergency-cleanup type=" + cleanup.GetType().FullName);
                engine.FatalCleanup();
                return false;
            }
        }

        internal void ReleaseInputOnFatalError()
        {
            if (engine != null) engine.FatalCleanup();
        }

        internal void HandleWebViewCrashed(string detail)
        {
            AbortHardwareLab("前端已关闭，采样已取消。");
            InputTrace.Write("webview.process-failed " + detail);
            if (engine != null)
            {
                try { engine.EmergencyCleanup(new InvalidOperationException("WebView2 process failed: " + detail)); }
                catch { engine.FatalCleanup(); }
            }
            CancelCapture(false);
            StopRecording();
            AddDiagnostic("error", "webview", "前端渲染异常，已安全暂停输入引擎：" + detail);
        }

        internal void MarkSystemBeep()
        {
            if (InputTrace.Enabled)
            {
                uint pid;
                GetWindowThreadProcessId(InputEngine.GetForegroundWindow(), out pid);
                string foreground = "unknown";
                if (pid != 0)
                {
                    try { using (var process = Process.GetProcessById((int)pid)) foreground = process.ProcessName; }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
                InputTrace.Write("user.system-beep foreground=" + foreground + " profile=" + activeProfile.Name +
                    " connection=" + lastX11Connection + " hook_ready=" + (engine != null && engine.Ready) +
                    " paused=" + EnginePaused + " running=" + (engine != null && engine.RunningName != null) +
                    " release_pending=" + (engine != null && engine.ReleasePending));
            }
            AddDiagnostic("info", "system", "已标记刚听到系统提示音。");
        }

        internal void AddDiagnostic(string level, string category, string message)
        {
            if (String.IsNullOrEmpty(message)) return;
            var now = DateTimeOffset.Now;
            var entry = new DiagnosticLogDto
            {
                time = now.ToString("HH:mm:ss"),
                timestamp = now.ToString("o"),
                level = level,
                category = category,
                message = message
            };
            lock (diagnostics)
            {
                entry.id = ++diagnosticSequence;
                diagnostics.Add(entry);
                if (diagnostics.Count > 150) diagnostics.RemoveAt(0);
            }
            Push("diagnostics/log", entry);
        }

        private void Push(string type, object payload)
        {
            if (push != null) push(type, payload);
        }

        private void TraceMapping(string reason)
        {
            if (!InputTrace.Enabled) return;
            InputTrace.Write(reason + " auto=" + settings.MatchApp + " hookReady=" + (engine != null && engine.Ready) +
                " paused=" + (engine == null || engine.Paused));
        }

        private bool EnsureInputEngine()
        {
            if (engine != null) return true;
            try
            {
                engine = createEngine(TestButtonCaptured, SetStatusFromEngine);
                UpdateInputBindings();
                engine.StateChanged += delegate
                {
                    marshalToUi(UpdateRuntimeStatus);
                };
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                InputTrace.Write("hook.install failed error=" + ex.NativeErrorCode);
                AddDiagnostic("error", "hook", "Windows 输入钩子未启动 · 错误 " + ex.NativeErrorCode);
                UpdateRuntimeStatus();
                return false;
            }
        }

        private void SetStatusFromEngine(string text)
        {
            if (String.IsNullOrEmpty(text)) return;
            AddDiagnostic("info", "engine", text);
            Push("engine/toast", new { message = text });
        }

        internal void TogglePause()
        {
            if (labWindow != null) return;
            if (!EnsureInputEngine()) return;
            try
            {
                engine.SetPaused(!engine.Paused);
                TraceIncident(engine.Paused ? "手动暂停映射" : "手动启用映射");
                AddDiagnostic("info", "engine", engine.Paused ? "用户切换为：映射已暂停" : "用户切换为：映射已启用");
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                InputTrace.Write("hook.install failed error=" + ex.NativeErrorCode);
                AddDiagnostic("error", "hook", "无法启用映射 · Windows 错误 " + ex.NativeErrorCode);
            }
            UpdateRuntimeStatus();
            TraceMapping("mapping.toggle");
        }

        internal void EmergencyStop()
        {
            if (engine != null) engine.Suspend("emergency-command", "已紧急停止 · 映射已暂停，请确认后重新启用");
            AbortHardwareLab("已紧急停止，采样已取消。");
            CancelCapture(false);
            StopRecording();
            UpdateRuntimeStatus();
        }

        internal bool EnginePaused { get { return engine == null || engine.Paused; } }

        private void UpdateRuntimeStatus()
        {
            string reason = engine == null ? null : engine.PauseReason;
            if (reason != null) CancelCapture(false);
            if (reason != null && reason != shownInputPause)
                AddDiagnostic("warn", "pause", reason);
            if (reason != shownInputPause) TraceIncident(EnginePaused ? SafePause(reason) : "映射启用");
            shownInputPause = reason;
            Push("engine/state", BuildEngineDto());
        }

        private Macro MacroFor(int button)
        {
            int slot = button - 3;
            string shortcut = activeProfile.Shortcuts[slot];
            string name = activeProfile.Bindings[slot];
            return !String.IsNullOrEmpty(shortcut) ? new Macro { Name = shortcut, Lines = new[] { "按键 " + shortcut } } :
                String.IsNullOrEmpty(name) ? null : settings.Macros.FirstOrDefault(m => m.Name == name);
        }

        private void UpdateInputBindings()
        {
            if (engine != null) engine.UpdateBindings(MacroFor, settings.MatchApp, lastWindow);
        }

        // ---- Session Snapshot & DTO Builders ----

        internal SessionSnapshotDto BuildSnapshot()
        {
            List<DiagnosticLogDto> copyLogs;
            lock (diagnostics) copyLogs = diagnostics.ToList();
            return new SessionSnapshotDto
            {
                appVersion = Program.AppVersionLabel,
                buildChannel = IsDiagnosticsBuild() ? "Diagnostics Console" : "Desktop Console",
                recoveryNotice = initialRecoveryNotice,
                window = windowStateProvider == null ? new WindowStateDto { maximized = false, width = 1380, height = 860, dpiScale = 1.0 } : windowStateProvider(),
                engine = BuildEngineDto(),
                device = BuildDeviceDto(),
                motion = BuildMotionDto(),
                macros = settings.Macros.Select(ToMacroDto).ToList(),
                macroFolders = settings.LibraryFolders().Select(f => (object)new { name = f.Name, pinned = f.Pinned,
                    location = SourceLocation(f) }).ToArray(),
                importHistory = settings.ImportHistory,
                libraryRevision = libraryRevision,
                profiles = settings.Profiles.Select(ToProfileDto).ToList(),
                diagnostics = copyLogs,
                uiDraftJson = uiDraftJson
            };
        }

        private static bool IsDiagnosticsBuild()
        {
#if SIDE_BUTTON_DIAGNOSTICS
            return true;
#else
            return false;
#endif
        }

        internal EngineStateDto BuildEngineDto()
        {
            return new EngineStateDto
            {
                ready = engine != null && engine.Ready,
                paused = engine == null || engine.Paused,
                pauseReason = engine == null ? null : engine.PauseReason,
                capturing = engine != null && engine.Capturing,
                recording = recording,
                runningName = engine == null ? null : engine.RunningName,
                releasePending = engine != null && engine.ReleasePending,
                rawReady = rawReady,
                hotkeyText = hotkeyRegistered ? "Ctrl + Shift + F12" :
                    hotkeyError == 1409 ? "热键已占用" : "热键未注册",
                hotkeyRegistered = hotkeyRegistered,
                hotkeyError = hotkeyError,
                activeProfileName = activeProfile.Name,
                selectedProfileName = settings.Selected,
                matchApp = settings.MatchApp,
                traceEnabled = InputTrace.Enabled,
                diskFolder = Disk.Folder,
                macroPackFolder = Disk.MacroPacks
            };
        }

        internal DeviceReadingDto BuildDeviceDto()
        {
            var bluetooth = bluetoothReading;
            int count = reading == null ? 0 : reading.Config.Count;
            var dpis = new int[count];
            for (int i = 0; i < count; i++) dpis[i] = reading.Config.Dpi(i);
            return new DeviceReadingDto
            {
                busy = busy,
                connected = reading != null || (bluetooth != null && bluetooth.Connected),
                statusText = deviceStatusText,
                infoText = deviceInfoText,
                noteText = deviceNoteText,
                connectionKind = reading != null ? reading.Connection.ToString() :
                    bluetooth != null || bluetoothEndpoint != null || lastX11Connection == X11Connection.Bluetooth ? "Bluetooth" :
                    targetChoices.Length > 1 ? "MultiCandidate" :
                    !connectionRefreshPending && deviceProbe != null && deviceProbe.result == "ReceiverOffline" ? "ReceiverOffline" : "None",
                firmware = bluetooth != null ? bluetooth.Details.firmware : reading == null ? null : reading.Firmware,
                battery = bluetooth != null ? bluetooth.Battery : reading == null ? null : reading.Battery,
                batteryStatus = bluetooth != null ? bluetooth.BatteryStatus :
                    (reading == null ? BatteryReadStatus.NotRead : reading.BatteryStatus).ToString(),
                batteryReadAt = FormatReadAt(bluetooth != null ? bluetooth.BatteryReadAt : reading == null ? null : reading.BatteryReadAt),
                previousBattery = bluetooth != null && bluetooth.Connected && !bluetooth.Battery.HasValue ? bluetooth.PreviousBattery :
                    reading != null && !reading.Battery.HasValue ? lastReportedBattery : null,
                previousBatteryAt = FormatReadAt(bluetooth != null && bluetooth.Connected && !bluetooth.Battery.HasValue
                    ? bluetooth.PreviousBatteryAt : reading != null && !reading.Battery.HasValue ? lastReportedBatteryAt : null),
                batteryReplyLength = reading == null ? null : reading.BatteryReplyLength,
                batteryRawByte8 = reading == null ? null : reading.BatteryRawByte8,
                batteryRawByte9 = reading == null ? null : reading.BatteryRawByte9,
                input = new DeviceInputDto
                {
                    interfaces = inputInterfaces == null ? null : inputInterfaces.Select(kind => kind.ToString()).ToArray(),
                    recentKind = lastX11SeenAt == null ? null : lastX11Connection.ToString(),
                    recentAt = lastX11SeenAt
                },
                probe = deviceProbe,
                bluetooth = bluetooth == null ? null : BluetoothDetails(bluetooth),
                activeStage = reading == null ? -1 : reading.Config.Active,
                stageCount = count,
                hertz = reading == null ? 0 : reading.Config.Hertz,
                dpis = dpis,
                canWrite = CanWrite,
                canCheckOnboard = CanWrite,
                sensorFields = reading == null ? null : reading.Config.ReportedFields(),
                hasPendingSnapshot = File.Exists(Disk.PendingSnapshot),
                hasRestoreSnapshot = File.Exists(Disk.Snapshot) || File.Exists(Disk.PendingSnapshot),
                recoveryState = recoveryState,
                recoveryNote = recoveryNote,
                lastWriteStatus = lastWriteStatus,
                lastReadAt = lastReadAt, lastConfigSource = lastConfigSource, lastConfigAt = lastConfigAt,
                candidateCount = targetChoices.Length,
                targetCaptureRunning = targetCapture.IsRunning,
                candidateDescriptions = targetChoices.Select(c => (c.Connection == X11Connection.Wired ? "有线接口" : "2.4G 接收器") + " · " + c.Path).ToArray(),
                onboardStatus = onboardStatus,
                onboardSlots = onboardSlots
            };
        }

        private static string FormatReadAt(DateTimeOffset? time)
        {
            return time.HasValue ? time.Value.ToString("o") : null;
        }

        internal MotionStateDto BuildMotionDto()
        {
            return new MotionStateDto
            {
                active = motion != null,
                measuringRate = measuringRate,
                rateText = rateText,
                displacementText = displacementText,
                estimatedHz = motion == null ? (double?)null : motion.HostRate,
                reports = motion == null ? 0 : motion.Reports,
                x = motion == null ? 0 : motion.X,
                y = motion == null ? 0 : motion.Y,
                elapsedMs = motion == null ? 0 : motion.ActiveMilliseconds
            };
        }

        private static MacroDto ToMacroDto(Macro m)
        {
            return new MacroDto
            {
                name = m.Name,
                category = m.Category ?? "",
                pack = m.Pack ?? "",
                note = m.Note,
                favorite = m.Favorite,
                batch = m.Origin == null ? null : m.Origin.Batch,
                source = m.Origin == null ? null : m.Origin.File,
                sourceSlot = m.Origin == null ? -1 : m.Origin.Slot,
                edited = MacroLibrary.Changed(m),
                mode = m.Mode,
                repeat = m.Repeat,
                sideSwitchTakeover = m.SideSwitchTakeover,
                switchDelayMs = m.SwitchDelayMs,
                lines = m.Lines ?? new string[0]
            };
        }

        private static ProfileDto ToProfileDto(Profile p)
        {
            return new ProfileDto
            {
                name = p.Name,
                application = p.Application ?? "",
                bindings = (string[])p.Bindings.Clone(),
                shortcuts = (string[])p.Shortcuts.Clone()
            };
        }

        internal void SaveUiDraft(string json)
        {
            uiDraftJson = json;
        }

        // ---- Macro Operations ----

        internal MacroDto SaveMacro(MacroDto dto, string previousName)
        {
            if (dto == null) throw new ArgumentException("缺少宏数据。");
            StopRecording();
            string name = (dto.name ?? "").Trim();
            if (!Preferences.GoodName(name)) throw new ArgumentException("请输入 1–40 个字符的宏名称。");
            string category = (dto.category ?? "").Trim();
            if (category.Length > 0 && !Preferences.GoodName(category)) throw new ArgumentException("分类名称长度为 1–40 个字符。");
            if (dto.lines == null || dto.lines.Length == 0) throw new ArgumentException("请至少添加一个宏动作。");

            var previous = String.IsNullOrEmpty(previousName) ? null :
                settings.Macros.FirstOrDefault(m => String.Equals(m.Name, previousName, StringComparison.OrdinalIgnoreCase));

            if (settings.Macros.Any(m => m != previous && String.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("这个宏名称已经存在。");

            string mode = dto.mode ?? "单次";
            // RC4 Safety Rule: temporary left-button takeover is disabled and MUST NEVER be enabled from UI.
            // Preserve existing legacy flag read-only ONLY if the macro already had it in Hold mode and caller did not clear it.
            bool keepLegacyTakeover = previous != null && previous.SideSwitchTakeover && mode == "按住执行" && dto.sideSwitchTakeover;
            int switchDelay = keepLegacyTakeover ? Math.Max(0, Math.Min(Macro.MaxSwitchDelayMs, previous.SwitchDelayMs)) : Macro.DefaultSwitchDelayMs;

            var draft = new Macro
            {
                Name = name,
                Category = category.Length == 0 ? null : category,
                Pack = previous == null ? null : previous.Pack,
                Origin = previous == null || previous.Origin == null ? null : previous.Origin.Copy(),
                Favorite = previous != null && previous.Favorite,
                Note = previous == null ? null : previous.Note,
                Mode = mode,
                Repeat = Math.Max(1, Math.Min(65535, dto.repeat)),
                SideSwitchTakeover = keepLegacyTakeover,
                SwitchDelayMs = switchDelay,
                Lines = MacroStep.ParseAll(dto.lines).Select(step => step.ToString()).ToArray()
            };

            ChangeSettingsOrThrow(p =>
            {
                if (MacroLibrary.Changed(draft)) draft.Origin.Edited = true;
                int idx = previous == null ? -1 : p.Macros.FindIndex(m => m.Name == previous.Name);
                if (idx < 0) p.Macros.Add(draft);
                else
                {
                    p.Macros[idx] = draft;
                    foreach (var profile in p.Profiles)
                        for (int i = 0; i < profile.Bindings.Length; i++)
                            if (profile.Bindings[i] == previous.Name) profile.Bindings[i] = draft.Name;
                }
            });
            AddDiagnostic("info", "macro", "已保存宏「" + draft.Name + "」（" + draft.Lines.Length + " 步）");
            PushFullSync();
            return ToMacroDto(draft);
        }

        internal void DeleteMacro(string name)
        {
            if (String.IsNullOrEmpty(name)) throw new ArgumentException("请先选择要删除的宏。");
            if (!settings.Macros.Any(m => m.Name == name)) throw new ArgumentException("找不到指定宏：" + name);
            StopRecording(false);
            ChangeSettingsOrThrow(p =>
            {
                p.Macros.RemoveAll(m => m.Name == name);
                foreach (var profile in p.Profiles)
                    for (int slot = 0; slot < profile.Bindings.Length; slot++)
                        if (profile.Bindings[slot] == name) profile.Bindings[slot] = null;
            });
            AddDiagnostic("info", "macro", "已删除宏「" + name + "」");
            PushFullSync();
        }

        internal string ValidateStepLine(string line)
        {
            if (String.IsNullOrWhiteSpace(line)) throw new ArgumentException("步骤内容不能为空。");
            return MacroStep.Parse(line).ToString();
        }

        internal string ResolveVirtualKeyName(int vk)
        {
            var key = (Keys)vk;
            if (!Enum.IsDefined(typeof(Keys), key) || vk < 8 || vk > 254)
                throw new ArgumentException("无法识别按键代码 " + vk);
            return MacroStep.KeyName(key);
        }

        internal void TestRunMacro(MacroDto dto)
        {
            if (!EnsureInputEngine() || !engine.Ready || engine.ReleasePending && engine.RunningName == null)
                throw new InvalidOperationException("输入引擎未就绪，或仍有待释放的宏输入。");
            StopRecording();
            var draft = new Macro
            {
                Name = Preferences.GoodName((dto.name ?? "").Trim()) ? dto.name.Trim() : "临时试运行",
                Mode = dto.mode ?? "单次",
                Repeat = Math.Max(1, Math.Min(65535, dto.repeat)),
                Lines = MacroStep.ParseAll(dto.lines ?? new string[0]).Select(s => s.ToString()).ToArray()
            };
            if (InputEngine.GetForegroundWindow() != hostHandle)
                throw new InvalidOperationException("请先将 X11PRO 窗口保持在前台，再点试运行。");
            engine.Run(draft, 0, hostHandle);
        }

        internal void StopMacroRun()
        {
            if (engine != null) engine.Stop("ui-stop");
        }

        internal string[] SetRecording(bool active)
        {
            if (active && labWindow != null) throw new InvalidOperationException("请先结束硬件检测。");
            if (active == recording) return new string[0];
            if (active)
            {
                CancelCapture(false);
                if (engine != null) engine.Stop("record-start");
                recordedDown.Clear();
                recordClock.Reset();
                recording = true;
                if (engine != null) engine.Recording = true;
                AddDiagnostic("info", "record", "开始宏录制（仅记录当前测试框输入）");
                Push("engine/state", BuildEngineDto());
                return new string[0];
            }
            return StopRecording(false);
        }

        private string[] StopRecording(bool pushTrailing = true)
        {
            if (!recording) return new string[0];
            var trailing = new List<string>();
            foreach (var key in recordedDown.ToArray())
            {
                AppendRecordedStep(trailing, "松开 " + MacroStep.KeyName(key));
            }
            recordedDown.Clear();
            recording = false;
            if (engine != null) engine.Recording = false;
            if (pushTrailing && trailing.Count > 0) Push("record/steps", new { lines = trailing.ToArray() });
            Push("engine/state", BuildEngineDto());
            return trailing.ToArray();
        }

        internal string[] HandleRecordEvent(string kind, int vk, int mouseButton)
        {
            if (!recording) return new string[0];
            var lines = new List<string>();
            if (kind == "keydown" || kind == "keyup")
            {
                var key = (Keys)vk;
                if (!Enum.IsDefined(typeof(Keys), key) || vk < 8 || vk > 254 || vk == 1 || vk == 2 || vk == 4 || vk == 5 || vk == 6)
                    return new string[0];
                if (kind == "keydown")
                {
                    if (recordedDown.Add(key)) AppendRecordedStep(lines, "按下 " + MacroStep.KeyName(key));
                }
                else
                {
                    if (recordedDown.Remove(key)) AppendRecordedStep(lines, "松开 " + MacroStep.KeyName(key));
                }
            }
            else if (kind == "mousedown")
            {
                string btn = mouseButton == 0 ? "左键" : mouseButton == 2 ? "右键" : mouseButton == 1 ? "中键" : null;
                if (btn != null) AppendRecordedStep(lines, "点击 " + btn);
            }
            return lines.ToArray();
        }

        private void AppendRecordedStep(List<string> lines, string line)
        {
            if (recordClock.IsRunning && recordClock.ElapsedMilliseconds >= 30)
                lines.Add("等待 " + Math.Min(recordClock.ElapsedMilliseconds, 30000));
            lines.Add(line);
            recordClock.Restart();
        }

        // ---- Bindings & Capture ----

        internal void AssignBinding(string profileName, int slot, string macroName, string shortcut)
        {
            if (slot < 0 || slot > 2) throw new ArgumentException("无效按键槽位：" + slot);
            string targetProfile = String.IsNullOrEmpty(profileName) ? settings.Selected : profileName;
            CancelCapture(false);
            ChangeSettingsOrThrow(p =>
            {
                var profile = p.Profiles.First(x => x.Name == targetProfile);
                profile.Bindings[slot] = String.IsNullOrEmpty(macroName) ? null : macroName;
                profile.Shortcuts[slot] = String.IsNullOrEmpty(shortcut) ? null : shortcut;
            });
            TraceMapping("binding.save slot=" + slot);
            AddDiagnostic("info", "binding", targetProfile + " · " + ButtonNames[slot] + " → " + (shortcut ?? macroName ?? "原功能"));
            PushFullSync();
        }

        internal void StartButtonCapture()
        {
            if (labWindow != null) throw new InvalidOperationException("请先结束硬件检测。");
            if (!EnsureInputEngine() || !engine.Ready) throw new InvalidOperationException("输入引擎未就绪。");
            StopRecording();
            engine.Stop("capture");
            if (engine.ReleasePending) throw new InvalidOperationException("请先释放宏输入，再开始识别按键。");
            engine.Capturing = true;
            buttonCapture.Restart();
            Push("engine/state", BuildEngineDto());
        }

        internal void CancelCapture(bool notify = true)
        {
            bool was = buttonCapture.IsRunning || (engine != null && engine.Capturing);
            buttonCapture.Reset();
            if (engine != null) engine.Capturing = false;
            if (was && notify) Push("engine/state", BuildEngineDto());
        }

        private void CheckButtonCapture()
        {
            if (!buttonCapture.IsRunning || buttonCapture.ElapsedMilliseconds < 5000) return;
            CancelCapture(true);
            Push("capture/timeout", new { message = "5 秒内未收到中键或侧键事件，可以再试一次。" });
        }

        private void TestButtonCaptured(int button)
        {
            CancelCapture(false);
            int slot = button - 3;
            Push("capture/button", new { slot = slot, name = ButtonNames[slot] });
            Push("engine/state", BuildEngineDto());
        }

        // ---- Profiles & Legacy Import & XML ----

        internal void SelectProfile(string name)
        {
            if (!settings.Profiles.Any(p => p.Name == name)) throw new ArgumentException("方案不存在：" + name);
            ChangeSettingsOrThrow(p => p.Selected = name);
            PushFullSync();
        }

        internal void CopyProfile(string newName)
        {
            string name = (newName ?? "").Trim();
            if (!Preferences.GoodName(name)) throw new ArgumentException("请输入 1–40 个字符的方案名称。");
            if (settings.Profiles.Any(p => String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("该方案名称已存在。");
            var from = settings.SelectedProfile;
            ChangeSettingsOrThrow(p =>
            {
                p.Profiles.Add(new Profile
                {
                    Name = name,
                    Bindings = (string[])from.Bindings.Clone(),
                    Shortcuts = (string[])from.Shortcuts.Clone()
                });
                p.Selected = name;
            });
            AddDiagnostic("info", "profile", "已基于「" + from.Name + "」创建新方案「" + name + "」");
            PushFullSync();
        }

        internal void ResetProfile(string profileName)
        {
            string target = String.IsNullOrEmpty(profileName) ? settings.Selected : profileName;
            ChangeSettingsOrThrow(p =>
            {
                var profile = p.Profiles.First(x => x.Name == target);
                Array.Clear(profile.Bindings, 0, profile.Bindings.Length);
                Array.Clear(profile.Shortcuts, 0, profile.Shortcuts.Length);
            });
            AddDiagnostic("info", "profile", "已清空方案「" + target + "」的所有按键映射");
            PushFullSync();
        }

        internal void SetMatchApp(bool matchApp)
        {
            ChangeSettingsOrThrow(p => p.MatchApp = matchApp);
            PushFullSync();
        }

        internal string PickApplicationExe()
        {
            using (var dialog = new OpenFileDialog { Title = "选择关联的应用程序", Filter = "应用程序 (*.exe)|*.exe" })
                return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
        }

        internal void SaveProfileApp(string profileName, string exePath)
        {
            string target = String.IsNullOrEmpty(profileName) ? settings.Selected : profileName;
            string value = (exePath ?? "").Trim();
            if (value != "" && (!File.Exists(value) || !value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("请选择真实存在的 .exe 可执行文件（留空可解除关联）。");
            ChangeSettingsOrThrow(p => p.Profiles.First(x => x.Name == target).Application = value);
            AddDiagnostic("info", "profile", value == "" ? "已解除应用关联：" + target : "方案「" + target + "」已关联：" + value);
            PushFullSync();
        }

        internal string ExportConfigDialog()
        {
            using (var dialog = new SaveFileDialog { Title = "导出 X11PRO 配置与宏库", Filter = "X11PRO 配置 (*.xml)|*.xml", FileName = "X11PRO配置.xml" })
            {
                if (dialog.ShowDialog() != DialogResult.OK) return null;
                Disk.Save(dialog.FileName, settings);
                AddDiagnostic("info", "backup", "已导出配置到：" + dialog.FileName);
                return dialog.FileName;
            }
        }

        internal bool ImportConfigDialog()
        {
            using (var dialog = new OpenFileDialog { Title = "导入 X11PRO 配置与宏库", Filter = "X11PRO 配置 (*.xml)|*.xml" })
            {
                if (dialog.ShowDialog() != DialogResult.OK) return false;
                var imported = Disk.Read<Preferences>(dialog.FileName);
                imported.Validate();
                Disk.SaveSettings(imported);
                settings = imported;
                libraryRevision++;
                if (engine != null) engine.Stop("config-import");
                SelectActive();
                AddDiagnostic("info", "backup", "已从配置导入：" + dialog.FileName);
                PushFullSync();
                return true;
            }
        }

        internal void OpenMacroPackFolder()
        {
            Directory.CreateDirectory(Disk.MacroPacks);
            using (Process.Start(new ProcessStartInfo(Disk.MacroPacks) { UseShellExecute = true })) { }
        }

        internal async Task<MacroPackPreviewDto> PickMacroPackAsync(bool folder, string target = null)
        {
            Directory.CreateDirectory(Disk.MacroPacks);
            var owner = Control.FromHandle(hostHandle);
            if (folder)
            {
                string path;
                using (var picker = new FolderBrowserDialog
                {
                    Description = "选择存有 DAT 或 X11PRO XML 的宏包文件夹",
                    SelectedPath = Disk.MacroPacks,
                    ShowNewFolderButton = false
                })
                {
                    if (picker.ShowDialog(owner) != DialogResult.OK) return null;
                    path = picker.SelectedPath;
                }
                return await BeginPackScanAsync(null, path, target);
            }

            string[] files;
            using (var picker = new OpenFileDialog
            {
                Title = "选择宏包文件",
                Filter = "宏包文件 (*.dat;*.xml)|*.dat;*.xml",
                InitialDirectory = Disk.MacroPacks,
                Multiselect = true,
                CheckFileExists = true
            })
            {
                if (picker.ShowDialog(owner) != DialogResult.OK) return null;
                files = picker.FileNames;
            }
            return await BeginPackScanAsync(files, null, target);
        }

        internal static MacroPackPreviewDto PreviewMacroPack(string[] files, string folder)
        {
            if (files.Length == 0) throw new ArgumentException("未找到 DAT 或 X11PRO XML 宏文件。");
            if (files.Length > MacroPackFiles.MaxFiles) throw new ArgumentException("每次最多导入 " + MacroPackFiles.MaxFiles + " 个宏文件。");
            if (files.Sum(path => new FileInfo(path).Length) > 12L * 1024 * 1024)
                throw new ArgumentException("这批宏文件超过 12 MB，请分批导入。");
            string parent = folder == null ? null : Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string suggestedName = parent != null ? Path.GetFileName(parent.TrimEnd(Path.DirectorySeparatorChar)) :
                files.Length == 1 ? Path.GetFileNameWithoutExtension(files[0]) : "导入宏包";
            var list = new List<LegacyPreviewRowDto>();
            foreach (string path in files)
            {
                string label = parent == null ? Path.GetFileName(path) : path.Substring(parent.Length);
                try
                {
                    string exportedName;
                    var entries = MacroPackFiles.Read(path, out exportedName).ToArray();
                    if (files.Length == 1 && folder == null && Preferences.GoodName(exportedName)) suggestedName = exportedName;
                    if (entries.Length == 0) list.Add(ImportProblem(list.Count, label, "此文件没有宏。"));
                    foreach (var entry in entries)
                    {
                        list.Add(new LegacyPreviewRowDto
                        {
                            rowIndex = list.Count,
                            file = label,
                            name = entry.Name,
                            problem = entry.Problem,
                            isExtra = entry.IsExtra,
                            slot = entry.Slot,
                            macro = entry.Macro == null ? null : ToMacroDto(entry.Macro)
                        });
                    }
                }
                catch (Exception error)
                {
                    if (!(error is ArgumentException || error is IOException || error is InvalidDataException ||
                        error is InvalidOperationException || error is UnauthorizedAccessException)) throw;
                    list.Add(ImportProblem(list.Count, label, error.Message));
                }
                if (list.Count > 2048) throw new ArgumentException("这批宏文件超过 2,048 条记录，请分批导入。");
            }
            return new MacroPackPreviewDto
            {
                packName = Preferences.GoodName(suggestedName) ? suggestedName : "导入宏包",
                rows = list.ToArray()
            };
        }

        private static LegacyPreviewRowDto ImportProblem(int index, string label, string problem)
        {
            return new LegacyPreviewRowDto { rowIndex = index, file = label, name = label, problem = problem, slot = -1 };
        }

        internal object CommitLegacyImport(MacroDto[] selectedDtos, string requestedPack)
        {
            if (selectedDtos == null || selectedDtos.Length == 0) throw new ArgumentException("请先勾选要导入的宏。");
            if (selectedDtos.Length > 2048) throw new ArgumentException("宏记录过多，请分批导入。");
            string pack = (requestedPack ?? "导入宏包").Trim();
            if (!Preferences.GoodName(pack)) throw new ArgumentException("请输入 1–40 个字符的宏包名称。");
            pack = settings.Macros.Select(m => m.Pack).FirstOrDefault(name => String.Equals(name, pack, StringComparison.OrdinalIgnoreCase)) ?? pack;
            var candidates = selectedDtos.Select(d => MacroPackFiles.Prepare(new Macro
            {
                Name = d.name,
                Category = String.IsNullOrEmpty(d.category) ? "X11PRO 宏" : d.category,
                Mode = d.mode ?? "单次",
                Repeat = d.repeat,
                Lines = d.lines
            })).ToArray();

            var additions = LegacyG502.PlanImport(settings.Macros, candidates);
            if (additions.Count == 0) return new { addedCount = 0, skippedCount = candidates.Length, packName = pack };
            foreach (var m in additions) m.Pack = pack;
            ChangeSettingsOrThrow(p => p.Macros.AddRange(additions));
            AddDiagnostic("info", "macro", "导入 " + additions.Count + " 条宏到「" + pack + "」");
            PushFullSync();
            return new { addedCount = additions.Count, skippedCount = candidates.Length - additions.Count, packName = pack };
        }

        private void ChangeSettingsOrThrow(Action<Preferences> update)
        {
            var draft = new Preferences
            {
                Selected = settings.Selected,
                MatchApp = settings.MatchApp,
                Macros = settings.Macros.Select(m => m.Copy()).ToList(),
                Folders = settings.LibraryFolders(),
                ImportHistory = settings.ImportHistory.Select(b => b.Copy()).ToList(),
                Profiles = settings.Profiles.Select(p => new Profile
                {
                    Name = p.Name, Application = p.Application,
                    Bindings = (string[])p.Bindings.Clone(),
                    Shortcuts = (string[])p.Shortcuts.Clone()
                }).ToList()
            };
            update(draft);
            Disk.SaveSettings(draft);
            settings = draft;
            libraryRevision++;
            if (engine != null) engine.Stop("settings-change");
            SelectActive();
        }

        internal void PushFullSync()
        {
            Push("session/snapshot", BuildSnapshot());
        }

        // ---- HID Device & Hardware Performance ----

        internal Task RefreshDeviceAsync(bool passive = false)
        {
            if (labWindow != null)
            {
                if (passive) return Task.FromResult(false);
                throw new InvalidOperationException("请先结束硬件检测，再刷新设备。");
            }
            if (disposed || sleeping || (passive && getForegroundWindow() != hostHandle)) return Task.FromResult(false);
            if (busy)
            {
                if (passive) return Task.FromResult(false);
                if (activeRefreshTask != null && !activeRefreshTask.IsCompleted) return activeRefreshTask;
                throw new InvalidOperationException(writingHardware
                    ? "正在写入或恢复硬件配置，请等待回读完成后再刷新。"
                    : "设备通道正在忙碌，请稍后再刷新。");
            }
            Task task = ExecuteRefreshAsync(passive);
            activeRefreshTask = task;
            return task;
        }

        private async Task ExecuteRefreshAsync(bool passive)
        {
            targetCapture.Reset();
            CancelMotionSample();
            bool wasRefreshPending = connectionRefreshPending;
            settleUntil = 0;
            bool refreshInput = !passive || wasRefreshPending || deviceProbe == null;
            connectionRefreshPending = false;
            int generation = Volatile.Read(ref connectionGeneration);
            Func<bool> isCurrent = () => !Volatile.Read(ref disposed) &&
                generation == Volatile.Read(ref connectionGeneration);
            Func<bool> allowed = () => isCurrent() && (!passive || getForegroundWindow() == hostHandle);
            Func<bool> bluetoothAllowed = () => isCurrent() && getForegroundWindow() == hostHandle;
            var selected = targetSelection;
            var inputConnection = lastX11Connection;
            var inputPath = inputConnection == X11Connection.Other && bluetoothEndpoint != null
                ? bluetoothEndpoint.Path : lastX11Path;
            var previousBluetooth = bluetoothReading ?? bluetoothEndpoint;
            bool afterIdle = bluetoothAfterIdle;
            bool bluetoothGattAllowed = !passive || (inputConnection == X11Connection.Bluetooth &&
                lastX11EvidenceQpc != 0 && Stopwatch.GetTimestamp() - lastX11EvidenceQpc <= Stopwatch.Frequency * 7L &&
                deviceReadClock.ElapsedMilliseconds >= nextBluetoothGattReadAt);
            busy = true;
            if (!passive)
            {
                deviceStatusText = "正在读取设备…";
                deviceInfoText = "";
            }
            Push("device/reading", BuildDeviceDto());
            var elapsed = Stopwatch.StartNew();
            string outcome = "Interrupted";
            string transport = null;
            X11Connection[] freshInput = null;
            BluetoothReading freshBluetooth = null;
            try
            {
                var freshReading = await Task.Run(async () =>
                {
                    if (!allowed()) throw new OperationCanceledException();
                    if (refreshInput) freshInput = readInputInterfaces();
                    if (!allowed()) throw new OperationCanceledException();
                    bool bluetoothInput = inputConnection == X11Connection.Bluetooth ||
                        (inputConnection == X11Connection.Other && !String.IsNullOrEmpty(inputPath));
                    if (bluetoothInput || inputConnection == X11Connection.Other)
                    {
                        var paths = bluetoothInput ? new[] { inputPath } : findBluetoothPaths();
                        if (paths.Length > 0)
                        {
                            transport = "Bluetooth";
                            if (!bluetoothAllowed()) throw new OperationCanceledException();
                            var ble = await readBluetooth(paths, previousBluetooth, bluetoothGattAllowed, !passive || (afterIdle && bluetoothGattAllowed), bluetoothAllowed);
                            if (!bluetoothAllowed()) throw new OperationCanceledException();
                            if (bluetoothInput || ble.Connected || ble.Details.state == "Ambiguous")
                            {
                                freshBluetooth = ble;
                                return null;
                            }
                        }
                    }
                    transport = "USB";
                    using (var device = connectForRefresh(selected, allowed))
                        return device.Read(true, continueReading: allowed);
                });
                if (!allowed() || (freshBluetooth != null && !bluetoothAllowed())) throw new OperationCanceledException();
                if (connectionRefreshPending) return;
                if (freshBluetooth != null)
                    outcome = PublishBluetoothReading(freshBluetooth);
                else
                {
                    PublishDeviceReading(freshReading, passive ? "monitor" : "refresh");
                    outcome = "Success";
                }
            }
            catch (Exception ex)
            {
                if (isCurrent() && (ex is OperationCanceledException || !allowed()) && (passive || transport == "Bluetooth"))
                {
                    outcome = "Deferred";
                    if (wasRefreshPending) connectionRefreshPending = true;
                }
                else if (isCurrent() && !connectionRefreshPending)
                {
                    outcome = DiagnosticsReport.ClassifyProbeFailure(ex);
                    ClearReading(ex);
                }
            }
            finally
            {
                busy = false;
                activeRefreshTask = null;
                if (!disposed)
                {
                    var probe = new DeviceProbeDto
                    {
                        result = outcome,
                        transport = transport,
                        finishedAt = DateTimeOffset.Now.ToString("o"),
                        elapsedMs = elapsed.ElapsedMilliseconds
                    };
                    TraceIncident((transport ?? "设备") + " · " + (passive ? "自动" : "手动") + "查询 · " + outcome + " · " + probe.elapsedMs + " ms");
                    bool report = !passive || deviceProbe == null || deviceProbe.result != outcome || deviceProbe.transport != transport;
                    if (freshBluetooth == null || freshBluetooth.GattAttempted || report)
                    {
                        if (probeHistory.Count == 64) probeHistory.Dequeue();
                        probeHistory.Enqueue(probe);
                    }
                    if (outcome != "Deferred" && isCurrent())
                    {
                        if (refreshInput && !connectionRefreshPending && isCurrent()) inputInterfaces = freshInput;
                        deviceProbe = probe;
                        ScheduleNextDeviceRead();
                        if (report)
                            AddDiagnostic(outcome == "Success" || outcome == "NotDetected" || outcome == "Interrupted" ||
                                outcome.StartsWith("Bluetooth", StringComparison.Ordinal) ? "info" : "warn",
                                transport == "Bluetooth" ? "bluetooth" : "hid", DiagnosticsReport.ProbeLabel(outcome) + " · " + probe.elapsedMs + " ms");
                    }
                    else if (outcome == "Deferred") InputTrace.Write("device.read.deferred foreground=false elapsed_ms=" + probe.elapsedMs);
                    Push("device/reading", BuildDeviceDto());
                }
            }
        }

        internal DeviceProbeDto[] GetProbeHistory() { return probeHistory.ToArray(); }

        private void ScheduleNextDeviceRead()
        {
            nextDeviceReadAt = deviceReadClock.ElapsedMilliseconds + (bluetoothReading != null ? 3500 : reading == null ? 20000 : 5000);
        }

        private void PublishDeviceReading(Reading fresh, string source)
        {
            if (bluetoothReading != null)
            {
                bluetoothReading = null;
                ClearBluetoothMeasurements();
            }
            ClearBluetoothEndpoint();
            if (reading == null || !String.Equals(reading.Path, fresh.Path, StringComparison.OrdinalIgnoreCase) ||
                reading.Firmware != fresh.Firmware || reading.VersionPrefixHash != fresh.VersionPrefixHash)
            {
                onboardSlots = null;
                onboardStatus = OnboardPrompt;
            }
            if (reading != null && reading.Config.Hertz != fresh.Config.Hertz)
            {
                rateText = RatePrompt;
                Push("motion/sample", BuildMotionDto());
            }
            if (reading == null || fresh.Path != reading.Path || !fresh.Config.Matches(reading.Config) || source != "monitor")
                InputTrace.Write("device.get source=" + source + " connection=" + (fresh.Wired ? "Wired" : "Receiver") +
                    " configured_hz=" + fresh.Config.Hertz + " active_stage=" + (fresh.Config.Active + 1) +
                    " active_dpi=" + fresh.Config.Dpi(fresh.Config.Active));
            if (fresh.BatteryReadAt.HasValue && (reading == null || reading.Path != fresh.Path ||
                reading.Battery != fresh.Battery || reading.BatteryStatus != fresh.BatteryStatus))
            {
                InputTrace.Write("battery.read result=" + fresh.BatteryStatus + " percent=" + (fresh.Battery.HasValue ? fresh.Battery.ToString() : "unknown"));
                AddDiagnostic(fresh.Battery.HasValue ? "info" : "warn", "battery",
                    fresh.Battery.HasValue ? "设备报告电量 " + fresh.Battery + "%" : DiagnosticsReport.BatteryLabel(fresh.BatteryStatus.ToString()));
            }
            if (reading == null || !String.Equals(reading.Path, fresh.Path, StringComparison.OrdinalIgnoreCase))
                ClearBatteryHistory();
            if (fresh.Battery.HasValue && fresh.BatteryReadAt.HasValue)
            {
                lastReportedBattery = fresh.Battery;
                lastReportedBatteryAt = fresh.BatteryReadAt;
                batteryHistory.Record(fresh);
            }
            reading = fresh;
            var now = DateTimeOffset.Now;
            lastReadAt = now.ToString("HH:mm:ss");
            lastConfigSource = fresh.Connection.ToString();
            lastConfigAt = now.ToString("o");
            ShowReading();
            CheckPendingWrite();
        }

        internal DiagnosticsRuntimeDto BuildDiagnosticsRuntime()
        {
            return new DiagnosticsRuntimeDto
            {
                sourceRevision = DiagnosticsReport.SourceRevision,
                uptimeSeconds = Program.Uptime.ElapsedTicks / Stopwatch.Frequency
            };
        }

        internal BatteryHistoryDto GetBatteryHistory()
        {
            var now = DateTimeOffset.UtcNow;
            var usb = batteryHistory.Read(reading == null ? null : reading.Path, now);
            var bluetooth = bluetoothBatteryHistory.Read(bluetoothReading == null ? null : bluetoothReading.Path, now);
            return new BatteryHistoryDto
            {
                timelines = usb.timelines.Concat(bluetooth.timelines).OrderByDescending(timeline => timeline.current)
                    .ThenByDescending(timeline => timeline.points.Last().timestamp, StringComparer.Ordinal).ToArray(),
                notice = usb.notice ?? bluetooth.notice
            };
        }

        internal string BuildDiagnosticReport()
        {
            DiagnosticLogDto[] events;
            lock (diagnostics) events = diagnostics.ToArray();
            return DiagnosticsReport.Format(BuildDiagnosticsRuntime(), BuildDeviceDto(), BuildEngineDto(), events);
        }

        internal bool ExportDiagnosticReport()
        {
            using (var dialog = new SaveFileDialog
            {
                Title = "导出诊断报告",
                Filter = "文本文件 (*.txt)|*.txt",
                FileName = "X11PRO-诊断-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt",
                DefaultExt = "txt",
                RestoreDirectory = true
            })
            {
                if (dialog.ShowDialog(Control.FromHandle(hostHandle)) != DialogResult.OK) return false;
                File.WriteAllText(dialog.FileName, BuildDiagnosticReport(), new UTF8Encoding(true));
                return true;
            }
        }

        private void ShowReading()
        {
            deviceStatusText = reading.Wired ? "有线已连接" : "2.4G 已连接";
            deviceInfoText = "固件 " + (reading.Firmware ?? "未知") + " · " + lastReadAt + " 硬件独立读回";
            deviceNoteText = CanWrite ? "当前 2.4G 固件 2.1.7 支持参数写入，应用后两次独立读取设备设定。" :
                reading.VerifiedReceiver && (lastX11Connection == X11Connection.Bluetooth || lastX11Connection == X11Connection.Wired)
                ? "接收器已有参数回复。请用 2.4G 模式移动目标鼠标，以确认当前输入来源。" :
                "当前连接仅显示读回值。写入需要已验证的接收器版本回复和固件 2.1.7。";
            targetChoices = new DeviceCandidate[0];
        }

        private void ClearReading(Exception ex)
        {
            InputTrace.Write("device.get.failed type=" + ex.GetType().Name);
            reading = null;
            bluetoothReading = null;
            ClearBluetoothMeasurements();
            ClearBatteryHistory();
            lastReadAt = "—";
            onboardStatus = OnboardPrompt;
            onboardSlots = null;
            var choose = ex as ChooseDeviceException;
            if (choose != null)
            {
                targetSelection = null;
                targetChoices = choose.Candidates;
                deviceStatusText = "发现 " + targetChoices.Length + " 个 X11 配置接口";
                deviceInfoText = String.Join(" · ", targetChoices.GroupBy(c => c.Connection)
                    .Select(g => (g.Key == X11Connection.Wired ? "有线" : "2.4G 接收器") + " × " + g.Count()));
                deviceNoteText = "请点击「识别目标」并移动要配置的鼠标。";
                return;
            }
            if (targetSelection == null) targetChoices = new DeviceCandidate[0];
            bool bluetooth = lastX11Connection == X11Connection.Bluetooth;
            deviceStatusText = bluetooth ? "已检测到 X11 蓝牙输入" :
                ex is ReceiverOfflineException ? "接收器已连接，鼠标未响应" : "设备配置通道未就绪";
            deviceInfoText = bluetooth ? "Windows 收到过 X11PRO 蓝牙鼠标输入。" :
                String.IsNullOrEmpty(inputSource) ? "请插入 2.4G 接收器或唤醒鼠标。" : inputSource;
            deviceNoteText = bluetooth ? "如需更改鼠标硬件 DPI / 回报率，请切至 2.4G 模式。" : ex.Message;
            if (File.Exists(Disk.PendingSnapshot))
            {
                recoveryState = "Uncertain";
                recoveryNote = "存在未核实的硬件改动记录。请连接原接收器后点击刷新。";
                deviceNoteText = recoveryNote;
            }
            else
            {
                recoveryState = "None";
                recoveryNote = "";
            }
        }

        private void CheckPendingWrite()
        {
            try
            {
                var result = DeviceRecovery.Reconcile(reading);
                recoveryState = result.ToString();
                switch (result)
                {
                    case PendingWrite.Original:
                        recoveryNote = "已复查：设备维持写入前参数。";
                        deviceNoteText = recoveryNote;
                        break;
                    case PendingWrite.Confirmed:
                        recoveryNote = "已复查：设备已确认采用新参数（保留快照可恢复）。";
                        deviceNoteText = recoveryNote;
                        break;
                    case PendingWrite.Uncertain:
                        recoveryNote = "硬件实测值已更新，最近改动待核实（请确认连接的是原鼠标）。";
                        deviceNoteText = recoveryNote;
                        break;
                    default:
                        recoveryNote = File.Exists(Disk.Snapshot) ? "存在可恢复的硬件快照。" : "";
                        break;
                }
            }
            catch (Exception ex)
            {
                recoveryState = "Uncertain";
                recoveryNote = "已读取设备，但恢复记录处理失败：" + ex.Message;
                AddDiagnostic("warn", "recovery", recoveryNote);
            }
        }

        internal async Task ApplyHardwareEditsAsync(int[] stageDpis, int? hertz, int? activeStage = null)
        {
            if (busy || !CanWrite) throw new InvalidOperationException("当前设备未处于可写状态（需 2.4G 固件 2.1.7）。");
            var baseline = reading;
            if (stageDpis != null && stageDpis.Length != baseline.Config.Count)
                throw new ArgumentException("DPI 档位数量与当前设备不一致，请刷新后重试。");
            await PerformWriteAsync(delegate(IHardwareDevice device, Reading now)
            {
                if (!baseline.Config.Matches(now.Config))
                    throw new IOException("鼠标硬件配置已发生变化，请先刷新确认再写入。");
                var target = now.Config;
                if (stageDpis != null)
                {
                    for (int i = 0; i < stageDpis.Length; i++)
                    {
                        if (stageDpis[i] != now.Config.Dpi(i))
                            target = target.WithDpi(i, stageDpis[i]);
                    }
                }
                if (hertz.HasValue && hertz.Value != now.Config.Hertz)
                    target = target.WithRate(hertz.Value);
                if (activeStage.HasValue)
                    target = target.WithActiveStage(activeStage.Value);
                if (target.Matches(now.Config)) return now;
                InputTrace.Write("device.set operation=apply from_hz=" + now.Config.Hertz + " target_hz=" + target.Hertz +
                    " from_stage=" + (now.Config.Active + 1) + " target_stage=" + (target.Active + 1));
                now.Config = DeviceRecovery.Apply(now, target, device.WriteAndVerify);
                return now;
            }, "写入完成，设备独立回读与请求一致。");
        }

        internal async Task RestoreDeviceAsync()
        {
            if (busy || !CanWrite) throw new InvalidOperationException("当前无法恢复硬件快照（需 2.4G 可写通道）。");
            await PerformWriteAsync(delegate(IHardwareDevice device, Reading now)
            {
                InputTrace.Write("device.set operation=restore from_hz=" + now.Config.Hertz + " from_stage=" + (now.Config.Active + 1));
                now.Config = DeviceRecovery.Restore(now, device.WriteAndVerify);
                return now;
            }, "已从硬件恢复快照，并经回读确认一致。");
        }

        private async Task PerformWriteAsync(Func<IHardwareDevice, Reading, Reading> action, string successText)
        {
            CancelMotionSample();
            busy = writingHardware = true;
            string expected = reading.Path;
            string expectedVersion = reading.VersionPrefixHash;
            int generation = Volatile.Read(ref connectionGeneration);
            Func<bool> isCurrent = () => !Volatile.Read(ref disposed) && generation == Volatile.Read(ref connectionGeneration);
            var selected = targetSelection;
            lastWriteStatus = "正在核对设备基线并写入硬件…";
            Push("device/reading", BuildDeviceDto());
            bool changed = false;
            try
            {
                Exception failure;
                try
                {
                    var fresh = await Task.Run(() =>
                    {
                        using (var device = connectDevice(expected, selected))
                        {
                            var now = device.Read(true, continueReading: isCurrent);
                            if (!isCurrent() || !now.VerifiedReceiver || now.VersionPrefixHash != expectedVersion ||
                                !String.Equals(expected, now.Path, StringComparison.OrdinalIgnoreCase))
                                throw new IOException("当前连接通道未通过固件写入校验。");
                            var before = now.Config;
                            var result = action(device, now);
                            changed = !before.Matches(result.Config);
                            return result;
                        }
                    });
                    if (connectionRefreshPending)
                        throw new IOException("确认期间设备状态已变化，请刷新读取当前硬件参数。");
                    PublishDeviceReading(fresh, "write");
                    lastWriteStatus = changed ? successText : "无需写入，设备已采用所选参数。";
                    deviceNoteText = lastWriteStatus;
                    AddDiagnostic("info", "device", lastWriteStatus);
                    return;
                }
                catch (Exception ex) { failure = ex; }

                lastWriteStatus = "写入失败：" + failure.Message;
                InputTrace.Write("device.set.failed type=" + failure.GetType().Name);
                AddDiagnostic("error", "device", lastWriteStatus);
                if (!connectionRefreshPending)
                {
                    try
                    {
                        var fresh = await Task.Run(() => { using (var device = connectDevice(expected, selected)) return device.Read(true); });
                        if (!connectionRefreshPending) PublishDeviceReading(fresh, "write-recheck");
                    }
                    catch (Exception readError) { if (!connectionRefreshPending) ClearReading(readError); }
                }
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
            finally
            {
                ScheduleNextDeviceRead();
                busy = writingHardware = false;
                Push("device/reading", BuildDeviceDto());
            }
        }

        internal async Task CheckOnboardAsync()
        {
            if (busy) return;
            if (!CanWrite) throw new InvalidOperationException("请先刷新已验证的 2.4G 固件 2.1.7，再检测板载按键。");
            var baseline = reading;
            int generation = Volatile.Read(ref connectionGeneration);
            Func<bool> allowed = () => !Volatile.Read(ref disposed) && generation == Volatile.Read(ref connectionGeneration);
            CancelMotionSample();
            busy = true;
            onboardSlots = null;
            onboardStatus = "正在查询设备板载按键表…";
            Push("device/reading", BuildDeviceDto());
            var selected = targetSelection;
            string result;
            string level = "info";
            try
            {
                var slots = await Task.Run(() =>
                {
                    if (!allowed()) throw new OperationCanceledException();
                    using (var device = connectDevice(baseline.Path, selected))
                    {
                        var current = device.Read(continueReading: allowed);
                        if (!current.VerifiedReceiver || !String.Equals(current.Path, baseline.Path, StringComparison.OrdinalIgnoreCase) ||
                            current.VersionPrefixHash != baseline.VersionPrefixHash)
                            throw new IOException("接收器身份已变化，请刷新后重试。");
                        var bytes = device.CheckOnboardKeys(allowed);
                        return Enumerable.Range(0, 8).Select(i => BitConverter.ToString(bytes, 4 * i, 4).Replace("-", " ")).ToArray();
                    }
                });
                if (!allowed()) throw new OperationCanceledException();
                onboardSlots = slots;
                result = "8 个板载槽位两次读回一致。下方显示设备报告的四字节原值。";
            }
            catch (Exception ex)
            {
                result = ex.Message;
                level = "warn";
            }
            finally { busy = false; }
            if (!allowed() || connectionRefreshPending)
            {
                onboardSlots = null;
                result = "查询期间连接状态变化。请刷新设备后再检测。";
                level = "warn";
            }
            onboardStatus = result;
            AddDiagnostic(level, "onboard", onboardStatus);
            Push("device/reading", BuildDeviceDto());
        }

        internal void ChooseTarget()
        {
            if (targetCapture.IsRunning) { StopChoosingTarget("识别已取消。"); return; }
            if (busy || !rawReady || targetChoices.Length < 2) return;
            CancelMotionSample();
            targetCapture.Restart();
            deviceNoteText = "请移动你要配置的那只 X11PRO 鼠标（6 秒超时）。";
            Push("device/reading", BuildDeviceDto());
        }

        private void StopChoosingTarget(string message)
        {
            if (!targetCapture.IsRunning) return;
            targetCapture.Reset();
            deviceNoteText = message;
            Push("device/reading", BuildDeviceDto());
        }

        private void MatchTargetInput(X11Connection connection, Guid container)
        {
            if (!targetCapture.IsRunning) return;
            var target = DeviceCandidate.Match(targetChoices, connection, container);
            if (target == null) return;
            targetSelection = target;
            StopChoosingTarget("已识别目标鼠标，正在读取配置…");
            QueueConnectionRefresh();
        }

        // ---- Motion Sampling (Polling Rate & Displacement) ----

        internal async Task StartRateSampleAsync()
        {
            if (!BeginMotionSample(true)) throw new InvalidOperationException("当前无法开始采样。请先移动或识别目标 X11 鼠标，并等待设备读取结束。");
            var current = motion;
            bool canceled = false;
            Form owner = !uiTest && hostHandle != IntPtr.Zero && windowStateProvider != null && Application.MessageLoop
                ? Control.FromHandle(hostHandle) as Form
                : null;

            if (owner != null && !owner.IsDisposed && owner.Visible)
                canceled = await RunNativeRateSampleAsync(owner, current);
            else
            {
                rateText = "请在界面内快速连续画圈移动鼠标 10 秒…";
                Push("motion/sample", BuildMotionDto());
                await Task.Delay(10000);
            }

            if (motion != current) return;
            EndMotionSample();
            if (canceled)
            {
                rateText = "采样已取消。";
                Push("motion/sample", BuildMotionDto());
                return;
            }
            PublishRateResult(current);
        }

        private async Task<bool> RunNativeRateSampleAsync(Form owner, MotionCapture capture)
        {
            rateText = "请在原生直采窗口内快速连续画圈移动鼠标 10 秒…";
            Push("motion/sample", BuildMotionDto());
            var done = new TaskCompletionSource<bool>();
            var form = new NativeRateSampleForm(
                (id, buttons, dx, dy, moves, qpc, fromSink) => ProcessMousePacket(id, buttons, dx, dy, moves, qpc, fromSink),
                () => capture,
                10.0);
            nativeSampleForm = form;
            form.FormClosed += delegate
            {
                if (nativeSampleForm == form) nativeSampleForm = null;
                if (!owner.IsDisposed) RegisterRaw();
                done.TrySetResult(form.UserCancelled);
            };
            try
            {
                form.Show(owner);
                form.Activate();
                return await done.Task;
            }
            finally
            {
                if (nativeSampleForm == form) nativeSampleForm = null;
                if (!owner.IsDisposed) RegisterRaw();
                if (!form.IsDisposed) form.Dispose();
            }
        }

        private void PublishRateResult(MotionCapture current)
        {
            if (current.HostRate.HasValue)
            {
                double hz = current.HostRate.Value;
                double sec = current.ActiveExactMilliseconds / 1000.0;
                string modeTag = current.RimInputReports > 0 && current.RimSinkReports == 0 ? "前景直采"
                    : current.RimInputReports == 0 && current.RimSinkReports > 0 ? "后台限流"
                    : "混合 " + current.RimInputReports + "/" + current.RimSinkReports;
                string hist = current.SummaryHistogram();
                rateText = String.Format("主机实测约 {0:F0} Hz · {1} 报 · {2:F1}s（{3}）",
                    hz, current.Reports, sec, modeTag);
                string diag = String.Format("回报率采样完成：主机实测 {0:F1} Hz · {1} 次报告 · {2:F2} 秒 · {3}（RIM_INPUT={4}, RIM_INPUTSINK={5}{6}）",
                    hz, current.Reports, sec, modeTag, current.RimInputReports, current.RimSinkReports,
                    String.IsNullOrEmpty(hist) ? "" : ", " + hist);
                InputTrace.Write(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "motion.rate hz={0:F1} reports={1} active_ms={2:F1} rim_input={3} rim_sink={4} le1_5={5} ms2={6} ms4={7} ge6={8}",
                    hz, current.Reports, current.ActiveExactMilliseconds,
                    current.RimInputReports, current.RimSinkReports,
                    current.Le15Ms, current.Le25Ms, current.Le45Ms, current.Ge60Ms));
                AddDiagnostic("info", "motion", diag);
            }
            else
            {
                rateText = "移动报告不足。请连续较快移动鼠标后再测一次。";
            }
            Push("motion/sample", BuildMotionDto());
        }

        internal void ToggleDisplacementSample()
        {
            if (motion == null)
            {
                if (!BeginMotionSample(false)) throw new InvalidOperationException("当前无法开始位移测量。");
                displacementText = "请用直尺水平移动 5 cm，完成后再次点击「结束位移」。";
                Push("motion/sample", BuildMotionDto());
                return;
            }
            if (measuringRate) return;
            var stroke = motion;
            EndMotionSample();
            if (stroke.Reports == 0)
            {
                displacementText = "未采到位移，请再试一次。";
                Push("motion/sample", BuildMotionDto());
                return;
            }
            string dpiLabel = sampleDpi.HasValue ? sampleDpi.Value + " DPI · " : "";
            string previous = "";
            if (previousStroke != null && previousStrokeDevice == sampleDevice && previousStroke.X != 0 &&
                previousDpi.HasValue && sampleDpi.HasValue)
            {
                previous = String.Format(" · 上次 {0} DPI / X {1} · 实测倍率 {2:F2}",
                    previousDpi.Value, previousStroke.X, Math.Abs((double)stroke.X / previousStroke.X));
            }
            displacementText = dpiLabel + "X " + stroke.X + " / Y " + stroke.Y + previous;
            previousStroke = stroke;
            previousStrokeDevice = sampleDevice;
            previousDpi = sampleDpi;
            Push("motion/sample", BuildMotionDto());
        }

        private bool BeginMotionSample(bool rate)
        {
            if (!rawReady || labWindow != null || motion != null || busy || targetCapture.IsRunning || connectionRefreshPending || targetChoices.Length > 1)
                return false;
            sampleConnection = reading == null ? lastX11Connection : reading.Wired ? X11Connection.Wired : X11Connection.Receiver;
            if (sampleConnection == X11Connection.Other) return false;
            motion = new MotionCapture();
            measuringRate = rate;
            sampleDevice = sampleConnection == X11Connection.Bluetooth ? lastX11Device : IntPtr.Zero;
            sampleDpi = reading == null ? (int?)null : reading.Config.Dpi(reading.Config.Active);
            sampleWatch.Restart();
            lastMotionPushMs = 0;
            return true;
        }

        private void EndMotionSample()
        {
            motion = null;
            measuringRate = false;
            sampleWatch.Stop();
        }

        internal void CancelMotionSample()
        {
            AbortHardwareLab("窗口或设备状态已变化，采样已取消。");
            var form = nativeSampleForm;
            if (form != null && !form.IsDisposed) form.CancelFromHost();
            if (motion == null) return;
            if (measuringRate) rateText = "采样已取消。";
            else displacementText = "位移采样已取消。";
            EndMotionSample();
            Push("motion/sample", BuildMotionDto());
        }

        // ---- Foreground, RawInput, Power & Connection Monitoring ----

        private void UpdateForeground()
        {
            var window = InputEngine.GetForegroundWindow();
            if (recording && window != hostHandle)
            {
                StopRecording();
                InputTrace.Write("record.stop reason=foreground");
            }
            if (lastWindow == window) return;
            lastWindow = window;
            if (settings.MatchApp) SelectActive();
            if (engine != null && window != hostHandle) CancelCapture(true);
        }

        private void SelectActive()
        {
            Profile next = settings.SelectedProfile;
            lastWindow = InputEngine.GetForegroundWindow();
            if (settings.MatchApp && lastWindow != IntPtr.Zero)
            {
                uint pid;
                GetWindowThreadProcessId(lastWindow, out pid);
                if (pid != GetCurrentProcessId())
                {
                    string path = QueryProcessPath(pid);
                    next = settings.ProfileForApplication(path);
                }
            }
            if (activeProfile != next && engine != null) engine.Stop("profile-switch");
            activeProfile = next;
            UpdateInputBindings();
            UpdateRuntimeStatus();
            TraceMapping("profile.active");
        }

        private void QueueConnectionRefresh(string status = "设备状态待重新确认")
        {
            Interlocked.Increment(ref connectionGeneration);
            connectionRefreshPending = true;
            // Invalidate immediately. Let a burst of arrival/removal packets settle before automatic I/O.
            settleUntil = deviceReadClock.ElapsedMilliseconds + 250;
            deviceProbe = null;
            reading = null;
            bluetoothReading = null;
            ClearBluetoothMeasurements();
            nextBluetoothGattReadAt = 0;
            inputInterfaces = null;
            ClearBatteryHistory();
            lastReadAt = "—";
            onboardStatus = OnboardPrompt;
            onboardSlots = null;
            deviceStatusText = status;
            deviceInfoText = inputSource ?? "";
            deviceNoteText = "请等待读取，或主动刷新设备。";
            CancelMotionSample();
            previousStroke = null;
            rateText = RatePrompt;
            displacementText = DisplacementPrompt;
            if (File.Exists(Disk.PendingSnapshot))
            {
                recoveryState = "Uncertain";
                recoveryNote = "存在未核实的硬件改动记录。请连接原接收器后点击刷新。";
                deviceNoteText = recoveryNote;
            }
            else
            {
                recoveryState = "None";
                recoveryNote = "";
            }
            Push("motion/sample", BuildMotionDto());
            Push("device/reading", BuildDeviceDto());
        }

        private void ClearBatteryHistory()
        {
            lastReportedBattery = null;
            lastReportedBatteryAt = null;
        }

        private async void MonitorConnection(bool windowVisible)
        {
            if (targetCapture.IsRunning)
            {
                if (targetCapture.ElapsedMilliseconds >= 6000 || InputEngine.GetForegroundWindow() != hostHandle)
                    StopChoosingTarget("未确认目标。可再次点击「识别目标」，然后移动目标鼠标。");
                else return;
            }
            if (windowVisible && !sleeping && !busy && motion == null && labWindow == null &&
                (connectionRefreshPending ? deviceReadClock.ElapsedMilliseconds >= settleUntil :
                    !uiTest && deviceReadClock.ElapsedMilliseconds >= nextDeviceReadAt))
                await RefreshDeviceAsync(true);
        }

        private void RegisterRaw()
        {
            var target = new[] { new RawTarget { Page = 1, Usage = 2, Flags = 0x2100, Target = hostHandle } };
            rawReady = RegisterRawInputDevices(target, 1, (uint)Marshal.SizeOf(typeof(RawTarget)));
            int error = rawReady ? 0 : Marshal.GetLastWin32Error();
            InputTrace.Write("raw.register ready=" + rawReady + " error=" + error);
            if (!rawReady)
            {
                rateText = displacementText = "Windows 原始输入无法注册。";
                AddDiagnostic("warn", "raw", "RegisterRawInputDevices 失败 error=" + error);
            }
        }

        internal void OnRawInput(IntPtr param, bool fromSink = false)
        {
            uint header = (uint)(8 + 2 * IntPtr.Size), size = (uint)rawMouseBuffer.Length;
            var raw = rawMouseBuffer;
            uint received = GetRawInputData(param, 0x10000003, raw, ref size, header);
            if (received == UInt32.MaxValue || received < header + 24 || BitConverter.ToUInt32(raw, 0) != 0) return;
            IntPtr id = IntPtr.Size == 8 ? new IntPtr(BitConverter.ToInt64(raw, 8)) : new IntPtr(BitConverter.ToInt32(raw, 8));
            if (id == IntPtr.Zero) return;
            int flags = BitConverter.ToUInt16(raw, (int)header + 4);
            int buttons = flags & 0x03ff;
            int x = BitConverter.ToInt32(raw, (int)header + 12), y = BitConverter.ToInt32(raw, (int)header + 16);
            bool moves = (x != 0 || y != 0) && (raw[header] & 1) == 0;
            ProcessMousePacket(id, buttons, x, y, moves, Stopwatch.GetTimestamp(), fromSink, (flags & 0x0c00) != 0);
        }

        internal static bool HasPhysicalActivity(bool moves, int buttons, bool wheel)
        {
            return moves || buttons != 0 || wheel;
        }

        private void ProcessMousePacket(IntPtr id, int buttons, int x, int y, bool moves, long qpcTimestamp, bool fromSink, bool wheel = false)
        {
            if (engine != null) engine.ObserveRawMouse(moves, buttons);

            if (id != lastRawDevice)
            {
                lastRawDevice = id;
                lastRawPath = RawName(id);
                lastRawContainer = null;
                rawAwaitingActivity = true;
            }
            // A plugged-in receiver can deliver an empty packet during a Bluetooth switch.
            // Only active packets select telemetry. The input engine still receives every packet above.
            if (HasPhysicalActivity(moves, buttons, wheel))
            {
                if (rawAwaitingActivity)
                {
                    rawAwaitingActivity = false;
                    ObserveInput(id, lastRawPath);
                }
                ObserveInputActivity(id, qpcTimestamp, moves);
            }
            if (InputTrace.VerboseEnabled && buttons != 0)
                InputTrace.Write("raw.buttons source=" + Device.InputConnection(lastRawPath) + " flags=0x" + buttons.ToString("X"));
            if (InputTrace.VerboseEnabled && moves && InputTrace.Elapsed >= nextRawMotion)
            {
                var source = Device.InputConnection(lastRawPath);
                if (source != X11Connection.Other)
                {
                    nextRawMotion = InputTrace.Elapsed + 2000;
                    InputTrace.Write("raw.motion source=" + source);
                }
            }
            if (moves && targetCapture.IsRunning && targetCapture.ElapsedMilliseconds >= 350 && InputEngine.GetForegroundWindow() == hostHandle)
            {
                var source = Device.InputConnection(lastRawPath);
                if (source == X11Connection.Receiver || source == X11Connection.Wired) MatchTargetInput(source, RawContainer());
            }
            if (motion != null && moves && (sampleDevice == id || sampleDevice == IntPtr.Zero))
            {
                if (sampleDevice == IntPtr.Zero)
                {
                    if (Device.InputConnection(lastRawPath) != sampleConnection) return;
                    if (targetSelection != null && RawContainer() != targetSelection.Container) return;
                    sampleDevice = id;
                }
                if (measuringRate)
                    motion.AddHighRes(x, y, qpcTimestamp, Stopwatch.Frequency, fromSink);
                else
                    motion.Add(x, y, sampleWatch.ElapsedMilliseconds);
            }
        }

        internal void OnRawDeviceChange(IntPtr wParam, IntPtr lParam)
        {
            if (uiTest) return;
            if (wParam.ToInt32() == 2)
            {
                if (lParam == labSeriesDevice) labSeriesDevice = IntPtr.Zero;
                bool wasX11 = lastX11Device == lParam;
                bool wasObserved = lastRawDevice == lParam || wasX11;
                InputTrace.Write("device.remove source=" + (wasX11 ? lastX11Connection.ToString() : "unknown"));
                if (wasX11) AddDiagnostic("info", "device", "Windows 报告已识别的 X11 鼠标输入接口移除。");
                if (engine != null && (wasObserved || engine.RunningName != null))
                    engine.Suspend("mouse-disconnected", "鼠标输入设备已断开 · 映射已安全暂停");
                if (lastRawDevice == lParam) lastRawDevice = IntPtr.Zero;
                if (wasX11)
                {
                    TraceIncident(lastX11Connection + " · 输入接口移除");
                    ResetActivity();
                    lastX11Device = IntPtr.Zero;
                    lastX11Connection = X11Connection.Other;
                    lastX11Path = null;
                    lastX11SeenAt = null;
                    inputSource = null;
                }
                targetSelection = null;
                targetChoices = new DeviceCandidate[0];
                StopChoosingTarget("连接设备已变化，正在刷新…");
                QueueConnectionRefresh(wasX11 ? "X11 鼠标已断开" : "设备状态待重新确认");
            }
            else
            {
                var arriving = Device.InputConnection(RawName(lParam));
                InputTrace.Write("device.arrive source=" + arriving);
                if (arriving == X11Connection.Receiver || arriving == X11Connection.Wired)
                {
                    targetSelection = null;
                    targetChoices = new DeviceCandidate[0];
                    StopChoosingTarget("连接设备已变化，正在刷新…");
                }
                if (arriving != X11Connection.Other)
                {
                    TraceIncident(arriving + " · 输入接口接入");
                    AddDiagnostic("info", "device", "Windows 报告已识别的 X11 鼠标输入接口接入。");
                    QueueConnectionRefresh();
                }
            }
        }

        internal void OnPowerBroadcast(int powerEvent)
        {
            if (powerEvent != 4 && powerEvent != 18) return;
            bool resumed = powerEvent == 18;
            labSeriesDevice = IntPtr.Zero;
            sleeping = !resumed;
            ResetActivity();
            TraceIncident(resumed ? "Windows 恢复" : "Windows 挂起");
            lastX11Device = lastRawDevice = IntPtr.Zero;
            lastX11Connection = X11Connection.Other;
            lastX11Path = null;
            lastX11SeenAt = null;
            inputSource = null;
            nextWakeProbeAt = 0;
            lastX11EvidenceQpc = 0;
            bluetoothConnectedSince = null;
            nextBluetoothGattReadAt = 0;
            InputTrace.Write(resumed ? "power.resume" : "power.suspend");
            AddDiagnostic("info", "power", resumed ? "Windows 已从睡眠唤醒。" : "Windows 正在挂起。");
            CancelCapture(false);
            StopRecording();
            if (engine != null)
            {
                if (resumed) engine.Suspend("resume", "Windows 已从睡眠唤醒 · 映射已暂停，请确认后启用");
                else engine.Suspend();
            }
            UpdateRuntimeStatus();
            QueueConnectionRefresh(resumed ? "唤醒后正在重新确认设备" : "Windows 正在挂起");
        }

        private Guid RawContainer()
        {
            if (!lastRawContainer.HasValue) lastRawContainer = Device.ContainerOf(lastRawPath);
            return lastRawContainer.Value;
        }

        internal void ObserveInput(IntPtr id, string path)
        {
            if (sleeping) return;
            var connection = Device.InputConnection(path);
            if (connection == X11Connection.Other) return;
            inputSource = connection == X11Connection.Receiver ? "最近输入 · 2.4G 接收器" :
                connection == X11Connection.Wired ? "最近输入 · 有线" : "最近输入 · X11 蓝牙";
            if (lastX11Device == id && lastX11Connection == connection &&
                String.Equals(lastX11Path, path, StringComparison.OrdinalIgnoreCase)) return;
            ResetActivity();
            TraceIncident("输入来源 · " + connection);
            InputTrace.Write("device.input source=" + connection);
            lastX11Device = id;
            lastX11Connection = connection;
            lastX11Path = path;
            lastX11SeenAt = DateTimeOffset.Now.ToString("o");
            lastX11EvidenceQpc = Stopwatch.GetTimestamp();
            if (connection == X11Connection.Bluetooth)
            {
                targetSelection = null;
                targetChoices = new DeviceCandidate[0];
                if (bluetoothReading != null && bluetoothReading.Connected &&
                    String.Equals(bluetoothReading.Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    Push("device/reading", BuildDeviceDto());
                    return;
                }
                QueueConnectionRefresh("正在确认 X11 蓝牙连接");
            }
            else if (reading == null || reading.Wired != (connection == X11Connection.Wired))
            {
                ClearBluetoothEndpoint();
                QueueConnectionRefresh();
            }
            else
                Push("device/reading", BuildDeviceDto());
        }

        internal void ObserveInputActivity(IntPtr id, long qpcTimestamp, bool moved)
        {
            if (sleeping || id == IntPtr.Zero || id != lastX11Device) return;
            TrackInputActivity(qpcTimestamp);
            if (qpcTimestamp - lastX11EvidenceQpc >= Stopwatch.Frequency * 5L)
            {
                lastX11EvidenceQpc = qpcTimestamp;
                lastX11SeenAt = DateTimeOffset.Now.ToString("o");
            }
            if (lastX11Connection == X11Connection.Bluetooth)
            {
                if (bluetoothReading == null || !bluetoothReading.Connected ||
                    (bluetoothReading.Details.gattStatus != "Success" && deviceReadClock.ElapsedMilliseconds >= nextBluetoothGattReadAt))
                    QueueWakeProbe();
                return;
            }
            if (moved && reading == null && (bluetoothReading == null || !bluetoothReading.Connected)) QueueWakeProbe();
        }

        private void QueueWakeProbe()
        {
            if (busy || connectionRefreshPending || targetCapture.IsRunning ||
                lastX11Connection == X11Connection.Other)
                return;
            long elapsed = deviceReadClock.ElapsedMilliseconds;
            if (elapsed < nextWakeProbeAt) return;

            nextWakeProbeAt = elapsed + 5000;
            connectionRefreshPending = true;
        }

        private static X11Connection[] EnumerateInputInterfaces()
        {
            var paths = EnumerateMouseInputPaths();
            return paths == null ? null : paths.Select(Device.InputConnection)
                .Where(kind => kind != X11Connection.Other).Distinct().OrderBy(kind => kind).ToArray();
        }

        private static string[] EnumerateBluetoothPaths()
        {
            return (EnumerateMouseInputPaths() ?? new string[0])
                .Where(path => Device.InputConnection(path) == X11Connection.Bluetooth).ToArray();
        }

        private static string[] EnumerateMouseInputPaths()
        {
            uint entrySize = (uint)Marshal.SizeOf(typeof(RawDeviceEntry));
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint count = 0;
                if (GetRawInputDeviceList(null, ref count, entrySize) == UInt32.MaxValue || count > 4096) return null;
                if (count == 0) return new string[0];

                var devices = new RawDeviceEntry[count];
                uint returned = GetRawInputDeviceList(devices, ref count, entrySize);
                if (returned == UInt32.MaxValue)
                {
                    if (Marshal.GetLastWin32Error() == 122) continue; // Device count changed between calls.
                    return null;
                }
                return devices.Take((int)returned).Where(device => device.Type == 0)
                    .Select(device => RawName(device.Handle)).ToArray();
            }
            return null;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawDeviceEntry { public IntPtr Handle; public uint Type; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputDeviceList([Out] RawDeviceEntry[] devices, ref uint count, uint size);

        private static string RawName(IntPtr id)
        {
            uint length = 0;
            GetRawInputDeviceInfo(id, 0x20000007, null, ref length);
            if (length < 1 || length > 1024) return "";
            var text = new StringBuilder((int)length);
            return GetRawInputDeviceInfo(id, 0x20000007, text, ref length) == UInt32.MaxValue ? "" : text.ToString().ToLowerInvariant();
        }

        public void Dispose()
        {
            Volatile.Write(ref disposed, true);
            AbortHardwareLab("宿主退出，采样已取消。");
            var form = nativeSampleForm;
            if (form != null && !form.IsDisposed) form.CancelFromHost();
            nativeSampleForm = null;
            if (engine != null)
            {
                engine.Dispose();
                engine = null;
            }
        }

        private static string QueryProcessPath(uint pid)
        {
            IntPtr handle = OpenProcess(0x1000u, false, pid);
            if (handle == IntPtr.Zero) return null;
            try
            {
                int capacity = 1024;
                var buffer = new StringBuilder(capacity);
                return QueryFullProcessImageName(handle, 0u, buffer, ref capacity) ? buffer.ToString() : null;
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawTarget { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterRawInputDevices(RawTarget[] targets, uint count, uint size);
        [DllImport("user32.dll")] private static extern uint GetRawInputData(IntPtr input, uint command, [Out] byte[] data, ref uint size, uint header);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder data, ref uint size);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder exeName, ref int size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
    }
}
