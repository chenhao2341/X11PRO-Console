using System;

namespace X11App
{
    internal sealed class MotionCapture
    {
        private const int MinimumRateReports = 20;
        public long X { get; private set; }
        public long Y { get; private set; }
        public long Reports { get; private set; }
        public long RimInputReports { get; private set; }
        public long RimSinkReports { get; private set; }
        public long Le15Ms { get; private set; }
        public long Le25Ms { get; private set; }
        public long Le45Ms { get; private set; }
        public long Ge60Ms { get; private set; }
        private long firstMs, lastMs;
        private long firstQpc, lastQpc, prevQpc, qpcFrequency;

        public long ActiveMilliseconds
        {
            get
            {
                if (qpcFrequency > 0 && lastQpc >= firstQpc)
                    return (long)Math.Round((lastQpc - firstQpc) * 1000.0 / qpcFrequency);
                return lastMs - firstMs;
            }
        }

        public double ActiveExactMilliseconds
        {
            get
            {
                return qpcFrequency > 0 ? (lastQpc - firstQpc) * 1000.0 / qpcFrequency : (double)(lastMs - firstMs);
            }
        }

        public double? HostRate
        {
            get
            {
                double exactMs = ActiveExactMilliseconds;
                return Reports >= MinimumRateReports && exactMs >= 1000.0
                    ? (Reports - 1) * 1000.0 / exactMs
                    : (double?)null;
            }
        }

        public void Add(int x, int y, long timeMs)
        {
            if (x == 0 && y == 0) return;
            if (Reports == 0) firstMs = timeMs;
            lastMs = timeMs;
            X += x; Y += y; Reports++;
        }

        public void AddHighRes(int x, int y, long qpcTimestamp, long frequency, bool fromSink)
        {
            if (x == 0 && y == 0) return;
            if (frequency <= 0)
            {
                Add(x, y, qpcTimestamp);
                return;
            }
            if (Reports == 0)
            {
                firstQpc = qpcTimestamp;
                qpcFrequency = frequency;
            }
            else if (qpcTimestamp >= prevQpc)
            {
                double dtMs = (qpcTimestamp - prevQpc) * 1000.0 / frequency;
                if (dtMs <= 1.5) Le15Ms++;
                else if (dtMs <= 2.5) Le25Ms++;
                else if (dtMs <= 4.5) Le45Ms++;
                else Ge60Ms++;
            }
            prevQpc = lastQpc = qpcTimestamp;
            if (fromSink) RimSinkReports++;
            else RimInputReports++;
            X += x; Y += y; Reports++;
        }

        public string SummaryHistogram()
        {
            long total = Le15Ms + Le25Ms + Le45Ms + Ge60Ms;
            if (total <= 0) return "";
            return String.Format("间隔 <=1.5ms:{0} · ~2ms:{1} · ~4ms:{2} · >=6ms:{3}",
                Le15Ms, Le25Ms, Le45Ms, Ge60Ms);
        }
    }
}
