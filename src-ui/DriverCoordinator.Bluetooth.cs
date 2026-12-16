using System;

namespace X11App
{
    internal sealed partial class DriverCoordinator
    {
        private LabReport bluetoothRate, bluetoothStroke;
        private BluetoothReading bluetoothEndpoint;
        private long nextBluetoothGattReadAt;
        private bool? lastBluetoothLink;
        private DateTimeOffset? bluetoothConnectedSince, bluetoothDisconnectedAt, bluetoothReconnectedAt;

        private string PublishBluetoothReading(BluetoothReading fresh)
        {
            bool linkChanged = ObserveBluetoothLink(fresh);
            if (fresh.GattAttempted)
            {
                bluetoothAfterIdle = false;
                TraceIncident("蓝牙 GATT · " + fresh.Details.gattStatus + " · 电量 " + fresh.BatteryStatus +
                    (fresh.Details.batteryProbe == null ? "" : " · " + fresh.Details.batteryProbe));
            }
            if (linkChanged) TraceIncident(fresh.Connected ? "蓝牙链接已确认" : "蓝牙链接已断开");
            if (!fresh.Connected || (bluetoothReading != null && bluetoothReading.Address != fresh.Address))
                ClearBluetoothMeasurements();
            reading = null;
            bluetoothReading = fresh;
            onboardSlots = null;
            onboardStatus = OnboardPrompt;
            targetSelection = null;
            targetChoices = new DeviceCandidate[0];
            lastReadAt = fresh.Connected && fresh.GattReadAt.HasValue && fresh.Details.gattStatus == "Success"
                ? fresh.GattReadAt.Value.ToString("HH:mm:ss") : "—";
            deviceInfoText = inputSource ?? "Windows 蓝牙低功耗接口";
            if (fresh.GattAttempted)
                nextBluetoothGattReadAt = deviceReadClock.ElapsedMilliseconds + (fresh.Details.gattStatus == "Success" ? 60000 : 12000);
            if (linkChanged || fresh.GattAttempted)
                InputTrace.Write("device.get connection=Bluetooth state=" + fresh.Details.state +
                    " gatt=" + fresh.Details.gattStatus + " battery=" + fresh.BatteryStatus);
            switch (fresh.Details.state)
            {
                case "Connected":
                    deviceStatusText = "蓝牙已连接";
                    deviceInfoText = String.IsNullOrEmpty(fresh.Details.software) ? "Windows 已确认蓝牙连接" :
                        "蓝牙设备软件 " + fresh.Details.software;
                    deviceNoteText = "蓝牙尚未读回 DPI 和设定回报率。可切换至 2.4G 读取板载配置。";
                    if (fresh.Details.gattStatus == "NotRead")
                        deviceNoteText = "Windows 已确认蓝牙链接。移动鼠标后会读取设备信息，也可手动刷新。";
                    if (fresh.GattAttempted && fresh.BatteryReadAt.HasValue)
                        bluetoothBatteryHistory.Record(fresh.Path, fresh.Battery, fresh.BatteryReadAt);
                    return "BluetoothConnected";
                case "Paired":
                    deviceStatusText = "蓝牙已配对，等待鼠标";
                    deviceNoteText = "移动蓝牙鼠标可唤醒连接。";
                    return "BluetoothPaired";
                case "Ambiguous":
                    deviceStatusText = "发现多个 X11 蓝牙接口";
                    deviceNoteText = "移动要检测的 X11 鼠标以确认目标。";
                    return "BluetoothAmbiguous";
                default:
                    deviceStatusText = "已识别 X11 蓝牙输入";
                    deviceNoteText = "等待 Windows 确认蓝牙连接。";
                    return "BluetoothDetected";
            }
        }

        private bool ObserveBluetoothLink(BluetoothReading fresh)
        {
            if (fresh.Address == 0 || (fresh.Details.state != "Paired" && !fresh.Connected)) return false;
            if (bluetoothEndpoint != null && bluetoothEndpoint.Address != fresh.Address) ClearBluetoothEndpoint();
            bluetoothEndpoint = new BluetoothReading { Path = fresh.Path, Address = fresh.Address };
            var now = DateTimeOffset.Now;
            if (lastBluetoothLink == fresh.Connected)
            {
                if (fresh.Connected && !bluetoothConnectedSince.HasValue) bluetoothConnectedSince = now;
                return false;
            }
            if (fresh.Connected)
            {
                bluetoothConnectedSince = now;
                if (bluetoothDisconnectedAt.HasValue)
                {
                    bluetoothReconnectedAt = now;
                    AddDiagnostic("info", "bluetooth", "Windows 已观察到 X11 蓝牙链接恢复。");
                }
            }
            else
            {
                if (lastBluetoothLink == true)
                {
                    bluetoothDisconnectedAt = now;
                    AddDiagnostic("info", "bluetooth", "Windows 已观察到 X11 蓝牙链接断开，配对仍存在。");
                }
                bluetoothConnectedSince = null;
                nextBluetoothGattReadAt = 0;
            }
            lastBluetoothLink = fresh.Connected;
            return true;
        }

        private void ClearBluetoothEndpoint()
        {
            bluetoothEndpoint = null;
            lastBluetoothLink = null;
            bluetoothConnectedSince = bluetoothDisconnectedAt = bluetoothReconnectedAt = null;
            nextBluetoothGattReadAt = 0;
        }

        private void ClearBluetoothMeasurements()
        {
            bluetoothRate = null;
            bluetoothStroke = null;
        }

        private BluetoothDetailsDto BluetoothDetails(BluetoothReading value)
        {
            var details = value.Details;
            return new BluetoothDetailsDto
            {
                state = details.state, gattStatus = details.gattStatus, services = details.services,
                firmware = details.firmware, software = details.software, hardware = details.hardware,
                model = details.model, manufacturer = details.manufacturer,
                link = details.link, preferred = details.preferred, hid = details.hid,
                batteryCharacteristic = details.batteryCharacteristic,
                gattReadAt = FormatReadAt(value.GattReadAt),
                inputResumedAt = FormatReadAt(bluetoothInputResumedAt),
                batteryProbe = details.batteryProbe,
                connectedSince = FormatReadAt(bluetoothConnectedSince),
                disconnectedAt = FormatReadAt(bluetoothDisconnectedAt),
                reconnectedAt = FormatReadAt(bluetoothReconnectedAt),
                measuredCpi = bluetoothStroke == null ? null : bluetoothStroke.stroke.cpi,
                cpiMeasuredAt = bluetoothStroke == null ? null : bluetoothStroke.startedAt,
                measuredHz = bluetoothRate == null ? null : bluetoothRate.rate.hz,
                hzMeasuredAt = bluetoothRate == null ? null : bluetoothRate.startedAt
            };
        }
    }
}
