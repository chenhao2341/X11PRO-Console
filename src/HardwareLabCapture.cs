using System;
using System.Collections.Generic;
using System.Linq;

namespace X11App
{
    public sealed class LabReport
    {
        public int schema = 1;
        public string id, version, startedAt, connection, deviceSession, firmware, mode, method, limitations;
        public int? configuredHz, configuredDpi;
        public int packets, movingReports;
        public double durationMs;
        public bool packetLimit;
        public LabRate rate;
        public LabStroke stroke;
        public LabHealth health;
        public DeviceProbeDto lastProbe;
    }

    public sealed class LabRate
    {
        public double activeMs;
        public double? hz, meanMs, medianMs, p95Ms, p99Ms, maxMs, variationPercent;
        public int intervals;
        // Upper limits in ms: 1.5, 2.5, 4.5, 8.5, 16, then everything above 16.
        public int[] intervalBins = new int[6];
        public int trendWindowMs = 250;
        public int[] trendHz;
    }

    public sealed class LabPoint { public long x, y; public double ms; }
    public sealed class LabStroke
    {
        public string axis;
        public int distanceMm;
        public long x, y;
        public double? cpi, differencePercent;
        public double largestStep, largestStepAtMs;
        public double? unusualStepThreshold;
        public int unusualSteps;
        public LabPoint[] trace;
    }

    public sealed class LabButton
    {
        public string name;
        public bool? down;
        public int presses, releases, clicks, shortRepeats, mismatches, combined;
        public double? lastIntervalMs;
        internal double? lastEdge, lastClickRelease;
    }
    public sealed class LabEdge { public string label; public double ms; public double? intervalMs; }
    public sealed class LabHealth
    {
        public LabButton[] buttons;
        public int up, down, reversals, rapidReversals;
        public long upDelta, downDelta;
        public double? lastWheelIntervalMs;
        public LabEdge[] recent;
        public int eventCount;
    }

    // QPC timestamps are taken when the foreground native window receives each WM_INPUT message.
    // This class has no dependency on the HID transport, hooks, input injection or a GUI clock.
    internal sealed class HardwareLabCapture
    {
        internal const int MaxPackets = 131072;
        internal const int MaxEvents = 64;
        private readonly long frequency;
        private readonly List<double> intervals = new List<double>();
        private readonly int[] trendCounts = new int[40]; // ten seconds, fixed time windows
        private readonly List<double> steps = new List<double>();
        private readonly List<LabPoint> trace = new List<LabPoint>();
        private readonly Queue<LabEdge> events = new Queue<LabEdge>();
        private readonly LabReport report;
        private long startQpc, lastQpc;
        private double firstMoveMs, lastMoveMs;
        private double? lastWheelMs;
        private int wheelDirection;
        private bool ended;
        internal bool Started { get; private set; }
        internal LabReport Report { get { return report; } }
        internal int DurationLimitMs { get { return report.mode == "rate" ? 10000 : 30000; } }

        internal HardwareLabCapture(string mode, string axis, int distanceMm, long frequency)
        {
            if (mode != "rate" && mode != "stroke" && mode != "health") throw new ArgumentException("请选择有效的检测项目。");
            if (mode == "stroke" && ((axis != "X" && axis != "Y") || distanceMm < 10 || distanceMm > 1000))
                throw new ArgumentException("位移测试需要选择 X 或 Y 轴，并输入 10 至 1000 毫米的整数距离。");
            if (frequency <= 0) throw new ArgumentOutOfRangeException("frequency");
            this.frequency = frequency;
            report = new LabReport { id = Guid.NewGuid().ToString("N"), mode = mode };
            if (mode == "rate")
            {
                report.rate = new LabRate();
                report.method = "前台逐条 WM_INPUT，按 QPC 到达时间统计目标鼠标的非零相对移动。趋势为每 250 ms 的完整时间窗。";
                report.limitations = "频率与间隔受主机调度、事件合并和移动停顿影响。USB 物理轮询及端到端延迟需另外测量。";
            }
            else if (mode == "stroke")
            {
                report.stroke = new LabStroke { axis = axis, distanceMm = distanceMm };
                report.method = "沿指定轴单向移动，以该轴净计数的绝对值 × 25.4 / 尺量毫米数估算 CPI。";
                report.limitations = "尺量误差、鼠标旋转、斜行和回退会改变估算。较大步长可能来自快速移动或事件合并，需重复测试。";
            }
            else
            {
                report.health = new LabHealth { buttons = new[] { "左键", "右键", "中键", "后退侧键", "前进侧键" }
                    .Select(name => new LabButton { name = name }).ToArray() };
                report.method = "统计目标鼠标的 RAWMOUSE 五键边沿和垂直滚轮有符号增量。短重复为配对松开后 40 ms 内再次按下，快速反向为 100 ms 内改变滚动方向。";
                report.limitations = "观察窗口边界、主动连点、换向或系统调度均可产生疑似异常。设备句柄可排除其他鼠标和无源事件，无法鉴别所有虚拟 HID。";
            }
        }

