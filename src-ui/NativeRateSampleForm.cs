using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace X11App
{
    internal sealed class NativeRateSampleForm : Form
    {
        private readonly Action<IntPtr, int, int, int, bool, long, bool> onPacket;
        private readonly Func<MotionCapture> getCapture;
        private readonly double durationSeconds;
        private readonly Stopwatch elapsedWatch = new Stopwatch();
        private readonly Timer refreshTimer = new Timer { Interval = 100 };
        private readonly Button cancelButton;
        private readonly List<double> rateHistory = new List<double>();
        private readonly byte[] singleBuffer = new byte[128];
        private readonly byte[] batchBuffer = new byte[65536];
        private readonly GCHandle batchHandle;
        private long prevReports;
        private long prevQpc;
        private bool foregroundActive = true;
        private bool finished;

        internal bool UserCancelled { get; private set; }
        private Icon ownedIcon;

        internal NativeRateSampleForm(
            Action<IntPtr, int, int, int, bool, long, bool> onPacket,
            Func<MotionCapture> getCapture,
            double durationSeconds = 10.0)
        {
            this.onPacket = onPacket;
            this.getCapture = getCapture;
            this.durationSeconds = durationSeconds;
            batchHandle = GCHandle.Alloc(batchBuffer, GCHandleType.Pinned);

            Text = "X11PRO Console · 前景回报率直采";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(500, 320);
            BackColor = Color.FromArgb(12, 14, 18);
            ForeColor = Color.FromArgb(241, 245, 249);
            DoubleBuffered = true;
            try
            {
                using (var stream = typeof(NativeRateSampleForm).Assembly.GetManifestResourceStream("X11App.x11pro.ico"))
                {
                    if (stream != null)
                    {
                        ownedIcon = new Icon(stream, SystemInformation.SmallIconSize);
                        Icon = ownedIcon;
                    }
                }
            }
            catch { }

            cancelButton = new Button
            {
                Text = "取消采样",
                Size = new Size(104, 32),
                Location = new Point(372, 270),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(27, 32, 40),
                ForeColor = Color.FromArgb(241, 245, 249),
                Cursor = Cursors.Hand
            };
            cancelButton.FlatAppearance.BorderColor = Color.FromArgb(56, 65, 82);
            cancelButton.Click += delegate { CancelFromHost(); };
            Controls.Add(cancelButton);

            HandleCreated += delegate
            {
                int dark = 1;
                try { DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)); } catch { }
            };
            refreshTimer.Tick += OnTimerTick;
            Activated += delegate { foregroundActive = true; Invalidate(); };
            Deactivate += delegate { foregroundActive = false; Invalidate(); };
            Shown += OnFormShown;
        }

        internal void CancelFromHost()
        {
            if (finished) return;
            finished = true;
            UserCancelled = true;
            DialogResult = DialogResult.Cancel;
            if (!IsDisposed) Close();
        }

        private void OnFormShown(object sender, EventArgs e)
        {
            Activate();
            Focus();
            RegisterForegroundRaw();
            prevQpc = Stopwatch.GetTimestamp();
            elapsedWatch.Start();
            refreshTimer.Start();
        }

        private void RegisterForegroundRaw()
        {
            var targets = new[] { new RawDeviceTarget { Page = 1, Usage = 2, Flags = 0x2000u, Target = Handle } };
            bool ok = RegisterRawInputDevices(targets, 1u, (uint)Marshal.SizeOf(typeof(RawDeviceTarget)));
            int error = ok ? 0 : Marshal.GetLastWin32Error();
            InputTrace.Write("raw.register mode=native-foreground ok=" + ok + " error=" + error);
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            var capture = getCapture();
            long nowQpc = Stopwatch.GetTimestamp();
            if (capture != null && prevQpc > 0 && nowQpc > prevQpc)
            {
                long deltaReports = capture.Reports - prevReports;
                double dt = (double)(nowQpc - prevQpc) / Stopwatch.Frequency;
                if (dt > 0.02 && deltaReports > 0)
                {
                    rateHistory.Add(deltaReports / dt);
                    if (rateHistory.Count > 64) rateHistory.RemoveAt(0);
                }
            }
            if (capture != null) prevReports = capture.Reports;
            prevQpc = nowQpc;

            if (elapsedWatch.Elapsed.TotalSeconds >= durationSeconds && !finished)
            {
                finished = true;
                refreshTimer.Stop();
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x00FF)
            {
                long qpc = Stopwatch.GetTimestamp();
                bool fromSink = (m.WParam.ToInt64() & 0xFFL) != 0L;
                ProcessSingleRawInput(m.LParam, qpc, fromSink);
                DrainRawInputBuffer(qpc);
            }
            base.WndProc(ref m);
        }

        private void ProcessSingleRawInput(IntPtr hRawInput, long qpc, bool fromSink)
        {
            uint headerSize = (uint)(8 + 2 * IntPtr.Size);
            uint size = (uint)singleBuffer.Length;
            uint bytes = GetRawInputData(hRawInput, 0x10000003u, singleBuffer, ref size, headerSize);
            if (bytes == UInt32.MaxValue || bytes < headerSize + 24 || BitConverter.ToUInt32(singleBuffer, 0) != 0) return;

            IntPtr device = IntPtr.Size == 8
                ? new IntPtr(BitConverter.ToInt64(singleBuffer, 8))
                : new IntPtr(BitConverter.ToInt32(singleBuffer, 8));
            if (device == IntPtr.Zero) return;

            int mouseFlags = BitConverter.ToUInt16(singleBuffer, (int)headerSize);
            int buttons = BitConverter.ToUInt16(singleBuffer, (int)headerSize + 4) & 0x03ff;
            int dx = BitConverter.ToInt32(singleBuffer, (int)headerSize + 12);
            int dy = BitConverter.ToInt32(singleBuffer, (int)headerSize + 16);
            onPacket(device, buttons, dx, dy, (mouseFlags & 1) == 0, qpc, fromSink);
        }

        private void DrainRawInputBuffer(long qpc)
        {
            uint headerSize = (uint)(8 + 2 * IntPtr.Size);
            IntPtr basePtr = batchHandle.AddrOfPinnedObject();
            int align = IntPtr.Size;

            for (int loop = 0; loop < 64; loop++)
            {
                uint bytes = (uint)batchBuffer.Length;
                int count = GetRawInputBuffer(basePtr, ref bytes, headerSize);
                if (count <= 0) break;

                int offset = 0;
                for (int i = 0; i < count; i++)
                {
                    if (offset + headerSize + 24 > batchBuffer.Length) break;
                    uint dwType = (uint)Marshal.ReadInt32(basePtr, offset);
                    int dwSize = Marshal.ReadInt32(basePtr, offset + 4);
                    if (dwSize < (int)headerSize + 24) break;
                    IntPtr device = Marshal.ReadIntPtr(basePtr, offset + 8);
                    bool itemSink = (Marshal.ReadIntPtr(basePtr, offset + 8 + IntPtr.Size).ToInt64() & 0xFFL) != 0L;
                    if (dwType == 0 && device != IntPtr.Zero)
                    {
                        int mouseFlags = (ushort)Marshal.ReadInt16(basePtr, offset + (int)headerSize);
                        int buttons = (ushort)Marshal.ReadInt16(basePtr, offset + (int)headerSize + 4) & 0x03ff;
                        int dx = Marshal.ReadInt32(basePtr, offset + (int)headerSize + 12);
                        int dy = Marshal.ReadInt32(basePtr, offset + (int)headerSize + 16);
                        onPacket(device, buttons, dx, dy, (mouseFlags & 1) == 0, qpc, itemSink);
                    }
                    offset += (dwSize + align - 1) & ~(align - 1);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var capture = getCapture();
            double remaining = Math.Max(0.0, durationSeconds - elapsedWatch.Elapsed.TotalSeconds);
            double progress = Math.Max(0.0, Math.Min(1.0, elapsedWatch.Elapsed.TotalSeconds / durationSeconds));

            using (var titleFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold))
            using (var bodyFont = new Font("Microsoft YaHei UI", 9.5f))
            using (var monoFont = new Font("Consolas", 20f, FontStyle.Bold))
            using (var smallFont = new Font("Microsoft YaHei UI", 8.5f))
            using (var cardBrush = new SolidBrush(Color.FromArgb(20, 24, 30)))
            using (var borderPen = new Pen(Color.FromArgb(38, 45, 56), 1f))
            using (var mutedBrush = new SolidBrush(Color.FromArgb(152, 162, 179)))
            using (var brightBrush = new SolidBrush(Color.FromArgb(241, 245, 249)))
            using (var accentBrush = new SolidBrush(Color.FromArgb(75, 184, 244)))
            using (var okBrush = new SolidBrush(Color.FromArgb(52, 211, 153)))
            using (var warnBrush = new SolidBrush(Color.FromArgb(245, 158, 11)))
            {
                g.DrawString("请在此窗口内快速连续画圈移动鼠标", titleFont, brightBrush, 24, 18);
                g.DrawString(
                    foregroundActive
                        ? "焦点状态：原生前景直采 (无 WebView2 跨进程 125Hz 限流)"
                        : "当前窗口未在前台 · 请点击窗口内任意空白处保持直采",
                    smallFont,
                    foregroundActive ? okBrush : warnBrush,
                    24, 44);

                var cardRect = new Rectangle(24, 72, 452, 182);
                g.FillRectangle(cardBrush, cardRect);
                g.DrawRectangle(borderPen, cardRect);

                string hzText = capture != null && capture.HostRate.HasValue
                    ? String.Format("{0:F0} Hz", capture.HostRate.Value)
                    : "-- Hz";
                g.DrawString(hzText, monoFont, brightBrush, 40, 84);
                g.DrawString(String.Format("剩余 {0:F1} s", remaining), titleFont, accentBrush, 368, 92);

                long reports = capture == null ? 0 : capture.Reports;
                long rimIn = capture == null ? 0 : capture.RimInputReports;
                long rimSink = capture == null ? 0 : capture.RimSinkReports;
                string hist = capture == null ? "" : capture.SummaryHistogram();

                g.DrawString(
                    String.Format("移动报告：{0} 包   前景 RIM_INPUT：{1}   后台限流 RIM_INPUTSINK：{2}", reports, rimIn, rimSink),
                    bodyFont, mutedBrush, 40, 128);
                g.DrawString(
                    String.IsNullOrEmpty(hist) ? "移动报告间隔统计将随数据出现…" : hist,
                    smallFont, mutedBrush, 40, 150);

                // Sparkline box inside card
                var plotRect = new Rectangle(40, 176, 420, 62);
                using (var plotBg = new SolidBrush(Color.FromArgb(16, 18, 24)))
                {
                    g.FillRectangle(plotBg, plotRect);
                    g.DrawRectangle(borderPen, plotRect);
                }

                if (rateHistory.Count >= 2)
                {
                    double maxHz = 1200.0;
                    for (int i = 0; i < rateHistory.Count; i++)
                        if (rateHistory[i] > maxHz) maxHz = rateHistory[i];
                    var pts = new PointF[rateHistory.Count];
                    for (int i = 0; i < rateHistory.Count; i++)
                    {
                        float px = plotRect.Left + 4 + (plotRect.Width - 8) * i / (float)(rateHistory.Count - 1);
                        float norm = (float)Math.Max(0.0, Math.Min(1.0, rateHistory[i] / maxHz));
                        float py = plotRect.Bottom - 6 - (plotRect.Height - 12) * norm;
                        pts[i] = new PointF(px, py);
                    }
                    using (var wavePen = new Pen(Color.FromArgb(75, 184, 244), 2f))
                        g.DrawLines(wavePen, pts);
                }

                // Bottom progress bar
                var barTrack = new Rectangle(24, 281, 332, 8);
                g.FillRectangle(cardBrush, barTrack);
                if (progress > 0.01)
                    g.FillRectangle(accentBrush, new Rectangle(24, 281, (int)(332 * progress), 8));
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                refreshTimer.Stop();
                refreshTimer.Dispose();
                cancelButton.Dispose();
                if (ownedIcon != null) ownedIcon.Dispose();
                if (batchHandle.IsAllocated) batchHandle.Free();
            }
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawDeviceTarget { public ushort Page, Usage; public uint Flags; public IntPtr Target; }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RawDeviceTarget[] targets, uint count, uint size);

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr input, uint command, [Out] byte[] data, ref uint size, uint header);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetRawInputBuffer(IntPtr pData, ref uint pcbSize, uint cbSizeHeader);
    }
}
