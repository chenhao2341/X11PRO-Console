using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace X11App
{
    // UI thread only. Store timing and a fixed vocabulary, never raw packets, key codes or paths.
    internal sealed class IncidentWindow
    {
        private sealed class Entry { internal long Time; internal string Label; }
        private readonly Queue<Entry> recent = new Queue<Entry>();
        private readonly List<Entry> marked = new List<Entry>();
        private long? marker;
        private string markedAt;

        internal void Add(long now, string label)
        {
            while (recent.Count > 0 && (recent.Count >= 192 || now - recent.Peek().Time > 60000)) recent.Dequeue();
            var item = new Entry { Time = now, Label = label };
            recent.Enqueue(item);
            if (marker.HasValue && now - marker.Value <= 15000 && marked.Count < 320) marked.Add(item);
        }

        internal void Mark(long now, string state)
        {
            marker = now;
            markedAt = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz");
            marked.Clear();
            marked.AddRange(recent.Where(e => now - e.Time <= 60000));
            Add(now, "标记 · " + state);
        }

        internal object Snapshot(long now)
        {
            return new { markedAt, remaining = Remaining(now), lines = Lines() };
        }

        private int Remaining(long now)
        {
            return marker.HasValue ? (int)Math.Max(0, (15000 - (now - marker.Value) + 999) / 1000) : 0;
        }

        internal string[] Lines()
        {
            return marked.Select(e => (e.Time - marker.Value).ToString("+0;-0;0") + " ms  " + e.Label).ToArray();
        }

        internal string Report(long now)
        {
            if (!marker.HasValue) throw new ArgumentException("请先标记异常。");
            return "X11PRO Console · 输入异常记录 " + markedAt + Environment.NewLine +
                "相对标记时间，之前最多 60 秒，之后最多 15 秒。原因待查。" +
                (Remaining(now) > 0 ? "尚在采集，已导出当前片段。" : "") + Environment.NewLine +
                String.Join(Environment.NewLine, Lines());
        }
    }

    internal sealed partial class DriverCoordinator
    {
        private readonly IncidentWindow incident = new IncidentWindow();
        private long lastPacketTime, nextMotionEvent;
        private bool bluetoothAfterIdle;
        private DateTimeOffset? bluetoothInputResumedAt;

        private void TraceIncident(string label) { incident.Add(deviceReadClock.ElapsedMilliseconds, label); }

        private static string SafePause(string reason)
        {
            if (String.IsNullOrEmpty(reason)) return "映射暂停";
            if (reason.Contains("断开")) return "设备断开保护";
            if (reason.Contains("紧急")) return "紧急停止";
            if (reason.Contains("唤醒") || reason.Contains("挂起")) return "系统电源状态变化";
            if (reason.Contains("释放")) return "输入释放保护";
            return "输入保护暂停";
        }

        internal object GetIncident(bool mark)
        {
            var now = deviceReadClock.ElapsedMilliseconds;
            if (mark)
            {
                long age = (Stopwatch.GetTimestamp() - lastPacketTime) * 1000 / Stopwatch.Frequency;
                var state = lastPacketTime == 0 ? "尚无当前设备输入" : lastX11Connection + " · 上次实体输入距今 " + Math.Max(0, age) + " ms";
                incident.Mark(now, state + " · " + (EnginePaused ? SafePause(shownInputPause) : "映射启用") +
                    (busy ? " · 正在查询" : ""));
            }
            return incident.Snapshot(now);
        }

        internal bool ExportIncident()
        {
            using (var dialog = new SaveFileDialog { Title = "导出输入异常片段", Filter = "文本文件 (*.txt)|*.txt",
                FileName = "X11PRO-输入异常-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt" })
            {
                if (dialog.ShowDialog(Control.FromHandle(hostHandle)) != DialogResult.OK) return false;
                if (!String.Equals(Path.GetExtension(dialog.FileName), ".txt", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("请选择 .txt 文件。");
                File.WriteAllText(dialog.FileName, incident.Report(deviceReadClock.ElapsedMilliseconds), Encoding.UTF8);
                return true;
            }
        }

        private void ResetActivity()
        {
            lastPacketTime = nextMotionEvent = 0;
            bluetoothAfterIdle = false;
            bluetoothInputResumedAt = null;
        }

        private void TrackInputActivity(long timestamp)
        {
            long gap = timestamp - lastPacketTime;
            bool resumed = lastPacketTime != 0 && gap >= Stopwatch.Frequency * 30L;
            lastPacketTime = timestamp;
            if (resumed)
            {
                TraceIncident(lastX11Connection + " · 空闲 " + gap / Stopwatch.Frequency + " 秒后收到实体输入");
                if (lastX11Connection == X11Connection.Bluetooth)
                {
                    bluetoothInputResumedAt = DateTimeOffset.Now;
                    bluetoothAfterIdle = deviceReadClock.ElapsedMilliseconds >= nextBluetoothGattReadAt;
                    QueueWakeProbe();
                }
            }
            if (timestamp < nextMotionEvent) return;
            nextMotionEvent = timestamp + Stopwatch.Frequency * 2L;
            TraceIncident(lastX11Connection + " · 收到实体输入");
        }
    }
}
