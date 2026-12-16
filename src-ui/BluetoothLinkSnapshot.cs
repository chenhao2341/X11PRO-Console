using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Devices.Bluetooth;
using Windows.Foundation.Metadata;

namespace X11App
{
    internal static class BluetoothLinkSnapshot
    {
        private const string DeviceType = "Windows.Devices.Bluetooth.BluetoothLEDevice";

        internal static BluetoothLinkDto Read(BluetoothLEDevice device)
        {
            if (device.ConnectionStatus != BluetoothConnectionStatus.Connected ||
                !ApiInformation.IsMethodPresent(DeviceType, "GetConnectionParameters")) return null;
            try { return ReadSupportedParameters(device); }
            catch (COMException) { return null; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static BluetoothLinkDto ReadSupportedParameters(BluetoothLEDevice device)
        {
            var parameters = device.GetConnectionParameters();
            var snapshot = FromParameters(parameters.ConnectionInterval, parameters.ConnectionLatency, parameters.LinkTimeout);
            if (snapshot == null) return null;
            if (ApiInformation.IsMethodPresent(DeviceType, "GetConnectionPhy"))
            {
                try
                {
                    ReadPhy(device, snapshot);
                }
                catch (COMException) { }
            }
            return device.ConnectionStatus == BluetoothConnectionStatus.Connected ? snapshot : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ReadPhy(BluetoothLEDevice device, BluetoothLinkDto snapshot)
        {
            var phy = device.GetConnectionPhy();
            snapshot.txPhy = DescribePhy(phy.TransmitInfo);
            snapshot.rxPhy = DescribePhy(phy.ReceiveInfo);
        }

        internal static BluetoothLinkDto FromParameters(int intervalUnits, int latencyEvents, int timeoutUnits)
        {
            if (intervalUnits < 6 || intervalUnits > 3200 || latencyEvents < 0 || latencyEvents > 499 ||
                timeoutUnits < 10 || timeoutUnits > 3200) return null;
            return new BluetoothLinkDto
            {
                intervalMs = intervalUnits * 1.25,
                latencyEvents = latencyEvents,
                supervisionTimeoutMs = timeoutUnits * 10
            };
        }

        private static string DescribePhy(BluetoothLEConnectionPhyInfo info)
        {
            if (info.IsUncoded1MPhy) return "1M";
            if (info.IsUncoded2MPhy) return "2M";
            if (info.IsCodedPhy) return "Coded";
            return null;
        }
    }
}