        internal void Start(long qpc)
        {
            if (Started) throw new InvalidOperationException("采样已开始。");
            startQpc = lastQpc = qpc;
            report.startedAt = DateTimeOffset.UtcNow.ToString("o");
            Started = true;
            if (report.stroke != null) trace.Add(new LabPoint());
        }

        internal double Elapsed(long qpc) { return Math.Max(0, (qpc - startQpc) * 1000.0 / frequency); }

        internal void Add(long qpc, int x, int y, bool relative, int flags, short wheel)
        {
            if (!Started || ended || qpc < lastQpc || report.packets >= MaxPackets) return;
            double ms = Elapsed(qpc);
            if (ms >= DurationLimitMs) return;
            lastQpc = qpc;
            report.packets++;
            report.packetLimit = report.packets >= MaxPackets;
            if (report.health != null) AddHealth(ms, flags, wheel);
            if (!relative || (x == 0 && y == 0)) return;
            if (report.movingReports == 0) firstMoveMs = ms;
            if (report.rate != null)
            {
                if (report.movingReports > 0) intervals.Add(ms - lastMoveMs);
                trendCounts[(int)(ms / report.rate.trendWindowMs)]++;
            }
            if (report.stroke != null) AddStroke(ms, x, y);
            lastMoveMs = ms;
            report.movingReports++;
        }

        private void AddStroke(double ms, int x, int y)
        {
            var stroke = report.stroke;
            stroke.x += x;
            stroke.y += y;
            double step = Math.Sqrt((double)x * x + (double)y * y);
            steps.Add(step);
            if (step > stroke.largestStep) { stroke.largestStep = step; stroke.largestStepAtMs = ms; }
            // Keep the latest point of each 125 ms bin and the origin, at most 241 points.
            int last = trace.Count - 1;
            if (last == 0 || (int)(trace[last].ms / 125) != (int)(ms / 125))
                trace.Add(new LabPoint());
            var point = trace[trace.Count - 1];
            point.x = stroke.x; point.y = stroke.y; point.ms = ms;
        }

