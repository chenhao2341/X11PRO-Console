using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace X11App
{
    internal static class DiagnosticsChecks
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Disk.Folder = args[0];
            var checks = new Action[]
            {
                OnboardReadDiscardedAfterSuspend, OnboardReadFailureIsWarning, BatteryReplyBoundaries,
                BatteryTransportDistinguishesTruncation, BatteryIncreaseIsDisplayed, DeviceReadRecordsFailure,
                BatteryFallbackIsBoundToTheReading, BatteryReplyPreservesEvidence,
                InterfacePresenceDoesNotProveInput, SuspendedProbeWaitsForResume, BackgroundWindowDefersHardwareRead,
                ForegroundLostDuringEnumerationDefersHardwareRead, RawMovementRetriesOnce,
                RemovalClearsEvidenceWithoutInputHook, SustainedInputRefreshesEvidence,
                DiagnosticReportRedactsPersonalData, HotkeyStatusUsesNativeResult
            };
            int failures = 0;
            foreach (var check in checks)
            {
                try
                {
                    check();
                    Console.WriteLine("PASS " + check.Method.Name);
                }
                catch (Exception error)
                {
                    failures++;
                    Console.Error.WriteLine("FAIL " + check.Method.Name + ": " + error.Message);
                }
            }
            return failures == 0 ? 0 : 1;
        }

        private static void OnboardReadDiscardedAfterSuspend()
        {
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            using (var coordinator = Coordinator(() =>
            {
                entered.Set();
                if (!release.Wait(5000)) throw new TimeoutException();
            }))
            {
                var check = coordinator.CheckOnboardAsync();
                try
                {
                    Require(entered.Wait(5000), "Onboard query did not start.");
                    coordinator.OnPowerBroadcast(4);
                }
                finally { release.Set(); }
                check.GetAwaiter().GetResult();
                Require(coordinator.BuildDeviceDto().onboardStatus.Contains("连接状态变化"),
                    "The old query is still displayed as current after a suspend.");
            }
        }

        private static void OnboardReadFailureIsWarning()
        {
            using (var coordinator = Coordinator(() => { throw new IOException("板载读取测试失败"); }))
            {
                coordinator.CheckOnboardAsync().GetAwaiter().GetResult();
                Require(coordinator.BuildSnapshot().diagnostics.Any(log => log.category == "onboard" && log.level == "warn"),
                    "The onboard read error cannot be found with the warnings filter.");
            }
        }

        private static void BatteryReplyBoundaries()
        {
            var report = new byte[64];
            report[0] = 0xaa;
            report[1] = 0x30;
            report[2] = 0xa5;
            report[4] = 0x0a;
            Require(Device.DecodeBattery(report) == 0, "A valid zero-percent sample was lost.");
            report[8] = 100;
            Require(Device.DecodeBattery(report) == 100, "A valid full sample was lost.");
            report[8] = 101;
            Require(Device.DecodeBattery(report) == null, "An invalid percentage was accepted.");
            report[8] = 55;
            report[4] = 0xff;
            Require(Device.DecodeBattery(report) == null, "A reply from another operation was accepted.");
            Require(Device.DecodeBattery(new byte[8]) == null, "A truncated battery reply was accepted.");
        }

        private static void DeviceReadRecordsFailure()
        {
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => { throw new TimeoutException("test timeout"); }))
            {
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var device = coordinator.BuildDeviceDto();
                Require(!device.connected && device.battery == null, "Failed read presented device data.");
                Require(device.probe.result == "Timeout" && device.probe.finishedAt != null &&
                    device.probe.elapsedMs >= 0, "A failed read was not recorded.");
                Require(coordinator.BuildSnapshot().diagnostics.Any(log => log.category == "hid" && log.level == "warn"),
                    "The HID timeout was not recorded as a warning.");
            }
        }

        private static void BatteryTransportDistinguishesTruncation()
        {
            var truncated = new byte[] { 0, 0xaa, 0x30, 0xa5 };
            var other = new byte[] { 0, 0xaa, 0x0e, 0xa5 };
            var complete = new byte[65];
            Array.Copy(truncated, complete, truncated.Length);
            complete[5] = 0x0a;
            complete[9] = 57;

            var badOnly = ReceiveBatteryPackets(other, truncated);
            Require(badOnly.Length == 3 && Device.DecodeBattery(badOnly) == null,
                "A short matching battery frame was lost or treated as a usable reading.");
            Require(Device.DecodeBattery(ReceiveBatteryPackets(truncated, complete)) == 57,
                "A complete reply did not replace the earlier truncated packet.");
            try
            {
                ReceiveBatteryPackets(other);
                throw new InvalidOperationException("An unrelated packet counted as a battery response.");
            }
            catch (TimeoutException) { }
        }

        private static byte[] ReceiveBatteryPackets(params byte[][] packets)
        {
            int index = 0;
            return Device.ReadMatchingReply(0x30, 450, (buffer, remaining) =>
            {
                if (index == packets.Length) throw new TimeoutException();
                var packet = packets[index++];
                Array.Copy(packet, buffer, packet.Length);
                return packet.Length;
            }, keepTruncatedReply: true);
        }

        private static void BatteryIncreaseIsDisplayed()
        {
            var data = new byte[64];
            data[0] = 0xaa;
            data[1] = 0x0e;
            data[2] = 0xa5;
            data[4] = 0x2e;
            data[10] = 4;
            data[11] = 1;
            data[12] = 1;
            data[13] = 0x20;
            data[14] = 0x03;
            int percent = 60;
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => new FixtureDevice(() => { }, () => new Reading
                {
                    Path = "fixture",
                    Config = new MouseConfig(data),
                    Battery = percent,
                    BatteryStatus = BatteryReadStatus.Reported,
                    BatteryReadAt = DateTimeOffset.Now
                })))
            {
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(coordinator.BuildDeviceDto().battery == 60, "Initial battery value was changed.");
                percent = 62;
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var device = coordinator.BuildDeviceDto();
                Require(device.battery == 62 && device.batteryStatus == "Reported" && device.batteryReadAt != null,
                    "An increasing battery sample was suppressed or lost.");
            }
        }

        private static void DiagnosticReportRedactsPersonalData()
        {
            using (var coordinator = Coordinator(() => { }))
            {
                coordinator.AddDiagnostic("info", "backup", @"C:\Private\person.xml");
                coordinator.AddDiagnostic("warn", "battery", "private macro name");
                coordinator.AddDiagnostic("error", @"C:\Private\category", @"C:\Private\device");
                var report = coordinator.BuildDiagnosticReport();
                Require(report.Contains("X11PRO Console") && report.Contains("电量"),
                    "The report lost shareable event categories.");
                Require(!report.Contains(Disk.Folder) && !report.Contains("Private") && !report.Contains("private macro name"),
                    "Private paths or free-form messages escaped into the report.");
            }
        }

        private static MouseConfig FixtureConfig()
        {
            var data = new byte[64];
            data[0] = 0xaa;
            data[1] = 0x0e;
            data[2] = 0xa5;
            data[4] = 0x2e;
            data[10] = 4;
            data[11] = data[12] = 1;
            data[13] = 0x20;
            data[14] = 0x03;
            return new MouseConfig(data);
        }

        private static void BatteryFallbackIsBoundToTheReading()
        {
            const string receiver = @"\\?\hid#vid_a8a5&pid_2255&mi_02";
            const string wired = @"\\?\hid#vid_a8a4&pid_2255&mi_02";
            string path = receiver;
            int? battery = 0;
            var first = DateTimeOffset.UtcNow.AddMinutes(-1);
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (expected, selected) => new FixtureDevice(() => { }, () => new Reading
                {
                    Path = path,
                    Config = FixtureConfig(),
                    Battery = battery,
                    BatteryStatus = battery.HasValue ? BatteryReadStatus.Reported : BatteryReadStatus.Timeout,
                    BatteryReadAt = battery == 0 ? first : DateTimeOffset.UtcNow
                })))
            {
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                battery = null;
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var device = coordinator.BuildDeviceDto();
                Require(device.battery == null && device.previousBattery == 0 &&
                    device.previousBatteryAt == first.ToString("o"), "The last original sample did not survive a battery-only failure.");
                Require(coordinator.BuildDiagnosticReport().Contains("上次电量 0%"), "The last sample is missing from the report.");

                battery = 16;
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                device = coordinator.BuildDeviceDto();
                Require(device.battery == 16 && device.previousBattery == null, "Fresh samples did not replace the fallback.");

                path = wired;
                battery = null;
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(coordinator.BuildDeviceDto().previousBattery == null, "A historical sample leaked across interfaces.");

                battery = 50;
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                coordinator.OnPowerBroadcast(4);
                coordinator.OnPowerBroadcast(18);
                battery = null;
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(coordinator.BuildDeviceDto().previousBattery == null, "A pre-suspend sample was attributed to a new session.");
            }
        }

        private static void BatteryReplyPreservesEvidence()
        {
            var reading = new Reading();
            reading.RecordBatteryReply(new byte[] { 0xaa, 0x30, 0xa5 });
            Require(reading.BatteryStatus == BatteryReadStatus.InvalidReply && reading.BatteryReplyLength == 3 &&
                reading.BatteryRawByte9 == null, "A short reply supplied fabricated fields.");
            var report = new byte[64];
            report[0] = 0xaa;
            report[1] = 0x30;
            report[2] = 0xa5;
            report[4] = 0x0a;
            report[8] = 59;
            report[9] = 0x80;
            reading.RecordBatteryReply(report);
            Require(reading.Battery == 59 && reading.BatteryReplyLength == 64 &&
                reading.BatteryRawByte9 == 0x80, "Raw evidence was not retained beside a valid percentage.");
        }

        private static void InterfacePresenceDoesNotProveInput()
        {
            var interfaces = new[] { X11Connection.Receiver, X11Connection.Bluetooth };
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => { throw new ReceiverOfflineException(); },
                readInputInterfaces: () => interfaces))
            {
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var device = coordinator.BuildDeviceDto();
                Require(device.input.interfaces.SequenceEqual(new[] { "Receiver", "Bluetooth" }) &&
                    device.input.recentKind == null && !device.connected && device.connectionKind == "ReceiverOffline",
                    "Enumeration was presented as active input or parameter access.");
                coordinator.ObserveInput(new IntPtr(2), @"\\?\hid#{00001812-0000-1000-8000-00805f9b34fb}_dev_vid&012717_pid&32b0");
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                device = coordinator.BuildDeviceDto();
                Require(device.input.recentKind == "Bluetooth" && device.input.recentAt != null &&
                    !device.connected && !device.canWrite && device.connectionKind == "ReceiverOffline",
                    "Bluetooth input was promoted to hardware support or hid the receiver result.");
                coordinator.OnPowerBroadcast(4);
                Require(coordinator.BuildDeviceDto().input.recentKind == null, "A previous input was presented after suspend.");
            }
        }

        private static void SuspendedProbeWaitsForResume()
        {
            int probes = 0;
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => { probes++; throw new DeviceNotFoundException(); }))
            {
                coordinator.OnPowerBroadcast(4);
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(probes == 0, "A query started while Windows was suspended.");
                coordinator.OnPowerBroadcast(18);
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(probes == 1, "The probe did not recover after resume.");
            }
        }

        private static void BackgroundWindowDefersHardwareRead()
        {
            int starts = 0;
            using (var coordinator = new DriverCoordinator(new IntPtr(-1), true, (topic, payload) =>
            {
                var device = payload as DeviceReadingDto;
                if (device != null && device.busy) starts++;
            }, action => action(),
                connectDevice: (path, selected) => { throw new ReceiverOfflineException(); },
                readInputInterfaces: () => new[] { X11Connection.Receiver }))
            {
                coordinator.OnPowerBroadcast(18);
                coordinator.OnTimerTick(true);
                int automaticStarts = starts;
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(automaticStarts == 0, "A visible background window started a hardware query.");
                Require(starts == 1, "An explicit refresh did not start a hardware query.");
            }
        }

        private static void ForegroundLostDuringEnumerationDefersHardwareRead()
        {
            var host = new IntPtr(42);
            var foreground = host;
            bool switchDuringEnumeration = true;
            int hardwareStarts = 0;
            const string receiver = @"\\?\hid#vid_a8a5&pid_2255&mi_02";
            using (var completed = new ManualResetEventSlim())
            using (var coordinator = new DriverCoordinator(host, false, (topic, payload) =>
            {
                var device = payload as DeviceReadingDto;
                if (device != null && device.connected && !device.busy) completed.Set();
            }, action => action(),
                connectDevice: (path, selected) =>
                {
                    hardwareStarts++;
                    return new FixtureDevice(() => { }, () => new Reading { Path = receiver, Config = FixtureConfig() });
                }, readInputInterfaces: () =>
                {
                    if (switchDuringEnumeration) foreground = new IntPtr(43);
                    return new[] { X11Connection.Receiver };
                }, getForegroundWindow: () => foreground))
            {
                coordinator.OnPowerBroadcast(18);
                coordinator.RefreshDeviceAsync(true).GetAwaiter().GetResult();
                Require(hardwareStarts == 0 && coordinator.BuildDeviceDto().probe == null,
                    "The queued read opened the device after the Console lost foreground.");

                switchDuringEnumeration = false;
                foreground = host;
                coordinator.OnTimerTick(true);
                Require(completed.Wait(2000) && hardwareStarts == 1,
                    "The pending reconnect read was not retried in the foreground.");
            }
        }

        private static void RawMovementRetriesOnce()
        {
            using (var completed = new ManualResetEventSlim())
            {
                int probes = 0;
                var host = new IntPtr(42);
                var foreground = new IntPtr(43);
                using (var coordinator = new DriverCoordinator(host, true, (topic, payload) =>
                {
                    var device = payload as DeviceReadingDto;
                    if (device != null && !device.busy && probes == 2) completed.Set();
                }, action => action(),
                    connectDevice: (path, selected) => { probes++; throw new ReceiverOfflineException(); },
                    getForegroundWindow: () => foreground))
                {
                    var handle = new IntPtr(10);
                    coordinator.ObserveInput(handle, @"\\?\hid#vid_a8a5&pid_2255&mi_00");
                    coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                    coordinator.ObserveInputActivity(new IntPtr(11), Stopwatch.GetTimestamp(), true);
                    coordinator.OnTimerTick(true);
                    Require(probes == 1, "A different mouse started a recovery read.");
                    coordinator.ObserveInputActivity(handle, Stopwatch.GetTimestamp(), true);
                    foreground = host;
                    coordinator.OnTimerTick(false);
                    Require(probes == 1, "A tray window started a recovery read.");
                    coordinator.OnTimerTick(true);
                    Require(completed.Wait(2000) && probes == 2, "Receiver motion did not trigger a read in the foreground.");
                    coordinator.ObserveInputActivity(handle, Stopwatch.GetTimestamp(), true);
                    coordinator.OnTimerTick(true);
                    Require(probes == 2, "Continuous motion bypassed the recovery cooldown.");
                }
            }
        }

        private static void RemovalClearsEvidenceWithoutInputHook()
        {
            int? battery = 44;
            const string receiver = @"\\?\hid#vid_a8a5&pid_2255&mi_02";
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, false, null, action => action(),
                connectDevice: (path, selected) => new FixtureDevice(() => { }, () => new Reading
                {
                    Path = receiver,
                    Config = FixtureConfig(),
                    Battery = battery,
                    BatteryStatus = battery.HasValue ? BatteryReadStatus.Reported : BatteryReadStatus.Timeout,
                    BatteryReadAt = DateTimeOffset.UtcNow
                }), readInputInterfaces: () => new[] { X11Connection.Receiver }))
            {
                var handle = new IntPtr(10);
                coordinator.ObserveInput(handle, receiver);
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                coordinator.OnRawDeviceChange(new IntPtr(2), handle);
                var removed = coordinator.BuildDeviceDto();
                Require(!removed.connected && removed.input.interfaces == null && removed.input.recentKind == null,
                    "A stale connection or input was shown after removal without an input hook.");
                battery = null;
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(coordinator.BuildDeviceDto().previousBattery == null,
                    "Read failure after replug inherited a sample from before the unplug.");
            }
        }

        private static void SustainedInputRefreshesEvidence()
        {
            using (var coordinator = Coordinator(() => { }))
            {
                const string receiver = @"\\?\hid#vid_a8a5&pid_2255&mi_00";
                var handle = new IntPtr(10);
                coordinator.ObserveInput(handle, receiver);
                var first = coordinator.BuildDeviceDto().input.recentAt;
                var later = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 6L;
                coordinator.ObserveInputActivity(new IntPtr(11), later, false);
                Require(coordinator.BuildDeviceDto().input.recentAt == first, "A different mouse moved the timestamp.");
                coordinator.ObserveInputActivity(handle, Stopwatch.GetTimestamp(), false);
                Require(coordinator.BuildDeviceDto().input.recentAt == first, "Successive packets ignored the timestamp cooldown.");
                Thread.Sleep(25);
                coordinator.ObserveInputActivity(handle, later, false);
                Require(coordinator.BuildDeviceDto().input.recentAt != first, "The same handle did not update its input evidence.");
            }
        }

        private static void HotkeyStatusUsesNativeResult()
        {
            using (var coordinator = Coordinator(() => { }))
            {
                coordinator.SetHotkeyRegistration(false, 5);
                var failed = coordinator.BuildEngineDto();
                Require(!failed.hotkeyRegistered && failed.hotkeyError == 5 && !failed.hotkeyText.Contains("占用"),
                    "An unrelated Windows error was presented as a conflict.");
                coordinator.SetHotkeyRegistration(false, 1409);
                Require(coordinator.BuildEngineDto().hotkeyText.Contains("占用"), "Windows hotkey conflict was not identified.");
                coordinator.SetHotkeyRegistration(true, 0);
                Require(coordinator.BuildEngineDto().hotkeyRegistered, "Successful registration did not update the reported status.");
            }
        }

        private static DriverCoordinator Coordinator(Action query)
        {
            return new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => new FixtureDevice(query));
        }

        private static void Require(bool condition, string error)
        {
            if (!condition) throw new InvalidOperationException(error);
        }

        private sealed class FixtureDevice : IHardwareDevice
        {
            private readonly Action query;
            private readonly Func<Reading> read;
            internal FixtureDevice(Action query, Func<Reading> read = null)
            {
                this.query = query;
                this.read = read;
            }
            public Reading Read(bool battery = false, bool firmware = true) { return read == null ? new Reading() : read(); }
            public MouseConfig WriteAndVerify(MouseConfig target) { throw new NotSupportedException(); }
            public void CheckOnboardKeys() { query(); }
            public void Dispose() { }
        }
    }
}
