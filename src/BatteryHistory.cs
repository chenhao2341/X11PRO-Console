using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Serialization;

namespace X11App
{
    [XmlRoot("batteryHistory")]
    public sealed class BatteryHistoryFile
    {
        [XmlAttribute("version")] public int Version;
        [XmlElement("sample")] public List<BatteryHistorySample> Samples = new List<BatteryHistorySample>();
    }

    public sealed class BatteryHistorySample
    {
        [XmlAttribute("interface")] public string Endpoint;
        [XmlAttribute("mode")] public string Mode;
        [XmlAttribute("utc")] public string Timestamp;
        [XmlAttribute("percent")] public int Percent;
        [XmlAttribute("lowEvent")] public bool LowEvent;

        internal DateTimeOffset ReadAt
        {
            get
            {
                DateTimeOffset parsed;
                return DateTimeOffset.TryParseExact(Timestamp, "o", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)
                    ? parsed : DateTimeOffset.MinValue;
            }
        }
    }

    internal sealed class BatteryHistory
    {
        internal const int Capacity = 512;
        internal const int LowThreshold = 15;
        private const long FileLimit = 160 * 1024;
        private readonly string file;
        private readonly bool bluetooth;
        private List<BatteryHistorySample> samples;
        private bool preservePrevious;
        private bool newerFormat;
        private string notice;
        private DateTimeOffset retryAfter;

        internal BatteryHistory(string folder, bool bluetooth = false)
        {
            this.bluetooth = bluetooth;
            file = Path.Combine(folder, bluetooth ? "电量历史-蓝牙.xml" : "电量历史.xml");
        }

        internal void Record(Reading reading)
        {
            if (reading.BatteryStatus == BatteryReadStatus.Reported)
                Record(reading.Path, reading.Battery, reading.BatteryReadAt);
        }

        internal void Record(string path, int? battery, DateTimeOffset? readAt)
        {
            if (!battery.HasValue || battery < 0 || battery > 100 || !readAt.HasValue || String.IsNullOrEmpty(path)) return;
            var connection = Device.InputConnection(path);
            if (bluetooth ? connection != X11Connection.Bluetooth :
                connection != X11Connection.Receiver && connection != X11Connection.Wired) return;

            var timestamp = readAt.Value.ToUniversalTime();
            Load();
            if (newerFormat || timestamp < retryAfter) return;
            string endpoint = InterfaceKey(path);
            var previous = samples.LastOrDefault(point => point.Endpoint == endpoint && point.ReadAt >= timestamp.AddDays(-60));
            int percent = battery.Value;
            bool low = percent <= LowThreshold && (previous == null || previous.Percent > LowThreshold);
            if (previous != null)
            {
                TimeSpan gap = timestamp - previous.ReadAt;
                bool crossedThreshold = (previous.Percent <= LowThreshold) != (percent <= LowThreshold);
                if (gap <= TimeSpan.Zero || (!crossedThreshold && gap.TotalMinutes < (percent == previous.Percent ? 15 : 1)))
                    return;
            }

            var sample = new BatteryHistorySample
            {
                Endpoint = endpoint, Mode = connection.ToString(), Timestamp = timestamp.ToString("o"),
                Percent = percent, LowEvent = low
            };
            var next = samples.Where(point => point.ReadAt >= timestamp.AddDays(-60))
                .Concat(new[] { sample }).OrderBy(point => point.ReadAt).Reverse().Take(Capacity).Reverse().ToList();
            try
            {
                Disk.Save(file, new BatteryHistoryFile { Version = 1, Samples = next }, preservePrevious);
                samples = next;
                preservePrevious = false;
                notice = null;
            }
            catch (Exception ex)
            {
                if (!IsStorageFailure(ex)) throw;
                retryAfter = timestamp.AddMinutes(5);
                notice = "无法写入电量历史。已有记录仍可查看。";
            }
        }

        internal BatteryHistoryDto Read(string currentPath, DateTimeOffset now)
        {
            Load();
            string endpoint = String.IsNullOrEmpty(currentPath) ? null : InterfaceKey(currentPath);
            var timelines = samples.Where(point => point.ReadAt >= now.AddDays(-60))
                .GroupBy(point => point.Endpoint)
                .OrderByDescending(group => group.Last().ReadAt)
                .Select(group => new BatteryTimelineDto
                {
                    mode = group.Last().Mode,
                    current = group.Key == endpoint,
                    points = group.Select(point => new BatteryPointDto
                    {
                        timestamp = point.Timestamp, percent = point.Percent, lowEvent = point.LowEvent
                    }).ToArray()
                }).ToArray();
            return new BatteryHistoryDto { timelines = timelines, notice = notice };
        }

        private void Load()
        {
            if (samples != null) return;
            samples = new List<BatteryHistorySample>();
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists) return;
                if (info.Length > FileLimit) throw new InvalidDataException();
                var stored = Disk.Read<BatteryHistoryFile>(file);
                if (stored.Version > 1)
                {
                    newerFormat = true;
                    notice = "电量历史由较新版本保存。";
                    return;
                }
                if (stored.Version != 1 || stored.Samples == null || stored.Samples.Count > Capacity ||
                    stored.Samples.Any(point => !IsValid(point))) throw new InvalidDataException();
                samples = stored.Samples.OrderBy(point => point.ReadAt).ToList();
            }
            catch (Exception ex)
            {
                if (!IsStorageFailure(ex)) throw;
                notice = "已有电量历史无法读取。收到有效电量后将重新记录。";
                preservePrevious = true;
            }
        }

        private static bool IsStorageFailure(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException ||
                ex is InvalidOperationException || ex is InvalidDataException;
        }

        private bool IsValid(BatteryHistorySample point)
        {
            return point != null && point.Endpoint != null && point.Endpoint.Length == 64 &&
                point.Endpoint.All(character => Uri.IsHexDigit(character)) &&
                (bluetooth ? point.Mode == "Bluetooth" : point.Mode == "Receiver" || point.Mode == "Wired") &&
                point.Percent >= 0 && point.Percent <= 100 && point.ReadAt != DateTimeOffset.MinValue;
        }

        private static string InterfaceKey(string path)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant()))).Replace("-", "");
        }
    }

    public sealed class BatteryHistoryDto
    {
        public BatteryTimelineDto[] timelines;
        public string notice;
    }

    public sealed class BatteryTimelineDto
    {
        public string mode;
        public bool current;
        public BatteryPointDto[] points;
    }

    public sealed class BatteryPointDto
    {
        public string timestamp;
        public int percent;
        public bool lowEvent;
    }
}
