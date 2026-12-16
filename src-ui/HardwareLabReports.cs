using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace X11App
{
    internal static class HardwareLabReports
    {
        internal const int Capacity = 24;
        private static string HistoryPath { get { return Path.Combine(Disk.Folder, "硬件实验室", "history.xml"); } }

        internal static LabReport[] Read()
        {
            var file = new FileInfo(HistoryPath);
            if (!file.Exists) return new LabReport[0];
            if (file.Length > 4 * 1024 * 1024) throw new InvalidDataException("实验室历史文件超过容量限制。");
            var reports = Disk.Read<LabReport[]>(file.FullName);
            if (reports == null || reports.Length > Capacity || !reports.All(Valid))
                throw new InvalidDataException("实验室历史文件格式异常，请保留原文件。");
            return reports;
        }

        private static bool Valid(LabReport item)
        {
            Guid id;
            if (item == null || item.schema != 1 || !Guid.TryParseExact(item.id, "N", out id)) return false;
            if (item.mode == "rate") return item.rate != null && item.rate.intervalBins != null &&
                item.rate.intervalBins.Length == 6 && item.rate.trendHz != null && item.rate.trendHz.Length <= 40;
            if (item.mode == "stroke") return item.stroke != null && item.stroke.trace != null && item.stroke.trace.Length <= 241 &&
                item.stroke.trace.All(p => p != null);
            return item.mode == "health" && item.health != null && item.health.buttons != null &&
                item.health.buttons.Length == 5 && item.health.buttons.All(b => b != null) &&
                item.health.recent != null && item.health.recent.Length <= HardwareLabCapture.MaxEvents && item.health.recent.All(e => e != null);
        }

        internal static void Save(LabReport report)
        {
            if (!Valid(report)) throw new InvalidDataException("检测报告不完整。");
            var retained = Read().Where(old => old.id != report.id).Take(Capacity - 1);
            Disk.Save(HistoryPath, new[] { report }.Concat(retained).ToArray());
        }

        internal static void Export(string path, LabReport report)
        {
            if (!String.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请选择 .json 格式的导出文件名。");
            var json = new JavaScriptSerializer().Serialize(report);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
