using System;
using System.Collections.Generic;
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
                ReceiverCapabilitiesStayBoundToEvidence, AdvancedFieldsPreserveDeviceBytes, OnboardReadRequiresRecognizedTable,
                ReceiverSnapshotsValidateFirmwareEvidence,
                BatteryTransportDistinguishesTruncation, BatteryIncreaseIsDisplayed, DeviceReadRecordsFailure,
                BatteryFallbackIsBoundToTheReading, BatteryReplyPreservesEvidence,
                InterfacePresenceDoesNotProveInput, BluetoothRefreshDoesNotProbeReceiver, BluetoothBootAndSwitch,
                BluetoothRepliesValidateIdentityAndBattery, BluetoothReadDiscardedAfterTransportChange,
                BluetoothBatteryLevelStatus, BluetoothPreferencesAndActivity, BluetoothLinkOnlyPreservesEvidence,
                BluetoothPathSurvivesWindowsPowerCycle, BluetoothPassiveIdleAvoidsGatt,
                BluetoothIdleRecoveryAndEvidence, IncidentTimeWindow,
                SuspendedProbeWaitsForResume, BackgroundWindowDefersHardwareRead,
                ForegroundLostDuringEnumerationDefersHardwareRead, RawMovementRetriesOnce,
                RemovalClearsEvidenceWithoutInputHook, SustainedInputRefreshesEvidence,
                DiagnosticReportRedactsPersonalData, HotkeyStatusUsesNativeResult, MacroImportKeepsCategoryAndSafeDefaults,
                MacroPackImportMergesAndPersists, MacroLibraryChecks.PreviewAndUndo, MacroLibraryChecks.FoldersAndSourceChanges
            };
            int failures = 0;
            foreach (var check in checks.Concat(LifecycleHistoryChecks.Cases))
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

        private static void MacroImportKeepsCategoryAndSafeDefaults()
        {
            var incoming = new Macro
            {
                Name = "包导入测试", Category = "CF", Mode = "按住执行",
                SideSwitchTakeover = true, SwitchDelayMs = 350, Lines = new[] { "按键 A" }
            };
            var imported = LegacyG502.PlanImport(new Macro[0], new[] { incoming }).Single();
            Require(imported.Category == "CF" && !imported.SideSwitchTakeover && imported.SwitchDelayMs == Macro.DefaultSwitchDelayMs,
                "Package import lost the source category or enabled legacy input takeover.");
        }

        private static void MacroPackImportMergesAndPersists()
        {
            string originalFolder = Disk.Folder;
            try
            {
                Disk.Folder = Path.Combine(originalFolder, "macro-pack-test");
                var original = Preferences.Defaults();
                original.Profiles[0].Bindings[0] = "复制";
                Disk.SaveSettings(original);

                var foreign = Preferences.Defaults();
                foreign.Macros.Clear();
                foreign.Macros.Add(new Macro { Name = "宏包样例", Category = "CF", Lines = new[] { "按键 A" } });
                foreign.Profiles[0].Bindings[0] = "宏包样例";
                Require(Disk.MacroPacks == Path.Combine(Disk.Folder, "宏包"),
                    "Macro pack files must honor the isolated settings folder.");
                string sourceFolder = Path.Combine(Disk.MacroPacks, "CF鼠标宏2");
                Disk.Save(Path.Combine(sourceFolder, "子目录", "样例.xml"), foreign);
                var preview = DriverCoordinator.PreviewMacroPack(MacroPackFiles.FindInFolder(sourceFolder), sourceFolder);
                Require(preview.packName == "CF鼠标宏2" && preview.rows.Length == 1 && preview.rows[0].macro != null,
                    "Native XML in a nested macro pack did not reach preview.");

                using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action()))
                {
                    coordinator.CommitLegacyImport(new[] { preview.rows[0].macro }, preview.packName);
                    coordinator.CommitLegacyImport(new[] { preview.rows[0].macro }, preview.packName);
                    var stored = Disk.Read<Preferences>(Disk.Config);
                    Require(stored.Macros.Count == 3 && stored.Macros[2].Pack == preview.packName &&
                        stored.Profiles[0].Bindings[0] == "复制",
                        "Import duplicated a macro, lost its pack or copied the source binding.");

                    var renamed = preview.rows[0].macro;
                    renamed.name = "修改后的宏";
                    coordinator.SaveMacro(renamed, "宏包样例");
                    stored = Disk.Read<Preferences>(Disk.Config);
                    Require(stored.Macros.Single(m => m.Name == renamed.name).Pack == preview.packName,
                        "Editing an imported macro lost its persisted group.");
                }
            }
            finally { Disk.Folder = originalFolder; }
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
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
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
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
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
                readInputInterfaces: () => interfaces, getForegroundWindow: () => IntPtr.Zero,
                readBluetooth: (paths, previous, readGatt, forceDiscovery, allowed) => System.Threading.Tasks.Task.FromResult(new BluetoothReading())))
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
                    !device.connected && !device.canWrite && device.connectionKind == "Bluetooth" &&
                    device.bluetooth.state == "Detected",
                    "Bluetooth input was promoted to a connected radio link or replaced by the receiver result.");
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

        private const string ReceiverConfigPath = @"\\?\hid#vid_a8a5&pid_2255&mi_02";
        private const string WiredConfigPath = @"\\?\hid#vid_a8a4&pid_2255&mi_02";
        private const string BluetoothInputPath = @"\\?\hid#{00001812-0000-1000-8000-00805f9b34fb}_dev_vid&012717_pid&32b0_rev&2410";

        private static void BluetoothRefreshDoesNotProbeReceiver()
        {
            int receiverCalls = 0;
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => { receiverCalls++; throw new ReceiverOfflineException(); },
                readInputInterfaces: () => new[] { X11Connection.Receiver, X11Connection.Bluetooth },
                getForegroundWindow: () => IntPtr.Zero))
            {
                coordinator.ObserveInput(new IntPtr(2), BluetoothInputPath);
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var device = coordinator.BuildDeviceDto();
                Require(receiverCalls == 0, "Refreshing Bluetooth sent a command to the still-present receiver.");
                Require(device.connectionKind == "Bluetooth" && !device.canWrite && device.dpis.Length == 0,
                    "Bluetooth refresh inherited receiver parameters or write authority.");
            }
        }

        private static BluetoothReading BluetoothFixture(string batteryStatus)
        {
            return new BluetoothReading
            {
                Path = BluetoothInputPath, Address = 1, Battery = 60, BatteryStatus = batteryStatus,
                GattAttempted = true, GattReadAt = DateTimeOffset.Now,
                BatteryReadAt = batteryStatus == "Reported" ? (DateTimeOffset?)DateTimeOffset.Now : null,
                Details = new BluetoothDetailsDto { state = "Connected", gattStatus = "Success", firmware = "6.1.2", software = "2.1.7" }
            };
        }

        private static void BluetoothBootAndSwitch()
        {
            int usbCalls = 0, bleCalls = 0;
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => { usbCalls++; return new FixtureDevice(() => { }, FixtureReceiver); },
                readInputInterfaces: () => new[] { X11Connection.Receiver, X11Connection.Bluetooth },
                getForegroundWindow: () => IntPtr.Zero, findBluetoothPaths: () => new[] { BluetoothInputPath },
                readBluetooth: (paths, previous, readGatt, forceDiscovery, allowed) =>
                {
                    Require(paths.SequenceEqual(new[] { BluetoothInputPath }) && allowed(), "BLE selection lost its exact input path.");
                    bleCalls++;
                    return System.Threading.Tasks.Task.FromResult(BluetoothFixture(bleCalls == 1 ? "WindowsCached" : "Reported"));
                }))
            {
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var bt = coordinator.BuildDeviceDto();
                Require(bt.connected && bt.connectionKind == "Bluetooth" && bt.firmware == "6.1.2" &&
                    bt.bluetooth.software == "2.1.7" && bt.battery == 60 && bt.batteryReadAt == null &&
                    bt.batteryStatus == "WindowsCached" && bt.hertz == 0 && !bt.canWrite && usbCalls == 0,
                    "Startup mixed the connected BLE endpoint with the receiver or treated the cache as a fresh reading.");
                Require(!coordinator.GetBatteryHistory().timelines.Any(item => item.mode == "Bluetooth"),
                    "A Windows cached value was written as device battery history.");
                coordinator.ObserveInput(new IntPtr(2), BluetoothInputPath);
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(coordinator.GetBatteryHistory().timelines.Any(item => item.mode == "Bluetooth" && item.current),
                    "A fresh BLE Battery Level reading did not reach its own history.");
                coordinator.ObserveInput(new IntPtr(1), ReceiverConfigPath);
                Require(!coordinator.BuildDeviceDto().connected && coordinator.BuildDeviceDto().battery == null,
                    "An older BLE value leaked during the switch to USB.");
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var usb = coordinator.BuildDeviceDto();
                Require(usb.connected && usb.connectionKind == "Receiver" && usb.bluetooth == null &&
                    usb.dpis.Length > 0 && usbCalls == 1 && bleCalls == 2 && usb.canWrite,
                    "The receiver lost its normal configuration route after BLE.");
                coordinator.ObserveInput(new IntPtr(2), BluetoothInputPath);
                var pending = coordinator.BuildDeviceDto();
                Require(!pending.connected && pending.probe == null && pending.dpis.Length == 0 && pending.hertz == 0 &&
                    pending.lastConfigSource == "Receiver" && pending.lastConfigAt != null && pending.lastReadAt == "—",
                    "Old receiver results became current readings during a switch.");
            }
        }

        private static void BluetoothRepliesValidateIdentityAndBattery()
        {
            ulong address;
            Require(Device.TryParseBluetoothParent(@"BTHLE\Dev_0123456789ab\4&0&1", out address) && address == 0x0123456789ab,
                "A legitimate Windows LE parent was rejected.");
            foreach (string other in new[] { @"BTHENUM\Dev_0123456789ab", @"BTHLE\Dev_0123456789ab0",
                @"BTHLE\Dev_0123456789ag", @"BTHLE\Dev_000000000000", @"HID\BTHLE\Dev_0123456789ab" })
                Require(!Device.TryParseBluetoothParent(other, out address), "A different Windows node was accepted as an LE parent.");
            Require(BluetoothReader.ParseBattery(new byte[] { 0 }) == 0 && BluetoothReader.ParseBattery(new byte[] { 100 }) == 100 &&
                BluetoothReader.ParseBattery(new byte[] { 101 }) == null && BluetoothReader.ParseBattery(new byte[] { 42, 0 }) == null &&
                BluetoothReader.ParseBattery(new byte[0]) == null, "A malformed BLE Battery Level was shown as a percentage.");
            var link = BluetoothLinkSnapshot.FromParameters(6, 32, 200);
            Require(link.intervalMs == 7.5 && link.latencyEvents == 32 && link.supervisionTimeoutMs == 2000 &&
                BluetoothLinkSnapshot.FromParameters(0, 0, 0) == null &&
                BluetoothLinkSnapshot.FromParameters(6, 500, 200) == null,
                "Unsupported or disconnected link parameters were shown as valid.");
        }

        private static void BluetoothBatteryLevelStatus()
        {
            Require(BluetoothReader.ParseBatteryLevelStatus(new byte[] { 2, 1, 0, 0 }) == 0 &&
                BluetoothReader.ParseBatteryLevelStatus(new byte[] { 7, 1, 0, 92, 0, 100, 1 }) == 100 &&
                BluetoothReader.ParseBatteryLevelStatus(new byte[] { 3, 1, 0, 12, 34, 57 }) == 57,
                "BAS 1.1 percentage field offset was incorrect.");
            foreach (var invalid in new byte[][] { null, new byte[0], new byte[] { 0, 1, 0, 52 },
                new byte[] { 2, 0, 0, 70 }, new byte[] { 2, 1, 0, 101 }, new byte[] { 3, 1, 0, 50, 0 },
                new byte[] { 6, 1, 0, 95 }, new byte[] { 10, 1, 0, 52 }, new byte[] { 2, 1, 0, 32, 34 } })
                Require(BluetoothReader.ParseBatteryLevelStatus(invalid) == null, "Malformed or absent battery was displayed.");
        }

        private static void BluetoothPreferencesAndActivity()
        {
            var actual = BluetoothReader.ParsePreferences(new byte[] { 8, 0, 10, 0, 0, 0, 0x90, 1 });
            Require(actual != null && actual.minMs == 10 && actual.maxMs == 12.5 && actual.latencyEvents == 0 &&
                actual.supervisionTimeoutMs == 4000, "X11 2A04 units changed.");
            Require(BluetoothReader.ParsePreferences(new byte[7]) == null &&
                BluetoothReader.ParsePreferences(new byte[] { 10, 0, 8, 0, 0, 0, 100, 0 }) == null &&
                BluetoothReader.ParsePreferences(new byte[] { 8, 0, 10, 0, 32, 0, 10, 0 }) == null &&
                BluetoothReader.ParsePreferences(new byte[] { 8, 0, 255, 255, 0, 0, 100, 0 }) == null,
                "Invalid or unspecified preferences became measured link parameters.");
            Require(!DriverCoordinator.HasPhysicalActivity(false, 0, false) && DriverCoordinator.HasPhysicalActivity(true, 0, false) &&
                DriverCoordinator.HasPhysicalActivity(false, 1, false) && DriverCoordinator.HasPhysicalActivity(false, 0, true),
                "Empty reports or wheel activity changed source detection.");
        }

        private static void BluetoothLinkOnlyPreservesEvidence()
        {
            var old = BluetoothFixture("Reported");
            old.Details.hid = new[] { new BluetoothHidCollection { page = 1, usage = 2, inputBytes = 9 } };
            old.Details.batteryCharacteristic = "2BED";
            old.Details.services = new[] { "0000180f-0000-1000-8000-00805f9b34fb" };
            var peek = new BluetoothReading();
            BluetoothReader.CopyPreviousReading(old, peek, true, true);
            Require(!peek.GattAttempted && peek.GattReadAt == old.GattReadAt && peek.BatteryReadAt == old.BatteryReadAt &&
                peek.Battery == 60 && peek.BatteryStatus == "Reported" && peek.Details.batteryCharacteristic == "2BED" &&
                peek.Details.hid[0].inputBytes == 9, "Link-only refresh changed an observation time or its source.");
            var next = new BluetoothReading();
            BluetoothReader.CopyPreviousReading(old, next, false, false);
            Require(next.Battery == null && next.GattReadAt == null && next.Details.hid == null && next.PreviousBattery == 60,
                "A new discovery inherited old device fields.");
            old.BatteryReadAt = DateTimeOffset.Now.AddSeconds(-61);
            var idle = new BluetoothReading();
            BluetoothReader.CopyPreviousReading(old, idle, true, true);
            Require(idle.Battery == null && idle.PreviousBattery == 60 && idle.BatteryReadAt == null,
                "An expired sample became a current reading.");
        }

        private static void BluetoothReadDiscardedAfterTransportChange()
        {
            using (var entered = new System.Threading.ManualResetEventSlim())
            {
                var release = new System.Threading.Tasks.TaskCompletionSource<BluetoothReading>();
                Func<bool> guard = null;
                using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                    connectDevice: (path, selected) => { throw new DeviceNotFoundException(); },
                    readInputInterfaces: () => new[] { X11Connection.Receiver, X11Connection.Bluetooth },
                    getForegroundWindow: () => IntPtr.Zero,
                    readBluetooth: (paths, previous, readGatt, forceDiscovery, allowed) => { guard = allowed; entered.Set(); return release.Task; }))
                {
                    coordinator.ObserveInput(new IntPtr(2), BluetoothInputPath);
                    var refresh = coordinator.RefreshDeviceAsync();
                    var started = entered.Wait(2000);
                    coordinator.ObserveInput(new IntPtr(1), ReceiverConfigPath);
                    release.SetResult(BluetoothFixture("Reported"));
                    refresh.GetAwaiter().GetResult();
                    Require(started && !guard() && coordinator.BuildDeviceDto().bluetooth == null &&
                        coordinator.BuildDeviceDto().battery == null && coordinator.GetProbeHistory().Last().result == "Interrupted",
                        "A late GATT response resurfaced after the input switched to the receiver.");
                }
            }
        }

        private static void BluetoothPathSurvivesWindowsPowerCycle()
        {
            int receiverCalls = 0, bluetoothCalls = 0;
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => { receiverCalls++; throw new ReceiverOfflineException(); },
                readInputInterfaces: () => new[] { X11Connection.Receiver },
                getForegroundWindow: () => IntPtr.Zero, findBluetoothPaths: () => new string[0],
                readBluetooth: (paths, previous, readGatt, forceDiscovery, allowed) =>
                {
                    Require(paths.SequenceEqual(new[] { BluetoothInputPath }), "Windows wake lost the last verified BLE endpoint.");
                    bluetoothCalls++;
                    Require(bluetoothCalls != 2 || (!readGatt && previous.Address == 1),
                        "Windows resume queued GATT without new input or lost verified PnP identity.");
                    return System.Threading.Tasks.Task.FromResult(bluetoothCalls != 2 ? BluetoothFixture("Reported") :
                        new BluetoothReading { Path = BluetoothInputPath, Address = 1,
                            Details = new BluetoothDetailsDto { state = "Paired", gattStatus = "NotRead" } });
                }))
            {
                coordinator.ObserveInput(new IntPtr(2), BluetoothInputPath);
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                coordinator.OnPowerBroadcast(4);
                Require(!coordinator.BuildDeviceDto().connected && coordinator.BuildDeviceDto().battery == null,
                    "A report from before Windows suspend remained visible.");
                coordinator.OnPowerBroadcast(18);
                coordinator.RefreshDeviceAsync(true).GetAwaiter().GetResult();
                var waiting = coordinator.BuildDeviceDto();
                Require(receiverCalls == 0 && bluetoothCalls == 2 && waiting.connectionKind == "Bluetooth" &&
                    !waiting.connected && waiting.bluetooth.state == "Paired" && !waiting.canWrite && waiting.battery == null,
                    "Waking Windows polled the receiver before rechecking the last paired Bluetooth endpoint.");
                Require(waiting.bluetooth.disconnectedAt != null && waiting.bluetooth.connectedSince == null,
                    "The runtime did not distinguish an observed link break from the Windows resume event.");
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var restored = coordinator.BuildDeviceDto();
                Require(restored.connected && restored.bluetooth.reconnectedAt != null && restored.bluetooth.connectedSince != null &&
                    receiverCalls == 0 && bluetoothCalls == 3, "An observed BLE reconnection did not renew link state.");
            }
        }

        private static void BluetoothPassiveIdleAvoidsGatt()
        {
            var modes = new List<bool>();
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => { throw new DeviceNotFoundException(); },
                readInputInterfaces: () => new[] { X11Connection.Bluetooth }, getForegroundWindow: () => IntPtr.Zero,
                findBluetoothPaths: () => new[] { BluetoothInputPath },
                readBluetooth: (paths, previous, readGatt, forceDiscovery, allowed) =>
                {
                    modes.Add(readGatt);
                    var result = BluetoothFixture("NotExposed");
                    result.GattAttempted = readGatt;
                    result.Details.gattStatus = readGatt ? "Success" : "NotRead";
                    return System.Threading.Tasks.Task.FromResult(result);
                }))
            {
                coordinator.RefreshDeviceAsync(true).GetAwaiter().GetResult();
                coordinator.ObserveInput(new IntPtr(2), BluetoothInputPath);
                coordinator.RefreshDeviceAsync(true).GetAwaiter().GetResult();
                coordinator.RefreshDeviceAsync(true).GetAwaiter().GetResult();
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(modes.SequenceEqual(new[] { false, true, false, true }),
                    "Idle BLE work must stay link-only and recent input must throttle automatic radio reads.");
            }
        }

        private static void BluetoothIdleRecoveryAndEvidence()
        {
            var absent = BluetoothFixture("NotExposed");
            absent.Battery = null;
            Require(BluetoothReader.ShouldVerifyBattery(true, absent) && !BluetoothReader.ShouldVerifyBattery(false, absent),
                "Battery service verification must be requested.");
            absent.Details.gattStatus = "Timeout";
            Require(!BluetoothReader.ShouldVerifyBattery(true, absent), "Timeout was misclassified as a missing service.");
            var modes = new List<bool>();
            using (var host = new DriverCoordinator(IntPtr.Zero, true, null, a => a(),
                connectDevice: (path, selected) => { throw new DeviceNotFoundException(); },
                readInputInterfaces: () => new[] { X11Connection.Bluetooth }, getForegroundWindow: () => IntPtr.Zero,
                readBluetooth: (paths, previous, readGatt, force, allowed) =>
                {
                    modes.Add(force && readGatt);
                    var result = BluetoothFixture("NotExposed");
                    result.Battery = null;
                    result.GattAttempted = readGatt;
                    result.Details.batteryProbe = "180F · 0 个实例";
                    return System.Threading.Tasks.Task.FromResult(result);
                }))
            {
                var id = new IntPtr(2);
                host.ObserveInput(id, BluetoothInputPath);
                long time = Stopwatch.GetTimestamp();
                host.ObserveInputActivity(id, time - Stopwatch.Frequency * 35L, true);
                host.ObserveInputActivity(id, time, true);
                host.RefreshDeviceAsync(true).GetAwaiter().GetResult();
                host.RefreshDeviceAsync(true).GetAwaiter().GetResult();
                var dto = host.BuildDeviceDto();
                Require(modes.SequenceEqual(new[] { true, false }) && dto.bluetooth.inputResumedAt != null &&
                    dto.bluetooth.batteryProbe.Contains("180F") && dto.battery == null && !dto.canWrite, "Idle recheck was lost or repeated.");
                host.GetIncident(true);
                host.OnPowerBroadcast(4);
                host.OnPowerBroadcast(18);
                var lines = String.Join(" ", MacroLibraryChecks.Field<string[]>(host.GetIncident(false), "lines"));
                Require(lines.Contains("空闲") && lines.Contains("Windows 恢复") && lines.Contains("180F") &&
                    !lines.Contains("2717") && !lines.Contains(BluetoothInputPath), "Missing or unredacted incident.");
            }
        }

        private static void IncidentTimeWindow()
        {
            var history = new IncidentWindow();
            history.Add(0, "过早");
            history.Add(1001, "切换");
            history.Mark(61000, "标记");
            history.Add(76000, "恢复");
            history.Add(76001, "过晚");
            string report = history.Report(77000);
            Require(!report.Contains("过早") && !report.Contains("过晚") && report.Contains("切换") &&
                report.Contains("恢复") && history.Lines().Length == 3, "Incident event bounds are incorrect.");
            for (int i = 0; i < 500; i++) history.Add(77000 + i, "活动");
            history.Mark(78000, "标记");
            Require(history.Lines().Length <= 193, "Incident history exceeded its bound.");
        }

        private static Reading FixtureReceiver()
        {
            return new Reading { Path = ReceiverConfigPath, Config = FixtureConfig(), Firmware = "2.1.7",
                VersionPrefixHash = Reading.VerifiedVersionPrefix };
        }

        private static void ReceiverCapabilitiesStayBoundToEvidence()
        {
            var sample = FixtureReceiver();
            Require(sample.VerifiedReceiver && Device.InputConnection(BluetoothInputPath) == X11Connection.Bluetooth,
                "The verified receiver or known Bluetooth HID identity was lost.");
            foreach (string other in new[] { WiredConfigPath, BluetoothInputPath, ReceiverConfigPath + "0",
                ReceiverConfigPath.Replace("pid_2255", "pid_22550"), ReceiverConfigPath.Replace("mi_02", "mi_00"),
                "prefix" + ReceiverConfigPath, null })
            {
                sample.Path = other;
                Require(!sample.VerifiedReceiver, "Another interface inherited receiver permissions.");
            }
            sample = FixtureReceiver();
            sample.Firmware = "2.1.8";
            Require(!sample.VerifiedReceiver, "An unverified firmware inherited write permissions.");
            sample.Firmware = "2.1.7";
            sample.VersionPrefixHash = "different YJX build";
            int calls = 0;
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (expected, selected) => new FixtureDevice(() => calls++, () => sample),
                readInputInterfaces: () => new X11Connection[0]))
            {
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(!coordinator.BuildDeviceDto().canWrite && !coordinator.BuildDeviceDto().canCheckOnboard,
                    "A matching three-digit version overrode a different reply prefix.");
                try { coordinator.CheckOnboardAsync().GetAwaiter().GetResult(); }
                catch (InvalidOperationException) { }
                Require(calls == 0, "The onboard query was sent to an unqualified receiver.");
                sample = FixtureReceiver();
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(coordinator.BuildDeviceDto().canWrite, "Known receiver lost parameter editing.");
                coordinator.CheckOnboardAsync().GetAwaiter().GetResult();
                Require(coordinator.BuildDeviceDto().onboardSlots.Length == 8 && calls == 1, "Raw onboard slots were not exposed after a successful query.");
                coordinator.ObserveInput(new IntPtr(2), BluetoothInputPath);
                coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                Require(!coordinator.BuildDeviceDto().canWrite && !coordinator.BuildDeviceDto().canCheckOnboard &&
                    coordinator.BuildDeviceDto().onboardSlots == null, "Bluetooth input reused a still-present receiver's authority.");
            }
        }

        private static void AdvancedFieldsPreserveDeviceBytes()
        {
            const string archived = "qg6l0C4BAQAAAgQGAyADTATcBYAMiBPgLgAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAP8BCv//AAAAAAAAAAAAAA==";
            var config = new MouseConfig(Convert.FromBase64String(archived));
            var fields = config.ReportedFields();
            Require(config.Count == 6 && config.Hertz == 1000 && config.Dpi(config.Active) == 1500 &&
                fields.lightMode == 2 && fields.lod == 255 && fields.sensorFlags == 1 && fields.keyResponse == 10 &&
                fields.sleep == 255 && fields.highSpeed == 255, "The archived device read acquired invented values.");
            var write = config.WithDpi(config.Active, 1600).ToWrite();
            Require(write[50] == 0xff && write[53] == 0xff && write[54] == 0xff, "A normal DPI edit altered opaque settings.");
        }

        private static void OnboardReadRequiresRecognizedTable()
        {
            var report = new byte[64];
            report[0] = 0xaa; report[1] = 8; report[2] = 0xa5; report[4] = 0x20;
            for (int slot = 0; slot < 8; slot++) report[8 + 4 * slot] = 0x20;
            Require(Device.DecodeOnboardKeys(report).Length == 32, "A complete recognized table was lost.");
            foreach (byte[] invalid in new[] { null, report.Take(40).ToArray(), (byte[])report.Clone(), (byte[])report.Clone() })
            {
                if (invalid != null && invalid.Length == 64)
                {
                    if (report[8] == 0x20) for (int i = 8; i < 40; i++) invalid[i] = 0xff;
                    else invalid[8] = 0x77;
                    report[8] = 0;
                }
                bool refused = false;
                try { Device.DecodeOnboardKeys(invalid); } catch (IOException) { refused = true; }
                Require(refused, "A malformed, erased or unknown table was accepted.");
            }
        }

        private static void ReceiverSnapshotsValidateFirmwareEvidence()
        {
            string previous = Disk.Folder;
            try
            {
                Disk.Folder = Path.Combine(previous, "receiver-snapshot");
                Directory.CreateDirectory(Disk.Folder);
                var actual = FixtureReceiver();
                var backup = new Backup { Path = actual.Path, Firmware = actual.Firmware, Original = actual.Config.Encoded,
                    Target = actual.Config.WithDpi(0, 1600).Encoded };
                Disk.Save(Disk.PendingSnapshot, backup);
                actual.VersionPrefixHash = "different YJX build";
                Require(DeviceRecovery.Reconcile(actual) == PendingWrite.Uncertain && File.Exists(Disk.PendingSnapshot),
                    "A different receiver resolved a legacy pending change.");
                actual = FixtureReceiver();
                Require(DeviceRecovery.Reconcile(actual) == PendingWrite.Original, "Known hardware could not recover its legacy snapshot.");
                backup.VersionPrefixHash = "different YJX build";
                Disk.Save(Disk.PendingSnapshot, backup);
                Require(DeviceRecovery.Reconcile(actual) == PendingWrite.Uncertain, "A mismatched tagged snapshot was accepted.");
            }
            finally { Disk.Folder = previous; }
        }

        private static DriverCoordinator Coordinator(Action query)
        {
            return new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => new FixtureDevice(query), readInputInterfaces: () => new X11Connection[0]);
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
            public Reading Read(bool battery = false, bool firmware = true, Func<bool> continueReading = null)
            {
                return read == null ? FixtureReceiver() : read();
            }
            public MouseConfig WriteAndVerify(MouseConfig target) { throw new NotSupportedException(); }
            public byte[] CheckOnboardKeys(Func<bool> continueReading)
            {
                query();
                return Enumerable.Range(0, 8).SelectMany(i => new byte[] { 0x20, (byte)(i + 1), 0, 0 }).ToArray();
            }
            public void Dispose() { }
        }
    }
}
