using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace X11App
{
    internal sealed class BluetoothReading
    {
        internal string Path;
        internal ulong Address;
        internal int? Battery;
        internal DateTimeOffset? BatteryReadAt;
        internal int? PreviousBattery;
        internal DateTimeOffset? PreviousBatteryAt, GattReadAt;
        internal bool GattAttempted;
        internal string BatteryStatus = "NotRead";
        internal BluetoothDetailsDto Details = new BluetoothDetailsDto { state = "Detected", gattStatus = "NotRead" };
        internal bool Connected { get { return Details.state == "Connected"; } }
    }

    internal static class BluetoothReader
    {
        internal static async Task<BluetoothReading> ReadAsync(string[] paths, BluetoothReading previous, bool readGatt,
            bool forceDiscovery, Func<bool> allowed)
        {
            var endpoints = new Dictionary<ulong, BluetoothReading>();
            foreach (string path in paths)
            {
                if (!allowed()) throw new OperationCanceledException();
                ulong address;
                int? windowsBattery;
                if (!Device.TryResolveBluetooth(path, out address, out windowsBattery))
                {
                    // A known paired LE endpoint can lose its Raw Input interface while disconnected.
                    if (previous == null || previous.Address == 0 ||
                        !String.Equals(path, previous.Path, StringComparison.OrdinalIgnoreCase)) continue;
                    address = previous.Address;
                }
                endpoints[address] = new BluetoothReading { Path = path, Address = address, Battery = windowsBattery };
            }
            if (endpoints.Count != 1)
            {
                return new BluetoothReading { Details = new BluetoothDetailsDto
                {
                    state = endpoints.Count == 0 ? "Detected" : "Ambiguous", gattStatus = "NotRead"
                } };
            }

            var reading = endpoints.Values.First();
            int? cachedBattery = reading.Battery;
            reading.Battery = null;
            var deadline = new ReadDeadline(allowed);
            try
            {
                using (var device = await deadline.Run(() => BluetoothLEDevice.FromBluetoothAddressAsync(reading.Address)).ConfigureAwait(false))
                {
                    if (device == null || !device.DeviceInformation.Pairing.IsPaired) return reading;
                    reading.Details.state = "Paired";
                    if (device.ConnectionStatus != BluetoothConnectionStatus.Connected) return reading;

                    reading.Details.state = "Connected";
                    reading.Details.link = BluetoothLinkSnapshot.Read(device);
                    deadline.IsConnected = () => device.ConnectionStatus == BluetoothConnectionStatus.Connected;
                    bool sameLink = previous != null && previous.Connected && previous.Address == reading.Address;
                    bool discover = forceDiscovery || !sameLink || previous.Details.gattStatus != "Success";
                    if (sameLink) CopyPreviousReading(previous, reading, !forceDiscovery, !readGatt);
                    try
                    {
                        if (readGatt && (discover || HasBatteryService(reading)))
                        {
                            reading.GattAttempted = true;
                            reading.GattReadAt = DateTimeOffset.Now;
                            if (discover)
                            {
                                reading.Details.hid = Device.BluetoothCollections(reading.Address);
                                await DiscoverAsync(device, reading, deadline).ConfigureAwait(false);
                                if (ShouldVerifyBattery(forceDiscovery, reading))
                                    await ReadBatteryOnlyAsync(device, reading, deadline, true).ConfigureAwait(false);
                            }
                            else await ReadBatteryOnlyAsync(device, reading, deadline).ConfigureAwait(false);
                        }
                    }
                    catch (LinkDisconnectedException) { return Paired(reading); }
                    catch (TimeoutException)
                    {
                        reading.Details.gattStatus = "Timeout";
                        reading.BatteryStatus = "Timeout";
                    }
                    catch (COMException)
                    {
                        reading.Details.gattStatus = "Unavailable";
                        reading.BatteryStatus = "Unavailable";
                    }
                    catch (UnauthorizedAccessException)
                    {
                        reading.Details.gattStatus = "AccessDenied";
                        reading.BatteryStatus = "Unavailable";
                    }

                    if (device.ConnectionStatus != BluetoothConnectionStatus.Connected) return Paired(reading);
                    // An optional information read may time out after an independent, valid battery read.
                    if (reading.BatteryReadAt.HasValue) reading.BatteryStatus = "Reported";
                    if (!reading.Battery.HasValue && cachedBattery.HasValue)
                    {
                        reading.Battery = cachedBattery;
                        reading.BatteryStatus = "WindowsCached";
                    }
                    return reading;
                }
            }
            catch (TimeoutException) { reading.Details.gattStatus = "Timeout"; }
            catch (COMException) { reading.Details.gattStatus = "Unavailable"; }
            catch (UnauthorizedAccessException) { reading.Details.gattStatus = "AccessDenied"; }
            return reading;
        }

        private static BluetoothReading Paired(BluetoothReading reading)
        {
            return new BluetoothReading { Path = reading.Path, Address = reading.Address,
                Details = new BluetoothDetailsDto { state = "Paired", gattStatus = "NotRead" } };
        }

        private static bool HasBatteryService(BluetoothReading reading)
        {
            return reading.Details.services.Contains(GattServiceUuids.Battery.ToString(), StringComparer.OrdinalIgnoreCase);
        }

        internal static void CopyPreviousReading(BluetoothReading previous, BluetoothReading reading, bool retainDeviceInfo, bool linkOnly)
        {
            reading.PreviousBattery = previous.BatteryReadAt.HasValue ? previous.Battery : previous.PreviousBattery;
            reading.PreviousBatteryAt = previous.BatteryReadAt ?? previous.PreviousBatteryAt;
            if (!retainDeviceInfo) return;
            reading.GattReadAt = previous.GattReadAt;
            reading.Details.gattStatus = previous.Details.gattStatus;
            reading.Details.services = previous.Details.services;
            reading.Details.batteryProbe = previous.Details.batteryProbe;
            reading.Details.hid = previous.Details.hid;
            reading.Details.preferred = previous.Details.preferred;
            if (linkOnly && previous.BatteryStatus == "Reported" && previous.BatteryReadAt.HasValue &&
                previous.BatteryReadAt.Value >= DateTimeOffset.Now.AddSeconds(-60))
            {
                reading.BatteryStatus = "Reported";
                reading.Battery = previous.Battery;
                reading.BatteryReadAt = previous.BatteryReadAt;
                reading.Details.batteryCharacteristic = previous.Details.batteryCharacteristic;
            }
            reading.Details.firmware = previous.Details.firmware;
            reading.Details.software = previous.Details.software;
            reading.Details.hardware = previous.Details.hardware;
            reading.Details.model = previous.Details.model;
            reading.Details.manufacturer = previous.Details.manufacturer;
            if (previous.Details.gattStatus == "Success" && !HasBatteryService(reading)) reading.BatteryStatus = "NotExposed";
        }

        private static async Task DiscoverAsync(BluetoothLEDevice device, BluetoothReading reading, ReadDeadline deadline)
        {
            var result = await deadline.Run(() => device.GetGattServicesAsync(BluetoothCacheMode.Uncached)).ConfigureAwait(false);
            reading.Details.gattStatus = result.Status.ToString();
            reading.BatteryStatus = "Unavailable";
            if (result.Status != GattCommunicationStatus.Success) return;

            var services = result.Services;
            try
            {
                reading.Details.services = services.Select(service => service.Uuid.ToString()).Distinct().OrderBy(id => id).ToArray();
                await ReadBatteryAsync(services, reading, deadline).ConfigureAwait(false);
                await ReadPreferencesAsync(services, reading, deadline).ConfigureAwait(false);
                var dis = UniqueService(services, GattServiceUuids.DeviceInformation);
                if (dis == null) return;
                var resultChars = await deadline.Run(() => dis.GetCharacteristicsAsync(BluetoothCacheMode.Cached)).ConfigureAwait(false);
                if (resultChars.Status != GattCommunicationStatus.Success) return;
                var chars = resultChars.Characteristics;
                reading.Details.firmware = await ReadTextAsync(chars, GattCharacteristicUuids.FirmwareRevisionString, deadline).ConfigureAwait(false);
                reading.Details.software = await ReadTextAsync(chars, GattCharacteristicUuids.SoftwareRevisionString, deadline).ConfigureAwait(false);
                reading.Details.hardware = await ReadTextAsync(chars, GattCharacteristicUuids.HardwareRevisionString, deadline).ConfigureAwait(false);
                reading.Details.model = await ReadTextAsync(chars, GattCharacteristicUuids.ModelNumberString, deadline).ConfigureAwait(false);
                reading.Details.manufacturer = await ReadTextAsync(chars, GattCharacteristicUuids.ManufacturerNameString, deadline).ConfigureAwait(false);
            }
            finally { foreach (var service in services) service.Dispose(); }
        }

        private static readonly Guid Gap = new Guid("00001800-0000-1000-8000-00805f9b34fb");
        private static readonly Guid Preferences = new Guid("00002a04-0000-1000-8000-00805f9b34fb");
        private static readonly Guid BatteryLevelStatus = new Guid("00002bed-0000-1000-8000-00805f9b34fb");

        private static async Task ReadPreferencesAsync(IEnumerable<GattDeviceService> services, BluetoothReading reading, ReadDeadline deadline)
        {
            var gap = UniqueService(services, Gap);
            if (gap == null) return;
            try
            {
                var chars = await deadline.Run(() => gap.GetCharacteristicsForUuidAsync(Preferences, BluetoothCacheMode.Cached)).ConfigureAwait(false);
                if (chars.Status != GattCommunicationStatus.Success) return;
                var ch = Readable(chars.Characteristics, Preferences);
                if (ch != null) reading.Details.preferred = ParsePreferences(await ReadBytesAsync(ch, 8, deadline).ConfigureAwait(false));
            }
            catch (UnauthorizedAccessException) { } // GAP access is optional and independent from DIS and BAS.
            catch (COMException) { }
        }

        // GAP 2A04 describes the peripheral's preferred link, never its HID report rate.
        internal static BluetoothPreferencesDto ParsePreferences(byte[] data)
        {
            if (data == null || data.Length != 8) return null;
            int min = data[0] | data[1] << 8, max = data[2] | data[3] << 8;
            int latency = data[4] | data[5] << 8, timeout = data[6] | data[7] << 8;
            if (min < 6 || max < min || max > 3200 || latency > 499 || timeout < 10 || timeout > 3200 ||
                timeout * 4 <= max * (latency + 1)) return null;
            return new BluetoothPreferencesDto { minMs = min * 1.25, maxMs = max * 1.25,
                latencyEvents = latency, supervisionTimeoutMs = timeout * 10 };
        }

        internal static bool ShouldVerifyBattery(bool requested, BluetoothReading reading)
        {
            return requested && reading.Connected && reading.Details.gattStatus == "Success" &&
                reading.BatteryStatus == "NotExposed" && !HasBatteryService(reading);
        }

        private static async Task ReadBatteryOnlyAsync(BluetoothLEDevice device, BluetoothReading reading, ReadDeadline deadline, bool verify = false)
        {
            var result = await deadline.Run(() => device.GetGattServicesForUuidAsync(
                GattServiceUuids.Battery, verify ? BluetoothCacheMode.Uncached : BluetoothCacheMode.Cached)).ConfigureAwait(false);
            reading.Details.batteryProbe = (verify ? "单独复核" : "缓存服务") + " 180F · " + result.Status;
            if (result.Status != GattCommunicationStatus.Success)
            {
                reading.BatteryStatus = "Unavailable";
                return;
            }
            try
            {
                if (verify && result.Services.Any(s => s.Uuid == GattServiceUuids.Battery))
                    reading.Details.services = reading.Details.services.Concat(new[] { GattServiceUuids.Battery.ToString() }).Distinct().ToArray();
                await ReadBatteryAsync(result.Services, reading, deadline, verify).ConfigureAwait(false);
            }
            finally { foreach (var service in result.Services) service.Dispose(); }
        }

        private static GattDeviceService UniqueService(IEnumerable<GattDeviceService> services, Guid uuid)
        {
            var matches = services.Where(service => service.Uuid == uuid).Take(2).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        private static async Task ReadBatteryAsync(IEnumerable<GattDeviceService> services, BluetoothReading reading, ReadDeadline deadline, bool verify = false)
        {
            reading.Details.batteryProbe = (verify ? "单独复核" : "服务枚举") + " 180F · " +
                services.Count(service => service.Uuid == GattServiceUuids.Battery) + " 个实例";
            var batteryService = UniqueService(services, GattServiceUuids.Battery);
            if (batteryService == null)
            {
                reading.BatteryStatus = services.Any(service => service.Uuid == GattServiceUuids.Battery) ? "NotReadable" : "NotExposed";
                return;
            }
            var result = await deadline.Run(() => batteryService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached)).ConfigureAwait(false);
            if (result.Status != GattCommunicationStatus.Success)
            {
                reading.Details.batteryProbe += " · " + result.Status;
                reading.BatteryStatus = "Unavailable";
                return;
            }
            var level = Readable(result.Characteristics, GattCharacteristicUuids.BatteryLevel);
            var status = Readable(result.Characteristics, BatteryLevelStatus);
            if (level != null)
            {
                reading.Details.batteryProbe += " · 2A19";
                reading.Battery = ParseBattery(await ReadBytesAsync(level, 1, deadline).ConfigureAwait(false));
                if (reading.Battery.HasValue) reading.Details.batteryCharacteristic = "2A19";
            }
            if (!reading.Battery.HasValue && status != null)
            {
                reading.Details.batteryProbe += " · 2BED";
                reading.Battery = ParseBatteryLevelStatus(await ReadBytesAsync(status, 7, deadline).ConfigureAwait(false));
                if (reading.Battery.HasValue) reading.Details.batteryCharacteristic = "2BED";
            }
            reading.Details.batteryProbe += reading.Battery.HasValue ? " · 有效" : " · 无有效百分比";
            reading.BatteryStatus = reading.Battery.HasValue ? "Reported" :
                level == null && status == null ? "NotReadable" : "Unavailable";
            if (reading.Battery.HasValue) reading.BatteryReadAt = DateTimeOffset.Now;
        }

        // BAS 1.1: flags, LE16 power state, optional LE16 identifier, level, optional status.
        internal static int? ParseBatteryLevelStatus(byte[] value)
        {
            if (value == null || value.Length < 4 || (value[0] & 0xfa) != 2 || (value[1] & 1) == 0) return null;
            int index = (value[0] & 1) == 0 ? 3 : 5;
            int length = index + 1 + ((value[0] & 4) == 0 ? 0 : 1);
            return value.Length == length && value[index] <= 100 ? (int?)value[index] : null;
        }

        internal static int? ParseBattery(byte[] value)
        {
            return value != null && value.Length == 1 && value[0] <= 100 ? (int?)value[0] : null;
        }

        private static GattCharacteristic Readable(IEnumerable<GattCharacteristic> chars, Guid id)
        {
            var matches = chars.Where(ch => ch.Uuid == id).Take(2).ToArray();
            return matches.Length == 1 && (matches[0].CharacteristicProperties & GattCharacteristicProperties.Read) != 0
                ? matches[0] : null;
        }

        private static async Task<string> ReadTextAsync(IEnumerable<GattCharacteristic> chars, Guid id, ReadDeadline deadline)
        {
            var characteristic = Readable(chars, id);
            var bytes = characteristic == null ? null : await ReadBytesAsync(characteristic, 120, deadline).ConfigureAwait(false);
            if (bytes == null) return null;
            var text = Encoding.UTF8.GetString(bytes).TrimEnd('\0').Trim();
            return text.Length == 0 || text.Any(ch => Char.IsControl(ch) || ch == '\ufffd') ? null : text;
        }

        private static async Task<byte[]> ReadBytesAsync(GattCharacteristic characteristic, int maxLength, ReadDeadline deadline)
        {
            var result = await deadline.Run(() => characteristic.ReadValueAsync(BluetoothCacheMode.Uncached)).ConfigureAwait(false);
            if (result.Status != GattCommunicationStatus.Success) return null;
            using (var reader = DataReader.FromBuffer(result.Value))
            {
                if (reader.UnconsumedBufferLength > maxLength || reader.UnconsumedBufferLength == 0) return null;
                var bytes = new byte[reader.UnconsumedBufferLength];
                reader.ReadBytes(bytes);
                return bytes;
            }
        }

        // WinRT calls may wait on the radio. Check window and device generation throughout the operation.
        private sealed class LinkDisconnectedException : Exception { }

        private sealed class ReadDeadline
        {
            private readonly Func<bool> allowed;
            private readonly Stopwatch elapsed = Stopwatch.StartNew();
            internal Func<bool> IsConnected;

            internal ReadDeadline(Func<bool> allowed) { this.allowed = allowed; }

            internal async Task<T> Run<T>(Func<IAsyncOperation<T>> start)
            {
                Check();
                var op = start();
                var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
                op.Completed = (operation, status) =>
                {
                    try { completion.TrySetResult(operation.GetResults()); }
                    catch (Exception error) { completion.TrySetException(error); }
                };
                while (!completion.Task.IsCompleted)
                {
                    await Task.WhenAny(completion.Task, Task.Delay(60)).ConfigureAwait(false);
                    if (!allowed() || (IsConnected != null && !IsConnected()) || elapsed.ElapsedMilliseconds >= 8000)
                    {
                        completion.TrySetCanceled();
                        try { op.Cancel(); }
                        catch (COMException) { }
                        Check();
                    }
                }
                return await completion.Task.ConfigureAwait(false);
            }

            private void Check()
            {
                if (!allowed()) throw new OperationCanceledException();
                if (IsConnected != null && !IsConnected()) throw new LinkDisconnectedException();
                if (elapsed.ElapsedMilliseconds >= 8000) throw new TimeoutException();
            }
        }
    }
}
