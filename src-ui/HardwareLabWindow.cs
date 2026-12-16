using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace X11App
{
    internal struct NativeMousePacket
    {
        internal IntPtr Device;
        internal int X, Y, Buttons;
        internal short Wheel;
        internal bool Relative;
        private static readonly uint Header = (uint)(8 + 2 * IntPtr.Size);

        internal static bool Read(IntPtr message, byte[] buffer, out NativeMousePacket packet)
        {
            uint size = (uint)buffer.Length;
            uint read = GetRawInputData(message, 0x10000003u, buffer, ref size, Header);
            return Decode(buffer, read, out packet);
        }

        internal static bool Decode(byte[] buffer, uint read, out NativeMousePacket packet)
        {
            packet = new NativeMousePacket();
            int offset = (int)Header;
            if (buffer == null || read > buffer.Length || read < Header + 24 ||
                BitConverter.ToUInt32(buffer, 0) != 0 || BitConverter.ToUInt32(buffer, 4) != read) return false;
            packet.Device = IntPtr.Size == 8 ? new IntPtr(BitConverter.ToInt64(buffer, 8)) : new IntPtr(BitConverter.ToInt32(buffer, 8));
            if (packet.Device == IntPtr.Zero) return false;
            packet.Relative = (BitConverter.ToUInt16(buffer, offset) & 1) == 0;
            packet.Buttons = BitConverter.ToUInt16(buffer, offset + 4);
            packet.Wheel = BitConverter.ToInt16(buffer, offset + 6);
            packet.X = BitConverter.ToInt32(buffer, offset + 12);
            packet.Y = BitConverter.ToInt32(buffer, offset + 16);
            return true;
        }

        internal bool IsFromTarget(IntPtr target, IntPtr captureWindow, IntPtr foreground, IntPtr messageCode)
        {
            return Device == target && Device != IntPtr.Zero && captureWindow != IntPtr.Zero &&
                captureWindow == foreground && (messageCode.ToInt64() & 0xff) == 0;
        }

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr input, uint command, [Out] byte[] data, ref uint size, uint header);
    }

    // A foreground-only registration replaces the host's normal registration until the window closes.
    internal sealed class HardwareLabWindow : Form
    {
        private readonly HardwareLabCapture capture;
        private readonly IntPtr target;
        private readonly Action<IntPtr, IntPtr> deviceChange;
        private readonly byte[] rawBuffer = new byte[128];
        private readonly Timer refresh = new Timer { Interval = 100 };
        private readonly Stopwatch preparing = Stopwatch.StartNew();
        private readonly Label status = new Label { AutoSize = false, Dock = DockStyle.Fill };
        private bool registered, finished;
        internal LabReport Completed { get; private set; }
        internal string EndReason { get; private set; }

        internal HardwareLabWindow(HardwareLabCapture capture, IntPtr target, Action<IntPtr, IntPtr> deviceChange)
        {
            this.capture = capture;
            this.target = target;
            this.deviceChange = deviceChange;
            var report = capture.Report;
            string title = report.mode == "rate" ? "回报率与间隔" : report.mode == "stroke" ? "位移与 CPI" : "按键与滚轮";
            Text = "X11PRO Console · " + title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(530, 255);
            Padding = new Padding(22, 18, 22, 12);
            Font = SystemFonts.MessageBoxFont;
            var help = report.mode == "rate" ? "保持快速画圈 10 秒，使鼠标持续报告相对移动。" :
                report.mode == "stroke" ? String.Format("对齐直尺，从起点沿 {0} 轴单向移动 {1} mm。到终点后松手，再按空格结束。", report.stroke.axis, report.stroke.distanceMm) :
                "让指针停在此窗口的空白区域。逐个缓慢按键并松开，再沿同一方向滚动几格，停下后换向。";
            var heading = new Label { Dock = DockStyle.Top, Height = 67, Text = title + Environment.NewLine + help };
            var footer = new Label { Dock = DockStyle.Bottom, Height = 45, Text =
                "空格开始或结束    ·    Esc 取消    ·    离开窗口自动取消" + Environment.NewLine + "测量期间暂时停用本程序的按键映射。" };
            status.Text = "准备好后按空格开始。";
            Controls.Add(status); Controls.Add(footer); Controls.Add(heading);
            KeyPreview = true;
            KeyUp += OnKeyUp;
            refresh.Tick += OnTick;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            if (InputEngine.GetForegroundWindow() != Handle) { Abort("采样窗口未获得前台焦点。"); return; }
            var devices = new[] { new RawTarget { Page = 1, Usage = 2, Flags = 0x2000u, Target = Handle } };
            registered = RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(RawTarget)));
            if (!registered) { Abort("Windows 原始输入注册失败 · " + Marshal.GetLastWin32Error()); return; }
            refresh.Start();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (registered && !finished) Abort("离开前台，已取消本次采样。");
        }

        internal void Abort(string reason)
        {
            if (finished || IsDisposed) return;
            EndReason = reason;
            finished = true;
            refresh.Stop();
            Close();
        }

        private void Complete(long qpc)
        {
            if (finished) return;
            Completed = capture.Finish(qpc);
            finished = true;
            refresh.Stop();
            Close();
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (!registered || finished || InputEngine.GetForegroundWindow() != Handle) return;
            if (e.KeyCode == Keys.Escape) Abort("已取消采样。");
            if (e.KeyCode != Keys.Space || e.Modifiers != Keys.None) return;
            if (!capture.Started) { capture.Start(Stopwatch.GetTimestamp()); OnTick(this, EventArgs.Empty); }
            else Complete(Stopwatch.GetTimestamp());
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (finished) return;
            if (InputEngine.GetForegroundWindow() != Handle) { Abort("离开前台，已取消本次采样。"); return; }
            if (!capture.Started)
            {
                if (preparing.Elapsed.TotalSeconds >= 60) Abort("等待开始超时。");
                return;
            }
            var report = capture.Report;
            long qpc = Stopwatch.GetTimestamp();
            double elapsed = capture.Elapsed(qpc);
            if (elapsed >= capture.DurationLimitMs || report.packetLimit) { Complete(qpc); return; }
            string summary;
            if (report.stroke != null) summary = String.Format("X {0}  /  Y {1} 原始计数", report.stroke.x, report.stroke.y);
            else if (report.health != null)
            {
                var health = report.health;
                string[] states = Array.ConvertAll(health.buttons, b => b.name + " " + (b.down == true ? "按下" : b.down == false ? "松开" : "—") + "  " + b.clicks);
                summary = String.Join("    ", states) + Environment.NewLine + String.Format("滚轮向上 {0} 次    向下 {1} 次    反向 {2} 次", health.up, health.down, health.reversals);
            }
            else summary = String.Format("已收到 {0} 份非零移动报告", report.movingReports);
            status.Text = String.Format("采样中   {0:F1} / {1} s", elapsed / 1000, capture.DurationLimitMs / 1000) +
                Environment.NewLine + Environment.NewLine + summary;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x00fe && registered && !finished) deviceChange(m.WParam, m.LParam);
            if (m.Msg == 0x00ff && registered && !finished && capture.Started)
            {
                long qpc = Stopwatch.GetTimestamp();
                NativeMousePacket packet;
                if (NativeMousePacket.Read(m.LParam, rawBuffer, out packet) &&
                    packet.IsFromTarget(target, Handle, InputEngine.GetForegroundWindow(), m.WParam))
                    capture.Add(qpc, packet.X, packet.Y, packet.Relative, packet.Buttons, packet.Wheel);
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            finished = true;
            refresh.Stop();
            if (Completed == null && String.IsNullOrEmpty(EndReason)) EndReason = "已关闭采样窗口。";
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) refresh.Dispose();
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawTarget { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RawTarget[] targets, uint count, uint size);
    }
}
