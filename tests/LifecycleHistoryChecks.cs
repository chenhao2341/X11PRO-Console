using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace X11App
{
    internal static class LifecycleHistoryChecks
    {
        internal static readonly Action[] Cases = {
            FocusLossCancelsAndDiscardsRead, SuspendCancelsAndDiscardsRead, ProbeHistoryHasFixedCapacity,
            BatteryHistoryRecordsOnlyReportedValues, BatteryHistoryRetentionAndNewerVersion
        };
        private const string Receiver = @"\\?\hid#vid_a8a5&pid_2255&mi_02";
        private const string Wired = @"\\?\hid#vid_a8a4&pid_2255&mi_02";

        private static void FocusLossCancelsAndDiscardsRead() { VerifyInFlightCancellation(false); }
        private static void SuspendCancelsAndDiscardsRead() { VerifyInFlightCancellation(true); }

        private static void VerifyInFlightCancellation(bool suspend)
        {
            var host = new IntPtr(42);
            int foreground = 42;
            bool rejected = false, released = false;
            using (var started = new ManualResetEventSlim())
            using (var resume = new ManualResetEventSlim())
            using (var coordinator = new DriverCoordinator(host, false, null, action => action(),
                connectDevice: (path, choice) => new InFlightRead(allowed =>
                {
                    Require(allowed != null && allowed(), "The foreground probe must begin with an active guard.");
                    started.Set();
                    Require(resume.Wait(5000), "The test did not let the device finish its request.");
                    rejected = !allowed();
                    // A driver may still complete while cancellation is being requested.
                    return new Reading { Path = Receiver };
                }, () => released = true),
                readInputInterfaces: () => new[] { X11Connection.Receiver },
                getForegroundWindow: () => new IntPtr(Volatile.Read(ref foreground))))
            {
                var probe = coordinator.RefreshDeviceAsync(passive: true);
                try
                {
                    Require(started.Wait(5000), "The probe did not reach the simulated device.");
                    if (suspend) coordinator.OnPowerBroadcast(4);
                    else Volatile.Write(ref foreground, 43);
                }
                finally { resume.Set(); }
                probe.GetAwaiter().GetResult();
                Require(rejected && released, "Device lifecycle changes must invalidate the request and release its connection.");
                Require(!coordinator.BuildDeviceDto().connected && !coordinator.BuildDeviceDto().busy, "An obsolete reading was published.");
                var history = coordinator.GetProbeHistory();
                Require(history.Length == 1 && history[0].result == (suspend ? "Interrupted" : "Deferred"),
                    "A system interruption or focus deferral became a hardware failure.");
            }
        }

        private static void ProbeHistoryHasFixedCapacity()
        {
            using (var coordinator = new DriverCoordinator(IntPtr.Zero, true, null, action => action(),
                connectDevice: (path, selected) => { throw new DeviceNotFoundException(); },
                readInputInterfaces: () => new X11Connection[0]))
            {
                for (int i = 0; i < 70; i++) coordinator.RefreshDeviceAsync().GetAwaiter().GetResult();
                var probes = coordinator.GetProbeHistory();
                Require(probes.Length == 64 && probes.All(item => item.result == "NotDetected"), "Probe records did not honor the retention bound.");
            }
        }

        private static void BatteryHistoryRecordsOnlyReportedValues()
        {
            string folder = Path.Combine(Disk.Folder, "battery-history");
            var history = new BatteryHistory(folder);
            var now = DateTimeOffset.UtcNow;
            history.Record(Sample(Receiver, 63, now.AddMinutes(-9)));
            history.Record(Sample(Receiver, 61, now.AddMinutes(-8)));
            history.Record(Sample(Receiver, 61, now.AddMinutes(-7)));
            var timedOut = Sample(Receiver, 19, now.AddMinutes(-6));
            timedOut.BatteryStatus = BatteryReadStatus.Timeout;
            history.Record(timedOut);
            history.Record(Sample(Receiver, 14, now.AddMinutes(-5)));
            history.Record(Sample(Receiver, 15, now.AddMinutes(-4)));
            history.Record(Sample(Wired, 47, now.AddMinutes(-3)));
            var saved = new BatteryHistory(folder).Read(Receiver, now);
            var receiver = saved.timelines.Single(item => item.current);
            Require(receiver.mode == "Receiver" && receiver.points.Select(point => point.percent).SequenceEqual(new[] { 63, 61, 14, 15 }),
                "A failed or redundant read was stored, or a real value was changed.");
            Require(receiver.points.Single(point => point.lowEvent).percent == 14, "Low battery entry was not tracked correctly.");
            Require(saved.timelines.Single(item => !item.current).points.Single().percent == 47, "History from different interfaces was combined.");
            Require(!File.ReadAllText(Path.Combine(folder, "电量历史.xml")).Contains("vid_a8a5"), "A source path was written to the history.");
        }

        private static void BatteryHistoryRetentionAndNewerVersion()
        {
            string folder = Path.Combine(Disk.Folder, "battery-history-retention");
            string file = Path.Combine(folder, "电量历史.xml");
            var now = DateTimeOffset.UtcNow;
            var seeded = new BatteryHistoryFile { Version = 1 };
            for (int index = 0; index < BatteryHistory.Capacity; index++)
                seeded.Samples.Add(new BatteryHistorySample
                {
                    Endpoint = new string('a', 64), Mode = "Receiver", Percent = 78,
                    Timestamp = (index == 0 ? now.AddDays(-61) : now.AddMinutes(index - BatteryHistory.Capacity)).ToString("o")
                });
            Disk.Save(file, seeded);
            var history = new BatteryHistory(folder);
            history.Record(Sample(Receiver, 67, now));
            Require(Disk.Read<BatteryHistoryFile>(file).Samples.Count == BatteryHistory.Capacity &&
                history.Read(Receiver, now).timelines.Sum(item => item.points.Length) == BatteryHistory.Capacity,
                "Historical samples did not honor the age and count limits.");
            seeded.Samples[0].Timestamp = now.AddMinutes(-700).ToString("o");
            Disk.Save(file, seeded);
            history = new BatteryHistory(folder);
            history.Record(Sample(Receiver, 68, now));
            Require(Disk.Read<BatteryHistoryFile>(file).Samples.Count == BatteryHistory.Capacity,
                "The writer accepted more history than its count limit.");

            Disk.Save(file, new BatteryHistoryFile { Version = 2 });
            history = new BatteryHistory(folder);
            history.Record(Sample(Receiver, 90, now));
            Require(Disk.Read<BatteryHistoryFile>(file).Version == 2 && history.Read(Receiver, now).notice != null,
                "An unrecognized future history format was overwritten.");
        }

        private static Reading Sample(string path, int percent, DateTimeOffset at)
        {
            return new Reading { Path = path, Battery = percent, BatteryStatus = BatteryReadStatus.Reported, BatteryReadAt = at };
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private sealed class InFlightRead : IHardwareDevice
        {
            private readonly Func<Func<bool>, Reading> read;
            private readonly Action dispose;
            internal InFlightRead(Func<Func<bool>, Reading> read, Action dispose) { this.read = read; this.dispose = dispose; }
            public Reading Read(bool battery = false, bool firmware = true, Func<bool> continueReading = null) { return read(continueReading); }
            public MouseConfig WriteAndVerify(MouseConfig target) { throw new NotSupportedException(); }
            public byte[] CheckOnboardKeys(Func<bool> continueReading) { throw new NotSupportedException(); }
            public void Dispose() { dispose(); }
        }
    }
}
