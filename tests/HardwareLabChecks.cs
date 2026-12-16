using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace X11App
{
    internal static class HardwareLabChecks
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Disk.Folder = args[0];
            var checks = new Action[] { RawMouseAdmitsOnlyKnownForegroundHandle, RateWindowsAndPercentiles,
                InsufficientAndStoppedRate, AxisCalibrationAndTrace, ButtonPairsAndWheel, CapacityAndPersistence,
                MappingPassThroughPreservesEmergencyPause };
            foreach (var check in checks)
            {
                try { check(); Console.WriteLine("PASS " + check.Method.Name); }
                catch (Exception e) { Console.Error.WriteLine("FAIL " + check.Method.Name + " " + e); return 1; }
            }
            return 0;
        }

        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        private static void RawMouseAdmitsOnlyKnownForegroundHandle()
        {
            int header = 8 + 2 * IntPtr.Size;
            var fixture = new byte[header + 24];
            Array.Copy(BitConverter.GetBytes(fixture.Length), 0, fixture, 4, 4);
            fixture[8] = 42;
            fixture[header + 4] = 1;
            fixture[header + 5] = 4;
            Array.Copy(BitConverter.GetBytes((short)-120), 0, fixture, header + 6, 2);
            Array.Copy(BitConverter.GetBytes(-125), 0, fixture, header + 12, 4);
            NativeMousePacket packet;
            Check(NativeMousePacket.Decode(fixture, (uint)fixture.Length, out packet) && packet.Relative && packet.X == -125 &&
                packet.Buttons == 0x401 && packet.Wheel == -120, "RAWMOUSE layout");
            var window = new IntPtr(30);
            var target = new IntPtr(42);
            Check(packet.IsFromTarget(target, window, window, IntPtr.Zero) &&
                !packet.IsFromTarget(new IntPtr(7), window, window, IntPtr.Zero) &&
                !packet.IsFromTarget(target, window, new IntPtr(70), IntPtr.Zero) &&
                !packet.IsFromTarget(target, window, window, new IntPtr(1)), "source or foreground isolation");
            fixture[8] = 0;
            Check(!NativeMousePacket.Decode(fixture, (uint)fixture.Length, out packet) &&
                !NativeMousePacket.Decode(fixture, UInt32.MaxValue, out packet), "null device or bad read");
        }

        private static void RateWindowsAndPercentiles()
        {
            var cap = new HardwareLabCapture("rate", null, 50, 1000);
            cap.Start(100);
            for (int i = 0; i <= 1000; i++) cap.Add(100 + i, 1, 0, true, 0, 0);
            cap.Add(1101, 999, 0, false, 0, 0);
            cap.Add(1102, 0, 0, true, 1, 0);
            var r = cap.Finish(2100);
            Check(r.packets == 1003 && r.movingReports == 1001 && r.rate.intervals == 1000 &&
                r.rate.hz == 1000 && r.rate.activeMs == 1000 && r.rate.meanMs == 1 && r.rate.variationPercent == 0, "1 kHz fixture");
            Check(r.rate.intervalBins[0] == 1000 && r.rate.trendHz.SequenceEqual(new[] {1000,1000,1000,1000,4,0,0,0}), "trend counts and idle windows");
            var uneven = new HardwareLabCapture("rate", null, 50, 1000);
            uneven.Start(0);
            foreach (var t in new[] { 0, 1, 3, 7, 15, 31, 48 }) uneven.Add(t, -1, 2, true, 0, 0);
            var stats = uneven.Finish(49).rate;
            Check(stats.medianMs == 6 && stats.meanMs == 8 && stats.p95Ms == 17 && stats.p99Ms == 17 &&
                stats.maxMs == 17 && stats.intervalBins.All(count => count == 1), "interval boundaries and even median");
        }

        private static void InsufficientAndStoppedRate()
        {
            var cap = new HardwareLabCapture("rate", "X", 50, 1000);
            cap.Add(10, 1, 1, true, 0, 0);
            cap.Start(500);
            cap.Add(490, 3, 2, true, 0, 0);
            cap.Add(501, 1, 2, true, 0, 0);
            cap.Add(10500, 1, 2, true, 0, 0);
            var r = cap.Finish(10600);
            cap.Add(506, 1, 2, true, 0, 0);
            Check(r.packets == 1 && r.rate.intervals == 0 && r.rate.hz == null && r.rate.meanMs == null &&
                r.durationMs == 10000 && r.rate.trendHz.Length == 40 && cap.Finish(20000).packets == 1, "empty/small samples, cutoff or post-finish mutation");
        }

        private static void AxisCalibrationAndTrace()
        {
            var cap = new HardwareLabCapture("stroke", "Y", 254, 1000);
            cap.Report.configuredDpi = 1600;
            cap.Start(0);
            for (int i = 0; i < 200; i++) cap.Add(i, 1, -80, true, 0, 0);
            cap.Add(201, 200000, 0, false, 0, 0);
            var stroke = cap.Finish(211).stroke;
            Check(stroke.cpi == 1600 && stroke.differencePercent == 0 && stroke.x == 200 && stroke.y == -16000 &&
                stroke.trace.Length == 3 && stroke.trace[2].y == -16000, "axis CPI or decimated endpoints");
            var jitter = new HardwareLabCapture("stroke", "X", 50, 1000);
            jitter.Start(0);
            for (int i = 0; i < 26; i++) jitter.Add(i, 1, 0, true, 0, 0);
            jitter.Add(60, 100, 0, true, 0, 0);
            var s = jitter.Finish(61).stroke;
            Check(s.unusualSteps == 1 && s.largestStep == 100 && s.largestStepAtMs == 60 && s.differencePercent == null, "large motion candidate or unavailable setting");
        }

        private static void ButtonPairsAndWheel()
        {
            var cap = new HardwareLabCapture("health", null, 0, 1000);
            cap.Start(0);
            cap.Add(0,0,0,true,2,0); // session starts with up
            cap.Add(10,0,0,true,1,0); cap.Add(13,0,0,true,1,0); cap.Add(14,0,0,true,2,0);
            cap.Add(34,0,0,true,1,0); cap.Add(40,0,0,true,2,0);
            cap.Add(42,0,0,true,3,0); // both bits, order unknown
            cap.Add(49,0,0,true,0x100,0); // forward side still held
            cap.Add(60,0,0,true,0x400,60); cap.Add(90,0,0,true,0x400,-120);
            cap.Add(200,0,0,true,0x400,240); cap.Add(201,0,0,true,0x800,-120);
            var h = cap.Finish(220).health;
            var b = h.buttons[0];
            Check(b.clicks == 2 && b.presses == 4 && b.releases == 4 && b.mismatches == 2 && b.shortRepeats == 1 &&
                b.combined == 1 && b.down == null && b.lastIntervalMs == 2 && h.buttons[4].down == true, "button transitions");
            Check(h.up == 2 && h.down == 1 && h.upDelta == 300 && h.downDelta == 120 && h.reversals == 2 &&
                h.rapidReversals == 1 && h.lastWheelIntervalMs == 110 && h.recent.Length == 11, "signed wheel delta and reversals");
        }

        private static void CapacityAndPersistence()
        {
            var cap = new HardwareLabCapture("health", null, 50, 100000);
            cap.Start(0);
            for (int i = 0; i < HardwareLabCapture.MaxPackets + 6; i++) cap.Add(i,0,0,true,0x400,1);
            var health = cap.Finish(500000);
            Check(health.health.recent.Length == HardwareLabCapture.MaxEvents && health.packetLimit &&
                health.health.eventCount == HardwareLabCapture.MaxPackets, "bounded memory/recording");
            for (int i = 0; i <= HardwareLabReports.Capacity; i++)
            {
                var c = new HardwareLabCapture("rate", null, 50, 1000);
                c.Start(0); c.Add(1,1,0,true,0,0);
                HardwareLabReports.Save(c.Finish(100));
            }
            HardwareLabReports.Save(health);
            HardwareLabReports.Save(health);
            var rows = HardwareLabReports.Read();
            Check(rows.Length == HardwareLabReports.Capacity && rows[0].id == health.id && rows.Count(r => r.id == health.id) == 1 &&
                rows[0].health.eventCount == HardwareLabCapture.MaxPackets, "retention and retry-safe ordered file load");
            var file = Path.Combine(Disk.Folder, "export.json");
            HardwareLabReports.Export(file, rows[0]);
            var decoded = new JavaScriptSerializer().Deserialize<LabReport>(File.ReadAllText(file));
            Check(decoded.id == rows[0].id && decoded.health.upDelta == health.health.upDelta, "round-trip JSON export");
        }

        private static void MappingPassThroughPreservesEmergencyPause()
        {
            var foreground = new IntPtr(123);
            using (var engine = new InputEngine(_ => { throw new Exception("capture invoked"); }, _ => {},
                _ => { throw new Exception("unexpected injection"); }, _ => 0, () => foreground, false))
            {
                engine.UpdateBindings(_ => new Macro { Name = "fixture", Lines = new string[0] }, false, foreground);
                engine.SetPaused(false);
                engine.SetHardwareObservation(true);
                Check(engine.ProcessMouseHook(0x20b, 1 << 16, 0, IntPtr.Zero, Environment.TickCount) == IntPtr.Zero &&
                    engine.ProcessMouseHook(0x20c, 1 << 16, 0, IntPtr.Zero, Environment.TickCount) == IntPtr.Zero, "side button suppressed");
                engine.SetHardwareObservation(false);
                Check(!engine.Paused, "active user mapping lost");
                engine.SetHardwareObservation(true);
                engine.Suspend("fixture", "emergency");
                engine.SetHardwareObservation(false);
                Check(engine.Paused && engine.PauseReason == "emergency", "emergency pause overridden");
            }
        }
    }
}
