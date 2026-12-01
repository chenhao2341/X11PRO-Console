using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace X11App
{
    internal sealed class InputTrace : IDisposable
    {
        private const int FileLimit = 2 * 1024 * 1024;
        private static volatile InputTrace active;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly BlockingCollection<string> lines = new BlockingCollection<string>(512);
        private readonly Thread writer;
        private readonly bool verbose;
        private int dropped;
        private volatile bool writeFailed;

        internal static bool Enabled
        {
            get { var trace = active; return trace != null && !trace.writeFailed; }
        }
        internal static bool VerboseEnabled
        {
            get { var trace = active; return trace != null && !trace.writeFailed && trace.verbose; }
        }
        internal static long Elapsed
        {
            get { var trace = active; return trace == null ? 0 : trace.clock.ElapsedMilliseconds; }
        }

        internal static InputTrace TryStartDefault(string folder)
        {
            try { return new InputTrace(Path.Combine(folder, "诊断日志"), false); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal InputTrace(string folder, bool verbose = true)
        {
            this.verbose = verbose;
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, verbose ? "input-" + Process.GetCurrentProcess().Id + ".log" : "input.log");
            var log = OpenLog(file);
            writer = new Thread(() => WriteLog(file, log)) { IsBackground = true, Name = "X11PRO input trace" };
            writer.Start();
            active = this;
        }

        internal static void Write(string message)
        {
            var trace = active;
            if (trace == null || trace.writeFailed) return;
            try
            {
                if (!trace.lines.TryAdd(trace.clock.ElapsedMilliseconds + "ms " + message))
                    Interlocked.Increment(ref trace.dropped);
            }
            catch (InvalidOperationException) { } // Closing while a producer is finishing a message.
        }

        private StreamWriter OpenLog(string file)
        {
            if (!verbose && File.Exists(file) && new FileInfo(file).Length >= FileLimit) Rotate(file);
            var log = new StreamWriter(file, !verbose);
            try
            {
                log.WriteLine("started=" + DateTimeOffset.Now.ToString("o") + " elapsed_ms=" + clock.ElapsedMilliseconds);
                log.Flush();
                return log;
            }
            catch
            {
                log.Dispose();
                throw;
            }
        }

        private static void Rotate(string file)
        {
            string previous = file + ".previous.log";
            if (File.Exists(previous)) File.Delete(previous);
            File.Move(file, previous);
        }

        private void WriteLog(string file, StreamWriter log)
        {
            try
            {
                while (!lines.IsCompleted)
                {
                    string line;
                    if (lines.TryTake(out line, 500)) log.WriteLine(line);
                    if (lines.Count != 0 && log.BaseStream.Position < FileLimit) continue;
                    int missing = Interlocked.Exchange(ref dropped, 0);
                    if (missing != 0) log.WriteLine(clock.ElapsedMilliseconds + "ms trace.dropped=" + missing);
                    log.Flush();
                    if (log.BaseStream.Position < FileLimit) continue;
                    log.Dispose();
                    Rotate(file);
                    log = OpenLog(file);
                }
            }
            catch (IOException) { writeFailed = true; }
            catch (UnauthorizedAccessException) { writeFailed = true; }
            finally
            {
                try { log.Dispose(); }
                catch (IOException) { writeFailed = true; }
            }
        }

        public void Dispose()
        {
            active = null;
            lines.CompleteAdding();
            writer.Join(800);
        }
    }
}
