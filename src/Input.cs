using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace X11App
{
    internal sealed class MacroStep
    {
        private static readonly Dictionary<string, Keys> aliases = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase) {
            { "Ctrl", Keys.ControlKey }, { "Shift", Keys.ShiftKey }, { "Alt", Keys.Menu },
            { "Win", Keys.LWin }, { "Esc", Keys.Escape }, { "Enter", Keys.Return }
        };
        private static readonly string[] clicks = { "", "左键", "右键", "中键" };
        public string Kind;
        public Keys[] Chord;
        public const int Limit = 1100;
        public int Delay, Mouse, X, Y;

        public static MacroStep Parse(string line)
        {
            string[] tokens = line.Trim().Split(new[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length != 2) throw new ArgumentException("格式示例：按键 Ctrl+C、等待 200、点击 左键。");
            string value = tokens[1].Trim();
            var step = new MacroStep { Kind = tokens[0] };
            if (step.Kind == "等待")
            {
                if (!Int32.TryParse(value, out step.Delay) || step.Delay < 1 || step.Delay > 65535)
                    throw new ArgumentException("等待时间应为 1–65535 毫秒。");
            }
            else if (step.Kind == "点击" || step.Kind == "鼠标按下" || step.Kind == "鼠标松开")
            {
                step.Mouse = Array.IndexOf(clicks, value);
                if (step.Mouse < 1) throw new ArgumentException("请选择左键、右键或中键。");
            }
            else if (step.Kind == "移动")
            {
                string[] axes = value.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
                if (axes.Length != 2 || !Int32.TryParse(axes[0], out step.X) || !Int32.TryParse(axes[1], out step.Y) ||
                    step.X < -65535 || step.X > 65535 || step.Y < -65535 || step.Y > 65535)
                    throw new ArgumentException("移动格式为两个整数，例如“移动 10 -5”。");
            }
            else if (step.Kind == "按键" || step.Kind == "按下" || step.Kind == "松开")
            {
                step.Chord = value.Split('+').Select(ParseKey).ToArray();
                if (step.Chord.Length == 0 || step.Chord.Length > 5 || step.Chord.Distinct().Count() != step.Chord.Length ||
                    (step.Kind != "按键" && step.Chord.Length != 1))
                    throw new ArgumentException("按下或松开单个键。组合动作请用“按键 Ctrl+C”。");
            }
            else throw new ArgumentException("请选择按键、点击、移动或等待等有效动作。");
            return step;
        }

        private static Keys ParseKey(string value)
        {
            value = value.Trim();
            Keys key;
            if (aliases.TryGetValue(value, out key)) return key;
            if (value.Length == 1 && value[0] >= '0' && value[0] <= '9') return (Keys)(0x30 + value[0] - '0');
            if (value.Length == 0 || Char.IsDigit(value[0]) || !Enum.TryParse(value, true, out key) ||
                !Enum.IsDefined(typeof(Keys), key) || (int)key < 8 || (int)key > 254)
                throw new ArgumentException("无法识别键名 “" + value + "”。");
            return key;
        }

        public static string KeyName(Keys key)
        {
            foreach (var entry in aliases) if (entry.Value == key) return entry.Key;
            if (key >= System.Windows.Forms.Keys.D0 && key <= System.Windows.Forms.Keys.D9)
                return ((int)key - 48).ToString(CultureInfo.InvariantCulture);
            return key.ToString();
        }

        public override string ToString()
        {
            if (Kind == "等待") return Kind + " " + Delay;
            if (Mouse > 0) return Kind + " " + clicks[Mouse];
            if (Kind == "移动") return Kind + " " + X + " " + Y;
            return Kind + " " + String.Join("+", Chord.Select(KeyName));
        }

        public static MacroStep[] ParseAll(IEnumerable<string> lines)
        {
            var steps = new List<MacroStep>();
            int number = 0;
            foreach (string line in lines)
            {
                number++;
                if (String.IsNullOrWhiteSpace(line)) continue;
                try { steps.Add(Parse(line)); }
                catch (ArgumentException e) { throw new ArgumentException("第 " + number + " 行 · " + e.Message); }
                if (steps.Count > Limit) throw new ArgumentException("单个宏最多 " + Limit + " 个步骤。");
            }
            if (steps.Count == 0) throw new ArgumentException("请至少添加一个宏动作。");
            return steps.ToArray();
        }
    }

    internal sealed class InputEngine : IDisposable
    {
        internal const string TakeoverNotice = "临时左键接管已停用 · 已保存的宏按普通模式执行";
        private static readonly IntPtr MacroMouseTag = new IntPtr(0x5831314C ^ Process.GetCurrentProcess().Id);
        private readonly Action<int> testButton;
        private readonly Action<string> status;
        private readonly Func<NativeInput[], uint> sendInput;
        private readonly Func<int, short> keyState;
        private readonly Func<IntPtr> foreground;
        private readonly bool installHook;
        private readonly MouseFilter filter;
        private readonly System.Windows.Forms.Timer pump;
        private readonly object heldSync = new object();
        private readonly List<Keys> heldKeys = new List<Keys>();
        private readonly List<int> heldButtons = new List<int>();
        private bool releasing;
        private MouseHook hook;
        private RunState current, rawRelease;
        private int rawReleaseTick, rawLastTick, rawMissingSince, silentLossReinstallTick;
        private bool checkingMissing, reportedHookFailure, silentHookLost, disposed;
        private int nextRun, fatal, nextMetrics;
        private IntPtr lastReleaseWindow;
        private bool releaseRetryPending;

        private sealed class RunState
        {
            internal readonly CancellationTokenSource Cancel = new CancellationTokenSource();
            internal readonly MouseRunGate Gate;
            internal readonly Macro Macro;
            internal readonly int Id;
            internal string StopReason;
            internal int Requested, Accepted;

            internal RunState(Macro macro, MouseRunGate gate, int id) { Macro = macro; Gate = gate; Id = id; }
        }

        internal bool Paused { get { return filter.Paused; } }
        internal bool Capturing { get { return filter.Capturing; } set { filter.Capturing = value; } }
        internal bool Recording { get { return filter.Recording; } set { filter.Recording = value; } }
        internal void SetHardwareObservation(bool active)
        {
            if (active && (current != null || ReleasePending || Recording || Capturing ||
                filter.TriggerHeld(3) || filter.TriggerHeld(4) || filter.TriggerHeld(5)))
                throw new InvalidOperationException("请先松开侧键或中键，并结束宏运行或录制，再开始检测。");
            filter.ObservingHardware = active;
            // Discard mapping requests from either side of the observation boundary.
            filter.Generation++;
        }
        internal bool Ready { get { return !disposed && (!installHook || (!silentHookLost && hook != null && hook.Ready)); } }
        internal string PauseReason { get; private set; }
        internal string RunningName { get { return current == null ? null : current.Macro.Name; } }
        internal bool ReleasePending { get { lock (heldSync) return heldKeys.Count != 0 || heldButtons.Count != 0; } }
        internal static IntPtr AppMouseTag { get { return MacroMouseTag; } }
        internal event Action StateChanged;

        public InputEngine(Action<int> testButton, Action<string> status)
            : this(testButton, status, null, null, null, true) { }

        internal InputEngine(Action<int> testButton, Action<string> status,
            Func<NativeInput[], uint> sendInput, Func<int, short> keyState, Func<IntPtr> foreground, bool installHook)
        {
            this.testButton = testButton;
            this.status = status;
            this.sendInput = sendInput ?? (inputs => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(NativeInput))));
            this.keyState = keyState ?? GetAsyncKeyState;
            this.foreground = foreground ?? GetForegroundWindow;
            this.installHook = installHook;
            filter = new MouseFilter(this.foreground, MacroMouseTag);
            nextMetrics = rawLastTick = Environment.TickCount;
            silentLossReinstallTick = unchecked(rawLastTick - 15000);
            if (installHook) InstallHook();
            pump = new System.Windows.Forms.Timer { Interval = 15 };
            pump.Tick += delegate { PumpMouse(); };
            pump.Start();
        }

        private void InstallHook()
        {
            if (hook != null)
            {
                if (!hook.Stop()) throw new System.ComponentModel.Win32Exception(1460);
                if (InputTrace.Enabled) InputTrace.Write(hook.Metrics() + " phase=reinstall");
            }
            filter.ResetAfterRestart();
            hook = new MouseHook(filter);
            silentHookLost = false;
            checkingMissing = false;
            reportedHookFailure = false;
            InputTrace.Write("hook.install ok");
        }

        internal void UpdateBindings(Func<int, Macro> lookup, bool followForeground, IntPtr window)
        {
            filter.Bindings = new MouseBindings(lookup, followForeground, window);
            filter.Generation++;
        }

        internal void SetPaused(bool pause)
        {
            if (disposed || Paused == pause) return;
            if (pause)
            {
                filter.Paused = true;
                filter.Capturing = false;
                PauseReason = null;
                Stop("pause");
                return;
            }
            if (Volatile.Read(ref fatal) != 0)
            {
                status("输入线程已停止 · 请退出后重新打开软件");
                return;
            }
            if (current != null)
            {
                status("宏正在停止 · 请稍后启用映射");
                return;
            }
            if (!ReleaseOwned(null))
            {
                ShowReleaseFailure();
                return;
            }
            if (installHook) InstallHook();
            else
            {
                filter.ResetAfterRestart();
                silentHookLost = false;
                checkingMissing = false;
            }
            filter.Overflow = false;
            checkingMissing = false;
            filter.LastPhysical = Environment.TickCount;
            filter.LastPump = Environment.TickCount;
            PauseReason = null;
            filter.Paused = false;
            NotifyState();
        }

        internal void Suspend(string reason = "suspend", string message = "Windows 已挂起 · 映射已暂停")
        {
            SafePause(reason, message);
        }

        internal void EmergencyCleanup(Exception error = null)
        {
            if (error != null) InputTrace.Write("thread.exception source=ui type=" + error.GetType().FullName);
            SafePause("exception", "输入发生异常 · 映射已安全暂停");
        }

        internal void FatalCleanup()
        {
            filter.Paused = true;
            filter.Capturing = false;
            filter.Run = null;
            Interlocked.Exchange(ref fatal, 1);
            if (!Monitor.TryEnter(heldSync, 100)) return;
            try { ReleaseOwned(null); }
            finally { Monitor.Exit(heldSync); }
        }

        private void SafePause(string reason, string message)
        {
            if (disposed) return;
            filter.Paused = true;
            filter.Capturing = false;
            filter.Run = null;
            PauseReason = message;
            InputTrace.Write("input.pause reason=" + reason);
            Stop(reason);
            status(PauseReason);
        }

        private void NotifyState()
        {
            if (!disposed && StateChanged != null) StateChanged();
        }

        internal static int DecodeButton(int message, int data)
        {
            if (message == 0x207 || message == 0x208) return 3;
            if (message != 0x20b && message != 0x20c) return 0;
            uint xbutton = (uint)data >> 16;
            return xbutton == 1 ? 4 : xbutton == 2 ? 5 : 0;
        }

        internal static void ReleaseHeld<T>(List<T> held, Func<T, bool> lift)
        {
            if (held.Count == 0) return;
            var snapshot = held.ToArray();
            for (int index = snapshot.Length - 1; index >= 0; index--)
            {
                T item = snapshot[index];
                if (held.Contains(item) && lift(item)) held.Remove(item);
            }
        }

        internal void RecoverReleasedInput()
        {
            if (!releaseRetryPending || current != null || !ReleasePending || foreground() == lastReleaseWindow) return;
            releaseRetryPending = false;
            if (ReleaseOwned(null))
            {
                PauseReason = "已释放宏留下的输入 · 映射已暂停";
                status(PauseReason);
                NotifyState();
            }
            else ShowReleaseFailure(false);
        }

        private void ShowReleaseFailure(bool retryOnForegroundChange = true)
        {
            filter.Paused = true;
            filter.Capturing = false;
            releaseRetryPending = retryOnForegroundChange;
            lastReleaseWindow = foreground();
            PauseReason = retryOnForegroundChange
                ? "Windows 未接受释放 · 切回普通窗口后将自动重试一次"
                : "Windows 仍未接受释放 · 请在普通窗口按暂停热键或点紧急停止重试";
            status(PauseReason);
            NotifyState();
        }

        private bool ReleaseOwned(RunState run)
        {
            lock (heldSync)
            {
                int keys = heldKeys.Count, buttons = heldButtons.Count;
                if (keys == 0 && buttons == 0) return true;
                if (releasing) return false;
                releasing = true;
                try
                {
                    ReleaseHeld(heldKeys, key => Send(Keyboard(key, true), run, false));
                    ReleaseHeld(heldButtons, button => ReleaseMouse(button, run, false));
                    InputTrace.Write("input.release run=" + (run == null ? 0 : run.Id) + " keys=" + keys +
                        " buttons=" + buttons + " remaining_keys=" + heldKeys.Count + " remaining_buttons=" + heldButtons.Count);
                    return heldKeys.Count == 0 && heldButtons.Count == 0;
                }
                finally { releasing = false; }
            }
        }

        internal IntPtr ProcessMouseHook(int msg, int data, int flags, IntPtr extra, int time)
        {
            return filter.Process(msg, data, flags, extra, time) ? new IntPtr(1) : IntPtr.Zero;
        }

        internal void ObserveRawMouse(bool moved, int buttons)
        {
            if (disposed) return;
            var run = current;
            for (int button = 1; button <= 5; button++)
            {
                int upFlag = 1 << (2 * (button - 1) + 1);
                if ((buttons & upFlag) == 0) continue;
                int vk = button == 3 ? 4 : button >= 4 ? button + 1 : button;
                bool asyncDown = (keyState(vk) & 0x8000) != 0;
                if (button <= 3 && filter.ExternalDown(button) && filter.ClearStaleHardware(button, asyncDown))
                    InputTrace.Write("hook.raw.clear-hardware button=" + button);
                bool activeHold = run != null && run.Gate.Button == button && run.Gate.Press != 0;
                if (button >= 3 && !activeHold && filter.TriggerHeld(button) && filter.ClearStaleTrigger(button, asyncDown))
                    InputTrace.Write("hook.raw.clear-trigger button=" + button);
            }
            if (Paused && !installHook) return;
            int now = Environment.TickCount;
            if (!Paused && run != null && run.Gate.Press != 0 && (buttons & (1 << (2 * (run.Gate.Button - 1) + 1))) != 0)
            {
                rawRelease = run;
                rawReleaseTick = now;
            }
            if (!moved || unchecked(now - rawLastTick) < 75) return;
            int gap = unchecked(now - rawLastTick);
            rawLastTick = now;
            if (unchecked(now - filter.LastPhysical) < 750)
            {
                checkingMissing = false;
                if (silentHookLost)
                {
                    silentHookLost = false;
                    NotifyState();
                }
                return;
            }
            if (!checkingMissing || gap > 350)
            {
                rawMissingSince = now;
                checkingMissing = true;
                return;
            }
            if (unchecked(now - rawMissingSince) >= 1000)
            {
                checkingMissing = false;
                if (!Paused)
                {
                    silentHookLost = true;
                    SafePause("missing-hook-events", "检测到鼠标移动，但输入钩子没有响应 · 映射已暂停，可重新启用");
                }
                else if (!silentHookLost)
                {
                    silentHookLost = true;
                    InputTrace.Write("hook.silent-loss paused=true quiet_ms=" + unchecked(now - filter.LastPhysical));
                    NotifyState();
                }
            }
        }

        private void PumpMouse()
        {
            if (disposed) return;
            int now = Environment.TickCount;
            filter.LastPump = now;
            try
            {
                if (installHook && !reportedHookFailure && (hook == null || !hook.Ready))
                {
                    reportedHookFailure = true;
                    InputTrace.Write("thread.exception source=hook type=" + (hook == null || hook.Failure == null ? "stopped" : hook.Failure.GetType().FullName));
                    SafePause("hook-failed", "输入监听异常 · 映射已暂停，可重新启用");
                }
                else if (installHook && Paused && silentHookLost && unchecked(now - silentLossReinstallTick) >= 15000)
                {
                    silentLossReinstallTick = now;
                    try
                    {
                        InstallHook();
                        filter.LastPhysical = now;
                        InputTrace.Write("hook.reinstall reason=silent-loss-recovery ok=true");
                        NotifyState();
                    }
                    catch (System.ComponentModel.Win32Exception ex)
                    {
                        InputTrace.Write("hook.reinstall reason=silent-loss-recovery ok=false error=" + ex.NativeErrorCode);
                    }
                }
                if (filter.Overflow && (!Paused || Capturing || current != null))
                    SafePause("dispatch-overflow", "按键处理积压 · 映射已暂停，可重新启用");

                var run = current;
                if (run != null && !filter.StillHeld(run.Gate.Button, run.Gate.Press))
                    StopRun("trigger-release", false);
                else if (run != null && run == rawRelease && unchecked(now - rawReleaseTick) >= 100)
                    SafePause("missing-hook-release", "检测到按键释放，但输入钩子没有响应 · 映射已暂停，可重新启用");

                MouseTrigger trigger;
                for (int i = 0; i < 32 && (current == null || !current.Cancel.IsCancellationRequested) && filter.Next(out trigger); i++)
                {
                    if (filter.ObservingHardware || trigger.Generation != filter.Generation || unchecked(now - trigger.Tick) > MouseFilter.MaxDispatchAge ||
                        trigger.Target != foreground()) continue;
                    if (trigger.Capture)
                    {
                        if (Capturing) testButton(trigger.Button);
                    }
                    else if (!Paused && !Capturing && !Recording && Ready)
                        DispatchBinding(trigger.Macro, trigger.Button, trigger.Target,
                            filter.StillHeld(trigger.Button, trigger.Press), trigger.Press);
                }

                if (InputTrace.Enabled)
                {
                    if (InputTrace.VerboseEnabled) filter.TraceEvents();
                    if (hook != null && unchecked(now - nextMetrics) >= 0)
                    {
                        nextMetrics = unchecked(now + 10000);
                        InputTrace.Write(hook.Metrics());
                    }
                }
            }
            catch (Exception ex) { EmergencyCleanup(ex); }
        }

        internal void DispatchBinding(Macro macro, int button, IntPtr window, bool stillHeld, int press = 0)
        {
            if (current != null && current.Gate.Button == button && macro.Mode == "再次按下停止") Stop("toggle");
            else if (macro.Mode != "按住执行" || stillHeld)
                RunCore(macro, button, window, macro.Mode == "按住执行" ? press : 0);
        }

        public void Stop(string reason = "command") { StopRun(reason, true); }

        private void StopRun(string reason, bool invalidate)
        {
            if (invalidate) filter.Generation++;
            filter.Run = null;
            var run = current;
            if (run != null && !run.Cancel.IsCancellationRequested)
            {
                run.StopReason = reason;
                InputTrace.Write("run.stop id=" + run.Id + " reason=" + reason);
                run.Cancel.Cancel();
            }
            if (!ReleaseOwned(run)) ShowReleaseFailure();
            NotifyState();
        }

        public void Run(Macro macro, int button, IntPtr target) { RunCore(macro, button, target, 0); }

        private async void RunCore(Macro macro, int button, IntPtr target, int press)
        {
            if (!Ready || filter.ObservingHardware || filter.Overflow || Volatile.Read(ref fatal) != 0) return;
            if (current != null)
            {
                status("当前宏仍在运行 · " + RunningName);
                return;
            }
            if (!ReleaseOwned(null))
            {
                ShowReleaseFailure();
                return;
            }
            var run = new RunState(macro, new MouseRunGate(target, button, press), ++nextRun);
            var token = run.Cancel.Token;
            current = run;
            filter.Run = run.Gate;
            bool preview = button == 0;
            bool takeoverRequested = button >= 4 && macro.Mode == "按住执行" && macro.SideSwitchTakeover;
            string outcome = "complete";
            try
            {
                if (preview) run.Cancel.CancelAfter(TimeSpan.FromSeconds(15));
                else if (press != 0) run.Cancel.CancelAfter(TimeSpan.FromMinutes(1));
                NotifyState();
                InputTrace.Write("run.start id=" + run.Id + " button=" + button + " press=" + press +
                    " takeover=" + (takeoverRequested ? "disabled-for-safety" : "off"));
                var steps = MacroStep.ParseAll(macro.Lines);
                int count = macro.Mode == "定次循环" ? (preview ? Math.Min(macro.Repeat, 20) : macro.Repeat) : 1;
                bool looping = !preview && (macro.Mode == "按住执行" || macro.Mode == "再次按下停止");
                if (takeoverRequested) status(TakeoverNotice);
                else status((looping ? "宏正在循环 · " : "宏运行中 · ") + macro.Name);
                for (int cycle = 0; looping || cycle < count; cycle++)
                {
                    var watch = Stopwatch.StartNew();
                    foreach (var step in steps)
                    {
                        EnsureTarget(run, token);
                        if (step.Delay > 0) await WaitMilliseconds(step.Delay, run, token);
                        else if (step.Kind == "移动")
                            Send(new NativeInput { Data = new InputUnion { Mouse = new MouseData { X = step.X, Y = step.Y, Flags = 1u, Extra = MacroMouseTag } } }, run);
                        else if (step.Mouse > 0) await SendMouseStep(step, run, token);
                        else if (step.Kind == "按下") Press(step.Chord[0], run);
                        else if (step.Kind == "松开") Lift(step.Chord[0], run);
                        else
                        {
                            HashSet<Keys> alreadyHeld;
                            lock (heldSync) alreadyHeld = new HashSet<Keys>(heldKeys);
                            foreach (var key in step.Chord) Press(key, run);
                            foreach (var key in step.Chord.Reverse()) if (!alreadyHeld.Contains(key)) Lift(key, run);
                        }
                        await Task.Yield();
                    }
                    if (!ReleaseOwned(run)) throw new InvalidOperationException("Windows 未接受输入释放");
                    if (looping && watch.ElapsedMilliseconds < 12) await Task.Delay(12, token);
                }
                status(preview && macro.Mode == "定次循环" && macro.Repeat > count ?
                    "已完成试运行的前 " + count + " 轮 · " + macro.Name : "宏动作已发送 · " + macro.Name);
            }
            catch (OperationCanceledException)
            {
                outcome = run.StopReason ?? (token.IsCancellationRequested ? (preview ? "preview-timeout" : "hold-timeout") : "foreground");
                if (outcome == "hold-timeout")
                    SafePause(outcome, "按住执行超过 60 秒 · 映射已暂停，请松开按键后重新启用");
                else if (PauseReason == null)
                    status(outcome == "foreground" ? "前台窗口已改变 · 宏已停止" :
                        outcome == "preview-timeout" ? "达到试运行时限 · 宏已停止" : "宏已停止");
            }
            catch (Exception ex)
            {
                outcome = "exception";
                InputTrace.Write("thread.exception source=macro run=" + run.Id + " type=" + ex.GetType().FullName);
                filter.Paused = true;
                filter.Capturing = false;
                filter.Generation++;
                PauseReason = "宏异常停止 · 映射已暂停 · " + ex.Message;
                status(PauseReason);
            }
            finally
            {
                filter.Run = null;
                try { if (!ReleaseOwned(run) && !disposed) ShowReleaseFailure(); }
                finally
                {
                    InputTrace.Write("run.end id=" + run.Id + " outcome=" + outcome + " requested=" + run.Requested + " accepted=" + run.Accepted);
                    if (rawRelease == run) rawRelease = null;
                    current = null;
                    run.Cancel.Dispose();
                    NotifyState();
                }
            }
        }

        private async Task WaitMilliseconds(int delayMs, RunState run, CancellationToken token)
        {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < delayMs)
            {
                await Task.Delay(Math.Max(1, Math.Min(30, delayMs - (int)watch.ElapsedMilliseconds)), token);
                EnsureTarget(run, token);
            }
        }

        private void EnsureTarget(RunState run, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!filter.StillHeld(run.Gate.Button, run.Gate.Press))
            {
                run.StopReason = "trigger-release";
                throw new OperationCanceledException();
            }
            if (run.Gate.Target == IntPtr.Zero || foreground() != run.Gate.Target)
                throw new OperationCanceledException();
            if (!Ready || filter.Overflow || Volatile.Read(ref fatal) != 0)
            {
                run.StopReason = "hook-unavailable";
                throw new OperationCanceledException();
            }
        }

        private void Press(Keys key, RunState run)
        {
            lock (heldSync)
            {
                if (heldKeys.Contains(key) || (keyState((int)key) & 0x8000) != 0) return;
                Send(Keyboard(key, false), run);
                heldKeys.Add(key);
            }
        }

        private void Lift(Keys key, RunState run)
        {
            lock (heldSync)
            {
                if (!heldKeys.Contains(key)) return;
                Send(Keyboard(key, true), run);
                heldKeys.Remove(key);
            }
        }

        private static NativeInput Keyboard(Keys key, bool up)
        {
            uint flags = up ? 2u : 0;
            if (key == Keys.RControlKey || key == Keys.RMenu || key == Keys.Insert || key == Keys.Delete ||
                key == Keys.Home || key == Keys.End || key == Keys.Prior || key == Keys.Next ||
                key == Keys.Left || key == Keys.Up || key == Keys.Right || key == Keys.Down || key == Keys.Divide ||
                key == Keys.LWin || key == Keys.RWin) flags |= 1;
            ushort scan = (ushort)MapVirtualKey((uint)key, 0);
            return new NativeInput { Type = 1, Data = new InputUnion { Key = new KeyboardData { Key = (ushort)key, Scan = scan, Flags = flags } } };
        }

        private static NativeInput MouseButton(int button, bool up)
        {
            uint down = button == 1 ? 2u : button == 2 ? 8u : 32u;
            return new NativeInput { Data = new InputUnion { Mouse = new MouseData { Flags = up ? down * 2 : down, Extra = MacroMouseTag } } };
        }

        private bool ExternalHeld(int button)
        {
            return filter.ExternalDown(button) || (keyState(button == 3 ? 4 : button) & 0x8000) != 0;
        }

        private async Task SendMouseStep(MacroStep step, RunState run, CancellationToken token)
        {
            int button = step.Mouse;
            bool tracked;
            lock (heldSync) tracked = heldButtons.Contains(button);
            if (step.Kind != "鼠标松开" && !tracked)
            {
                bool waiting = false;
                while (ExternalHeld(button))
                {
                    if (button != 1) return;
                    if (!waiting)
                    {
                        waiting = true;
                        status("宏仍在运行 · 等待左键释放");
                        InputTrace.Write("run.left-wait id=" + run.Id);
                    }
                    await Task.Delay(15, token);
                    EnsureTarget(run, token);
                }
                if (waiting)
                {
                    status("左键已释放 · 继续执行宏");
                    InputTrace.Write("run.left-resume id=" + run.Id);
                }
                lock (heldSync)
                {
                    Send(MouseButton(button, false), run);
                    heldButtons.Add(button);
                }
            }
            if (step.Kind != "鼠标按下")
            {
                lock (heldSync)
                {
                    if (!heldButtons.Contains(button)) return;
                    ReleaseMouse(button, run, true);
                    heldButtons.Remove(button);
                }
            }
        }

        private bool ReleaseMouse(int button, RunState run, bool required)
        {
            return filter.ExternalDown(button) || Send(MouseButton(button, true), run, required);
        }

        private bool Send(NativeInput input, RunState run, bool required = true)
        {
            try
            {
                // This lock is never taken by the hook. It also serializes best-effort process-exit cleanup.
                lock (heldSync)
                {
                    if (required) EnsureTarget(run, run.Cancel.Token);
                    uint accepted = sendInput(new[] { input });
                    int error = accepted == 1 ? 0 : Marshal.GetLastWin32Error();
                    if (run != null) { run.Requested++; run.Accepted += (int)accepted; }
                    if (accepted == 1) return true;
                    InputTrace.Write("send.rejected run=" + (run == null ? 0 : run.Id) + " error=" + error + " cleanup=" + !required);
                }
            }
            catch (Exception ex)
            {
                if (required) throw;
                InputTrace.Write("send.cleanup.exception type=" + ex.GetType().FullName);
            }
            if (required) throw new InvalidOperationException("Windows 未接受宏输入");
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            filter.Paused = true;
            filter.Capturing = false;
            Stop("dispose");
            disposed = true;
            pump.Dispose();
            if (hook != null)
            {
                hook.Dispose();
                if (InputTrace.Enabled) InputTrace.Write(hook.Metrics() + " phase=shutdown");
            }
        }

        [StructLayout(LayoutKind.Sequential)] internal struct NativeInput { public uint Type; public InputUnion Data; }
        [StructLayout(LayoutKind.Explicit)] internal struct InputUnion
        {
            [FieldOffset(0)] public MouseData Mouse;
            [FieldOffset(0)] public KeyboardData Key;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct MouseData { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] internal struct KeyboardData { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; }
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint mapType);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, NativeInput[] inputs, int size);
    }
}
