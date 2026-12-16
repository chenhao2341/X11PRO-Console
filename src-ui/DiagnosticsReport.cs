using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace X11App
{
    internal static class DiagnosticsReport
    {
        private static readonly Lazy<string> buildRevision = new Lazy<string>(ReadBuildRevision);
        private static readonly Dictionary<string, string> eventLabels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "settings", "配置" }, { "engine", "输入引擎" }, { "hook", "鼠标钩子" },
            { "hotkey", "全局快捷键" }, { "pause", "安全暂停" }, { "raw", "原始输入" },
            { "hid", "HID 读取" }, { "bluetooth", "蓝牙读取" }, { "battery", "电量" }, { "device", "设备参数" },
            { "recovery", "硬件恢复" }, { "onboard", "板载检测" }, { "motion", "移动采样" },
            { "system", "提示音标记" }, { "power", "系统电源" }, { "tray", "托盘" },
            { "exit", "退出" }, { "webview", "WebView2" }, { "screenshot", "截屏" },
            { "macro", "宏" }, { "profile", "方案" }, { "backup", "配置备份" },
            { "binding", "绑定" }, { "record", "录制" }
        };

        internal static string SourceRevision { get { return buildRevision.Value; } }

        private static string ReadBuildRevision()
        {
            try
            {
                const string prefix = "Source revision: ";
                var file = new FileInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BUILD-INFO.txt"));
                if (!file.Exists || file.Length > 4096) return null;
                foreach (string line in File.ReadLines(file.FullName))
                {
                    if (!line.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string revision = line.Substring(prefix.Length).Trim();
                    return Regex.IsMatch(revision, @"\A(?:[a-f0-9]{40}|[a-f0-9]{64})\z") ? revision : null;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        internal static string ClassifyProbeFailure(Exception error)
        {
            if (error is ReceiverOfflineException) return "ReceiverOffline";
            if (error is DeviceNotFoundException) return "NotDetected";
            if (error is ChooseDeviceException) return "Ambiguous";
            if (error is TimeoutException) return "Timeout";
            if (error is IOException || error is System.ComponentModel.Win32Exception) return "IoError";
            if (error is ArgumentException) return "InvalidReply";
            return "Unexpected";
        }

        internal static string ProbeLabel(string result)
        {
            switch (result)
            {
                case "Success": return "参数读取成功";
                case "BluetoothConnected": return "Windows 已确认蓝牙连接";
                case "BluetoothPaired": return "蓝牙已配对，等待连接";
                case "BluetoothDetected": return "已识别蓝牙输入，等待 Windows 确认";
                case "BluetoothAmbiguous": return "有多个蓝牙目标，请移动目标鼠标";
                case "ReceiverOffline": return "接收器存在，鼠标未响应";
                case "NotDetected": return "未发现配置接口";
                case "Ambiguous": return "检测到多个配置接口";
                case "Timeout": return "设备回复超时";
                case "IoError": return "设备通信中断";
                case "InvalidReply": return "设备配置回复无效";
                case "Interrupted": return "读取期间连接状态变化";
                case "Deferred": return "控制台离开前台，读取已停止";
                case "Unexpected": return "读取失败";
                default: return "尚未读取";
            }
        }

        internal static string BatteryLabel(string status)
        {
            switch (status)
            {
                case "Reported": return "设备原始百分比";
                case "WindowsCached": return "Windows 缓存百分比";
                case "NotExposed": return "蓝牙设备未公开电量服务";
                case "NotReadable": return "蓝牙电量服务不可读";
                case "Unavailable": return "蓝牙电量暂不可用";
                case "Timeout": return "电量查询超时";
                case "InvalidReply": return "电量回复格式异常";
                case "IoError": return "电量查询通信失败";
                default: return "无电量数据";
            }
        }

        private static string ConnectionLabel(string kind)
        {
            switch (kind)
            {
                case "Receiver": return "2.4G";
                case "ReceiverOffline": return "2.4G 接收器在位，鼠标未响应";
                case "Wired": return "有线";
                case "Bluetooth": return "蓝牙";
                case "MultiCandidate": return "多个配置接口";
                default: return "未确认";
            }
        }

        private static string UtcTime(string timestamp)
        {
            DateTimeOffset value;
            return DateTimeOffset.TryParseExact(timestamp, "o", CultureInfo.InvariantCulture, DateTimeStyles.None, out value)
                ? value.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture) : "—";
        }

        internal static string Format(DiagnosticsRuntimeDto runtime, DeviceReadingDto device, EngineStateDto engine,
            IEnumerable<DiagnosticLogDto> events)
        {
            var report = new StringBuilder();
            report.AppendLine(Program.AppDisplayName + " " + Program.ReleaseVersion + " · 诊断报告");
            report.AppendLine("生成时间 " + UtcTime(DateTimeOffset.UtcNow.ToString("o")));
            report.AppendLine("源码提交 " + (runtime.sourceRevision ?? "未知"));
            report.AppendLine("运行时间 " + runtime.uptimeSeconds + " 秒");
            report.AppendLine();
            report.AppendLine("输入引擎 " + (engine.ready ? "钩子已安装" : "钩子不可用") +
                " · " + (engine.paused ? "映射已暂停" : "映射已启用") +
                " · Raw Input " + (engine.rawReady ? "已注册" : "未注册") +
                " · " + (engine.releasePending ? "有输入待释放" : "释放账本为空"));
            report.AppendLine("紧急停止快捷键 " + (engine.hotkeyRegistered ? "Ctrl + Shift + F12" :
                "未注册（Windows 错误 " + engine.hotkeyError + "）"));
            report.AppendLine("连接 " + ConnectionLabel(device.connectionKind));
            if (device.input != null)
            {
                var modes = device.input.interfaces;
                report.AppendLine("Windows 可见输入接口 " + (modes == null ? "未取得枚举结果" :
                    modes.Length == 0 ? "未枚举到已识别接口" : String.Join("、", modes.Select(ConnectionLabel))));
                if (device.input.recentKind != null)
                    report.AppendLine("最近识别到的输入 " + ConnectionLabel(device.input.recentKind) + " · " + UtcTime(device.input.recentAt));
            }
            report.AppendLine("固件 " + (Regex.IsMatch(device.firmware ?? "", @"\A[0-9]\.[0-9]\.[0-9]\z") ? device.firmware : "未知"));
            if (device.bluetooth != null)
            {
                var ble = device.bluetooth;
                report.AppendLine("蓝牙 GATT " + ble.gattStatus);
                if (ble.gattReadAt != null) report.AppendLine("最近 GATT 查询 " + UtcTime(ble.gattReadAt));
                if (ble.link != null)
                    report.AppendLine("蓝牙链路 " + ble.link.intervalMs.ToString(CultureInfo.InvariantCulture) + " ms · 空闲可跳过 " +
                        ble.link.latencyEvents + " 个连接事件 · 监督超时 " + ble.link.supervisionTimeoutMs + " ms" +
                        (ble.link.txPhy != null && ble.link.rxPhy != null ? " · PHY " + ble.link.txPhy + "/" + ble.link.rxPhy : ""));
                if (ble.disconnectedAt != null) report.AppendLine("上次蓝牙断开观测 " + UtcTime(ble.disconnectedAt));
                if (ble.reconnectedAt != null) report.AppendLine("上次蓝牙重连观测 " + UtcTime(ble.reconnectedAt));
                if (ble.services.Length != 0) report.AppendLine("蓝牙服务 " + String.Join(" · ", ble.services));
                if (Regex.IsMatch(ble.software ?? "", @"\A[0-9]{1,4}(?:\.[0-9]{1,4}){1,3}\z"))
                    report.AppendLine("蓝牙设备软件 " + ble.software);
                if (ble.measuredCpi.HasValue) report.AppendLine("蓝牙位移实测 " + ble.measuredCpi.Value.ToString("F0", CultureInfo.InvariantCulture) + " CPI · " + UtcTime(ble.cpiMeasuredAt));
                if (ble.measuredHz.HasValue) report.AppendLine("蓝牙主机报告实测 " + ble.measuredHz.Value.ToString("F1", CultureInfo.InvariantCulture) + " Hz · " + UtcTime(ble.hzMeasuredAt));
            }
            if (device.connected && device.activeStage >= 0 && device.activeStage < device.dpis.Length)
                report.AppendLine("设备读回 " + device.dpis[device.activeStage] + " DPI · " + device.hertz + " Hz");
            report.AppendLine("电量 " + (device.battery.HasValue ? device.battery + "% · " : "") +
                BatteryLabel(device.batteryStatus) + " · " + UtcTime(device.batteryReadAt));
            if (device.previousBattery.HasValue)
                report.AppendLine("上次电量 " + device.previousBattery + "% · " + UtcTime(device.previousBatteryAt));
            if (device.batteryReplyLength.HasValue)
                report.AppendLine("电量原始回复 " + device.batteryReplyLength + " 字节 · [8] " +
                    FormatByte(device.batteryRawByte8) + " · [9] " + FormatByte(device.batteryRawByte9));
            report.AppendLine((device.probe != null && device.probe.transport == "Bluetooth" ? "最近蓝牙刷新 " : "最近 HID 刷新 ") +
                (device.probe == null ? ProbeLabel(null) :
                ProbeLabel(device.probe.result) + " · " + device.probe.elapsedMs + " ms · " + UtcTime(device.probe.finishedAt)));
            report.AppendLine();
            report.AppendLine("本次会话事件（UTC 时间、级别及类型）");
            foreach (var entry in events)
            {
                string category;
                if (entry.category == null || !eventLabels.TryGetValue(entry.category, out category)) category = "其他";
                string level = entry.level == "error" ? "错误" : entry.level == "warn" ? "警告" : "信息";
                report.AppendLine(UtcTime(entry.timestamp) + "  " + level + "  " + category);
            }
            return report.ToString();
        }

        private static string FormatByte(int? value)
        {
            return value.HasValue ? "0x" + value.Value.ToString("X2", CultureInfo.InvariantCulture) : "—";
        }
    }
}
