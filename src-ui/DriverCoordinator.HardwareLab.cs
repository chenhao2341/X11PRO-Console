using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace X11App
{
    internal sealed partial class DriverCoordinator
    {
        private HardwareLabWindow labWindow;
        private IntPtr labSeriesDevice;
        private string labSeriesId;
        private LabReport latestLabReport;

        internal void AbortHardwareLab(string reason)
        {
            if (labWindow != null) labWindow.Abort(reason);
        }

        internal async Task<object> RunHardwareLabAsync(string mode, string axis, int distanceMm)
        {
            var capture = new HardwareLabCapture(mode, axis, distanceMm, Stopwatch.Frequency);
            var owner = Control.FromHandle(hostHandle) as Form;
            if (owner == null || owner.IsDisposed || !owner.Visible || getForegroundWindow() != hostHandle)
                throw new InvalidOperationException("请将 X11PRO 控制台置于前台，再开始检测。");
            if (labWindow != null || motion != null || sleeping || busy || targetCapture.IsRunning || targetChoices.Length > 1)
                throw new InvalidOperationException("请等待设备操作或其他采样结束；多个配置接口需先识别目标鼠标。");
            if (!rawReady || lastX11Device == IntPtr.Zero || lastX11Connection == X11Connection.Other)
                throw new InvalidOperationException("请移动要检测的 X11PRO 鼠标，让 Windows 识别输入来源后重试。");
            IntPtr target = lastX11Device;
            string path = RawName(target);
            var connection = Device.InputConnection(path);
            if (connection != lastX11Connection) throw new InvalidOperationException("目标输入接口已变化，请重新移动目标鼠标。");
            var container = Device.ContainerOf(path);
            if (targetSelection != null && (container == Guid.Empty || container != targetSelection.Container))
                throw new InvalidOperationException("最近输入与已选择的设备不一致，请重新移动目标鼠标。");
            if (target != labSeriesDevice)
            {
                labSeriesDevice = target;
                labSeriesId = Guid.NewGuid().ToString("N");
            }
            var report = capture.Report;
            report.version = Program.ReleaseVersion;
            report.connection = connection.ToString();
            report.deviceSession = labSeriesId;
            report.lastProbe = deviceProbe;
            if (connection == X11Connection.Bluetooth && bluetoothReading != null && bluetoothReading.Connected &&
                String.Equals(path, bluetoothReading.Path, StringComparison.OrdinalIgnoreCase))
                report.firmware = bluetoothReading.Details.firmware;
            if (reading != null && reading.Config != null && container != Guid.Empty &&
                Device.InputConnection(reading.Path) == connection && Device.ContainerOf(reading.Path) == container)
            {
                report.firmware = reading.Firmware;
                report.configuredDpi = reading.Config.Dpi(reading.Config.Active);
                report.configuredHz = reading.Config.Hertz;
            }

            // No new hook: a temporary pass-through in the existing mapping engine
            // leaves the user's pause state and emergency/suspend decisions intact.
            using (var window = new HardwareLabWindow(capture, target, OnRawDeviceChange))
            {
                var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                window.FormClosed += delegate { done.TrySetResult(true); };
                if (engine != null) engine.SetHardwareObservation(true);
                labWindow = window;
                try
                {
                    window.Show(owner);
                    await done.Task;
                }
                finally
                {
                    labWindow = null;
                    try { if (!disposed && !owner.IsDisposed && owner.IsHandleCreated) RegisterRaw(); }
                    finally { if (engine != null) engine.SetHardwareObservation(false); }
                }
                if (window.Completed == null) return new { report = (LabReport)null, saved = false, message = window.EndReason };
            }

            bool hasSample = report.mode == "health" ? report.health.eventCount != 0 : report.movingReports != 0;
            if (!hasSample) return new { report = (LabReport)null, saved = false, message = "未收到此项目所需的目标鼠标事件，请重新采样。" };
            latestLabReport = report;
            if (connection == X11Connection.Bluetooth && target == lastX11Device && bluetoothReading != null &&
                bluetoothReading.Connected && String.Equals(path, bluetoothReading.Path, StringComparison.OrdinalIgnoreCase))
            {
                if (report.rate != null && report.rate.hz.HasValue && report.rate.activeMs >= 500 && report.rate.intervals >= 25)
                    bluetoothRate = report;
                if (report.stroke != null && report.stroke.cpi.HasValue && report.movingReports >= 4)
                    bluetoothStroke = report;
                Push("device/reading", BuildDeviceDto());
            }
            try { HardwareLabReports.Save(report); }
            catch (Exception ex)
            {
                if (!(ex is IOException) && !(ex is UnauthorizedAccessException) && !(ex is InvalidOperationException) && !(ex is InvalidDataException)) throw;
                return new { report = report, saved = false, message = "报告保留在本次窗口，可导出。本地历史未写入：" + ex.Message };
            }
            AddDiagnostic("info", "motion", "硬件实验室已保存测量，来自目标鼠标的原始报告 " + report.packets + " 份。");
            return new { report = report, saved = true, message = "检测报告已保存到本机。" };
        }

        internal bool ExportHardwareLab(string id)
        {
            var report = latestLabReport != null && latestLabReport.id == id ? latestLabReport :
                HardwareLabReports.Read().FirstOrDefault(item => item.id == id);
            if (report == null) throw new InvalidOperationException("找不到该份本地报告。");
            using (var dialog = new SaveFileDialog { Title = "导出硬件检测报告", AddExtension = true, DefaultExt = "json",
                Filter = "JSON 结构化报告 (*.json)|*.json", FileName = "X11PRO-" + report.mode + "-" + report.id.Substring(0, 8) + ".json" })
            {
                if (dialog.ShowDialog(Control.FromHandle(hostHandle)) != DialogResult.OK) return false;
                HardwareLabReports.Export(dialog.FileName, report);
                return true;
            }
        }
    }
}