        private void AddHealth(double ms, int flags, short wheel)
        {
            var health = report.health;
            for (int i = 0; i < health.buttons.Length; i++)
            {
                var button = health.buttons[i];
                int pair = (flags >> (2 * i)) & 3;
                if (pair == 0) continue;
                button.lastIntervalMs = ms - button.lastEdge;
                button.lastEdge = ms;
                if ((pair & 1) != 0) button.presses++;
                if ((pair & 2) != 0) button.releases++;
                if (pair == 3)
                {
                    // Both bits in a single report have no independently observable order/time.
                    button.combined++; button.down = null; button.lastClickRelease = null;
                }
                else if (pair == 1)
                {
                    if (button.down == true) button.mismatches++;
                    else if (button.lastClickRelease.HasValue && ms - button.lastClickRelease.Value <= 40) button.shortRepeats++;
                    button.down = true; button.lastClickRelease = null;
                }
                else
                {
                    if (button.down == true) { button.clicks++; button.lastClickRelease = ms; }
                    else { button.mismatches++; button.lastClickRelease = null; }
                    button.down = false;
                }
                AddEdge(button.name + (pair == 1 ? "按下" : pair == 2 ? "松开" : "同报双边沿"), ms, button.lastIntervalMs);
            }
            if ((flags & 0x400) == 0 || wheel == 0) return;
            int direction = Math.Sign(wheel);
            if (direction > 0) { health.up++; health.upDelta += wheel; }
            else { health.down++; health.downDelta -= wheel; }
            health.lastWheelIntervalMs = ms - lastWheelMs;
            if (wheelDirection != 0 && direction != wheelDirection)
            {
                health.reversals++;
                if (health.lastWheelIntervalMs <= 100) health.rapidReversals++;
            }
            wheelDirection = direction;
            lastWheelMs = ms;
            AddEdge(direction > 0 ? "滚轮向上" : "滚轮向下", ms, health.lastWheelIntervalMs);
        }

        private void AddEdge(string label, double ms, double? gap)
        {
            report.health.eventCount++;
            if (events.Count == MaxEvents) events.Dequeue();
            events.Enqueue(new LabEdge { label = label, ms = ms, intervalMs = gap });
        }

        internal LabReport Finish(long qpc)
        {
            if (!Started) throw new InvalidOperationException("尚未开始采样。");
            if (ended) return report;
            ended = true;
            report.durationMs = Math.Min(DurationLimitMs, Elapsed(report.packetLimit ? lastQpc : qpc));
            if (report.rate != null) FinishRate();
            if (report.stroke != null)
            {
                var stroke = report.stroke;
                long net = stroke.axis == "X" ? stroke.x : stroke.y;
                if (net != 0) stroke.cpi = Math.Abs((double)net) * 25.4 / stroke.distanceMm;
                if (report.configuredDpi > 0) stroke.differencePercent = 100 * (stroke.cpi / report.configuredDpi - 1);
                if (steps.Count >= 20)
                {
                    steps.Sort();
                    stroke.unusualStepThreshold = Math.Max(32, Median(steps) * 8);
                    stroke.unusualSteps = steps.Count(v => v > stroke.unusualStepThreshold.Value);
                }
                stroke.trace = trace.ToArray();
            }
            if (report.health != null) report.health.recent = events.ToArray();
            return report;
        }

        private void FinishRate()
        {
            var rate = report.rate;
            rate.activeMs = lastMoveMs - firstMoveMs;
            rate.intervals = intervals.Count;
            rate.trendHz = trendCounts.Take((int)(report.durationMs / rate.trendWindowMs))
                .Select(count => count * 1000 / rate.trendWindowMs).ToArray();
            if (intervals.Count == 0) return;
            intervals.Sort();
            rate.meanMs = intervals.Average();
            rate.medianMs = Median(intervals);
            rate.p95Ms = Percentile(intervals, .95);
            rate.p99Ms = Percentile(intervals, .99);
            rate.maxMs = intervals[intervals.Count - 1];
            double varianceSum = 0;
            foreach (double ms in intervals)
            {
                int bin = ms <= 1.5 ? 0 : ms <= 2.5 ? 1 : ms <= 4.5 ? 2 : ms <= 8.5 ? 3 : ms <= 16 ? 4 : 5;
                rate.intervalBins[bin]++;
                double residual = ms - rate.meanMs.Value;
                varianceSum += residual * residual;
            }
            if (rate.meanMs > 0) rate.variationPercent = 100 * Math.Sqrt(varianceSum / intervals.Count) / rate.meanMs;
            if (report.movingReports >= 20 && rate.activeMs >= 1000) rate.hz = intervals.Count * 1000.0 / rate.activeMs;
        }

        private static double Percentile(List<double> sorted, double q)
        {
            return sorted[(int)Math.Ceiling(sorted.Count * q) - 1];
        }

        private static double Median(List<double> sorted)
        {
            return (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) * .5;
        }
    }
}
