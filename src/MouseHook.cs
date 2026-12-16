using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace X11App
{
    internal enum MouseInputSource { Hardware, Macro, OtherInjected }

    internal sealed class MouseButtonState
    {
        private int externalBits;
        private bool macroDown;
        internal bool ExternalDown { get { return Volatile.Read(ref externalBits) != 0; } }

        internal static MouseInputSource Identify(int flags, IntPtr extra, IntPtr macroTag)
        {
            if ((flags & 1) == 0) return MouseInputSource.Hardware;
            return macroTag != IntPtr.Zero && extra == macroTag ? MouseInputSource.Macro : MouseInputSource.OtherInjected;
        }

        internal bool Observe(MouseInputSource source, bool down, bool allowMacroDown)
        {
            if (source == MouseInputSource.Macro)
            {
                if (down)
                {
                    if (!allowMacroDown || ExternalDown) return false;
                    macroDown = true;
                    return true;
                }
                bool owned = macroDown;
                macroDown = false;
                return owned;
            }

            int bit = source == MouseInputSource.Hardware ? 1 : 2;
            while (true)
            {
                int current = Volatile.Read(ref externalBits);
                int next = down ? (current | bit) : (current & ~bit);
                if (Interlocked.CompareExchange(ref externalBits, next, current) == current) break;
            }
            // An outside edge takes precedence over an earlier synthetic press.
            macroDown = false;
            return true;
        }

        internal bool ClearStaleHardware(bool asyncDown)
        {
            if (asyncDown) return false;
            while (true)
            {
                int current = Volatile.Read(ref externalBits);
                if ((current & 1) == 0) return false;
                if (Interlocked.CompareExchange(ref externalBits, current & ~1, current) == current) return true;
            }
        }
    }

    internal sealed class MouseBindings
    {
        private readonly Macro[] macros;
        private readonly bool followForeground;
        private readonly IntPtr window;

        internal MouseBindings(Func<int, Macro> lookup, bool followForeground, IntPtr window)
        {
            this.followForeground = followForeground;
            this.window = window;
            macros = new[] { lookup(3), lookup(4), lookup(5) };
        }

        internal Macro For(int button, IntPtr target)
        {
            return !followForeground || target == window ? macros[button - 3] : null;
        }
    }

    internal struct MouseTrigger
    {
        internal int Button, Press, Generation, Tick;
        internal bool Capture;
        internal IntPtr Target;
        internal Macro Macro;
    }

    internal sealed class MouseRunGate
    {
        internal readonly IntPtr Target;
        internal readonly int Button, Press;

        internal MouseRunGate(IntPtr target, int button, int press)
        {
            Target = target;
            Button = button;
            Press = press;
        }
    }

    // Both queues have one producer (the hook) and one consumer (the window thread).
    internal sealed class HookQueue<T> where T : struct
    {
        private readonly T[] items;
        private int read, write;

        internal HookQueue(int size) { items = new T[size + 1]; }

        internal bool TryWrite(T item)
        {
            int next = (write + 1) % items.Length;
            if (next == Volatile.Read(ref read)) return false;
            items[write] = item;
            Volatile.Write(ref write, next);
            return true;
        }

        internal bool TryRead(out T item)
        {
            if (read == Volatile.Read(ref write)) { item = default(T); return false; }
            item = items[read];
            items[read] = default(T);
            Volatile.Write(ref read, (read + 1) % items.Length);
            return true;
        }
    }

    internal sealed class MouseFilter
    {
        internal const int MaxDispatchAge = 300;
        private readonly Func<IntPtr> foreground;
        private readonly IntPtr appTag;
        private readonly int[] pressed = new int[3];
        private readonly MouseButtonState[] buttons = { new MouseButtonState(), new MouseButtonState(), new MouseButtonState() };
        private readonly HookQueue<MouseTrigger> triggers = new HookQueue<MouseTrigger>(32);
        private readonly HookQueue<Sample> samples = new HookQueue<Sample>(256);
        private int nextPress, droppedSamples;
        internal volatile bool Paused = true, Capturing, Recording, ObservingHardware, Overflow;
        internal volatile int Generation, LastPump = Environment.TickCount, LastPhysical = Environment.TickCount;
        internal volatile MouseBindings Bindings;
        internal volatile MouseRunGate Run;

        private struct Sample
        {
            public int Tick, Message, Button;
            public MouseInputSource Source;
            public bool Blocked;
        }

        internal MouseFilter(Func<IntPtr> foreground, IntPtr appTag)
        {
            this.foreground = foreground;
            this.appTag = appTag;
        }

        internal bool ExternalDown(int button) { return buttons[button - 1].ExternalDown; }
        internal bool ClearStaleHardware(int button, bool asyncDown) { return buttons[button - 1].ClearStaleHardware(asyncDown); }
        internal bool TriggerHeld(int button) { return button >= 3 && button <= 5 && Volatile.Read(ref pressed[button - 3]) != 0; }
        internal bool ClearStaleTrigger(int button, bool asyncDown)
        {
            return !asyncDown && button >= 3 && button <= 5 && Interlocked.Exchange(ref pressed[button - 3], 0) != 0;
        }

        internal bool StillHeld(int button, int press)
        {
            return press == 0 || Volatile.Read(ref pressed[button - 3]) == press;
        }

        internal bool Next(out MouseTrigger trigger) { return triggers.TryRead(out trigger); }

        internal void ResetAfterRestart()
        {
            Array.Clear(pressed, 0, pressed.Length);
            for (int i = 0; i < buttons.Length; i++) buttons[i] = new MouseButtonState();
            MouseTrigger ignored;
            while (triggers.TryRead(out ignored)) { }
        }

        internal void TraceEvents()
        {
            Sample sample;
            for (int i = 0; i < 256 && samples.TryRead(out sample); i++)
                InputTrace.Write("hook.button tick=" + (uint)sample.Tick + " button=" + sample.Button +
                    " message=0x" + sample.Message.ToString("X") + " source=" + sample.Source + " passed=" + !sample.Blocked);
            int dropped = Interlocked.Exchange(ref droppedSamples, 0);
            if (dropped != 0) InputTrace.Write("hook.trace.dropped=" + dropped);
        }

        internal void ObserveMotion(int flags)
        {
            if ((flags & 1) == 0) LastPhysical = Environment.TickCount;
        }

        internal bool Process(int message, int data, int flags, IntPtr extra, int tick)
        {
            var source = MouseButtonState.Identify(flags, extra, appTag);
            if (source == MouseInputSource.Hardware) LastPhysical = Environment.TickCount;
            int mapped = InputEngine.DecodeButton(message, data);
            int button = message == 0x201 || message == 0x202 ? 1 :
                message == 0x204 || message == 0x205 ? 2 : mapped;
            if (button == 0) return false;
            bool down = message == 0x201 || message == 0x204 || message == 0x207 || message == 0x20b;
            bool blocked = mapped != 0 && source == MouseInputSource.Hardware && ProcessTrigger(mapped, down);
            if (!blocked && button <= 3)
            {
                var run = Run;
                bool allowDown = source == MouseInputSource.Macro && down && run != null &&
                    !Overflow && StillHeld(run.Button, run.Press) && foreground() == run.Target;
                blocked = !buttons[button - 1].Observe(source, down, allowDown);
            }
            if (InputTrace.VerboseEnabled && !samples.TryWrite(new Sample {
                Tick = tick, Message = message, Button = button, Source = source, Blocked = blocked
            })) Interlocked.Increment(ref droppedSamples);
            return blocked;
        }

        private bool ProcessTrigger(int button, bool down)
        {
            int slot = button - 3;
            if (!down) return Interlocked.Exchange(ref pressed[slot], 0) != 0;
            int generation = Generation;
            bool capture = Capturing;
            var bindings = Bindings;
            int now = Environment.TickCount;
            if (ObservingHardware || Overflow || unchecked(now - LastPump) > MaxDispatchAge ||
                (!capture && (Paused || Recording || bindings == null)))
            {
                // A new down while disarmed must not inherit an old press whose up was lost.
                Volatile.Write(ref pressed[slot], 0);
                return false;
            }
            if (Volatile.Read(ref pressed[slot]) != 0) return true;

            var target = foreground();
            if (target == IntPtr.Zero || generation != Generation) return false;
            var macro = capture ? null : bindings.For(button, target);
            if (!capture && macro == null) return false;
            int press = unchecked(++nextPress);
            if (press == 0) press = unchecked(++nextPress);
            var trigger = new MouseTrigger {
                Button = button, Press = press, Generation = generation, Tick = now,
                Capture = capture, Target = target, Macro = macro
            };
            // Publish the held press before the UI can consume the queued start.
            Volatile.Write(ref pressed[slot], press);
            if (triggers.TryWrite(trigger)) return true;
            Volatile.Write(ref pressed[slot], 0);
            Overflow = true;
            return false;
        }
    }

    internal sealed class MouseHook : IDisposable
    {
        private readonly MouseFilter filter;
        private readonly HookProc callback;
        private readonly Thread thread;
        private readonly TaskCompletionSource<int> started = new TaskCompletionSource<int>();
        private Exception failure;
        private int stopping;
        private uint threadId;
        private long callbacks, totalTicks, peakTicks, slowCallbacks;

        internal MouseHook(MouseFilter filter)
        {
            this.filter = filter;
            callback = OnMouse;
            thread = new Thread(MessageLoop) { IsBackground = true, Name = "X11PRO mouse hook", Priority = ThreadPriority.AboveNormal };
            thread.Start();
            int error = started.Task.Wait(1200) ? started.Task.Result : 1460;
            if (error != 0)
            {
                Dispose();
                throw new Win32Exception(error);
            }
        }

        internal Exception Failure { get { return Volatile.Read(ref failure); } }
        internal bool Ready { get { return thread.IsAlive && Failure == null && Volatile.Read(ref stopping) == 0; } }

        internal string Metrics()
        {
            long count = Interlocked.Read(ref callbacks);
            double msPerTick = 1000.0 / Stopwatch.Frequency;
            return "hook.metrics count=" + count + " mean_ms=" +
                (count == 0 ? 0 : Interlocked.Read(ref totalTicks) * msPerTick / count).ToString("F3", System.Globalization.CultureInfo.InvariantCulture) +
                " max_ms=" + (Interlocked.Read(ref peakTicks) * msPerTick).ToString("F3", System.Globalization.CultureInfo.InvariantCulture) +
                " over_10ms=" + Interlocked.Read(ref slowCallbacks);
        }

        private IntPtr OnMouse(int code, IntPtr message, IntPtr data)
        {
            if (code != 0 || Failure != null || Volatile.Read(ref stopping) != 0)
                return CallNextHookEx(IntPtr.Zero, code, message, data);
            long start = Stopwatch.GetTimestamp();
            bool blocked = false;
            try
            {
                if (message.ToInt32() == 0x200) filter.ObserveMotion(Marshal.ReadInt32(data, 12));
                else
                {
                    var item = Marshal.PtrToStructure<HookData>(data);
                    blocked = filter.Process(message.ToInt32(), item.Data, item.Flags, item.Extra, item.Tick);
                }
            }
            catch (Exception ex) { Volatile.Write(ref failure, ex); }
            long elapsed = Stopwatch.GetTimestamp() - start;
            Interlocked.Increment(ref callbacks);
            Interlocked.Add(ref totalTicks, elapsed);
            if (elapsed > peakTicks) Interlocked.Exchange(ref peakTicks, elapsed);
            if (elapsed >= Stopwatch.Frequency / 100) Interlocked.Increment(ref slowCallbacks);
            return blocked ? new IntPtr(1) : CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        private void MessageLoop()
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                NativeMessage message;
                PeekMessage(out message, IntPtr.Zero, 0, 0, 0); // Create the queue before publishing its thread ID.
                Volatile.Write(ref threadId, GetCurrentThreadId());
                if (Volatile.Read(ref stopping) != 0) return;
                handle = SetWindowsHookEx(14, callback, GetModuleHandle(null), 0);
                if (handle == IntPtr.Zero)
                {
                    int error = Marshal.GetLastWin32Error();
                    started.TrySetResult(error == 0 ? 31 : error);
                    return;
                }
                started.TrySetResult(0);
                int result;
                while ((result = GetMessage(out message, IntPtr.Zero, 0, 0)) > 0)
                    DispatchMessage(ref message);
                if (result < 0) throw new Win32Exception(Marshal.GetLastWin32Error());
                if (Volatile.Read(ref stopping) == 0) throw new InvalidOperationException("Mouse hook message loop stopped.");
            }
            catch (Exception ex) { Volatile.Write(ref failure, ex); }
            finally
            {
                if (handle != IntPtr.Zero) UnhookWindowsHookEx(handle);
                started.TrySetResult(31);
            }
        }

        internal bool Stop()
        {
            bool first = Interlocked.Exchange(ref stopping, 1) == 0;
            uint id = Volatile.Read(ref threadId);
            if (first && id != 0 && thread.IsAlive && !PostThreadMessage(id, 0x12, IntPtr.Zero, IntPtr.Zero))
                InputTrace.Write("hook.quit error=" + Marshal.GetLastWin32Error());
            return thread.Join(1000);
        }

        public void Dispose() { if (!Stop()) InputTrace.Write("hook.quit timeout"); }

        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] private struct HookData { public int X, Y, Data, Flags, Tick; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] private struct NativeMessage
        {
            public IntPtr Window;
            public uint Message;
            public IntPtr WParam, LParam;
            public uint Time;
            public int X, Y;
            public uint Private;
        }
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string module);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern bool PeekMessage(out NativeMessage message, IntPtr window, uint min, uint max, uint remove);
        [DllImport("user32.dll", SetLastError = true)] private static extern int GetMessage(out NativeMessage message, IntPtr window, uint min, uint max);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref NativeMessage message);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool PostThreadMessage(uint thread, uint message, IntPtr wparam, IntPtr lparam);
    }
}
