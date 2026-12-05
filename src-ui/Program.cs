using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("X11PRO Console")]
[assembly: AssemblyDescription("Unofficial Windows configuration utility for the K-Snake X11PRO mouse")]
[assembly: AssemblyCompany("X11PRO Console contributors")]
[assembly: AssemblyProduct("X11PRO Console")]
[assembly: AssemblyVersion(X11App.Program.ReleaseVersion + ".0")]
[assembly: AssemblyFileVersion(X11App.Program.ReleaseVersion + ".0")]
[assembly: AssemblyInformationalVersion(X11App.Program.ReleaseVersion)]

namespace X11App
{
    internal static class Program
    {
        internal const string ReleaseVersion = "1.4.1";
        // Keep the registered message compatible with existing desktop builds.
        private const string ReopenMessageSuffix = ".Open.3.0.0-rc.6";
        internal const string AppDisplayName = "X11PRO Console";
        internal const string AppVersionLabel = AppDisplayName + " (" + ReleaseVersion + ")";
        internal static readonly Stopwatch Uptime = new Stopwatch();

        [STAThread]
        public static void Main(string[] args)
        {
            Uptime.Start();
            TryEnableDpiAwareness();
#if SIDE_BUTTON_DIAGNOSTICS
            if (args.Length == 0) args = new[] { "--side-button-diagnostics", AppDomain.CurrentDomain.BaseDirectory };
#endif
            bool test = false, diagnose = false, desktopCheck = false, webviewCheck = false;
            string explicitFolder = null;
            Size? overrideSize = null;
            int traySeconds = 0;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--ui-test") test = true;
                else if (a == "--side-button-diagnostics") diagnose = true;
                else if (a == "--desktop-validation") desktopCheck = true;
                else if (a == "--webview-check") webviewCheck = true;
                else if (a.StartsWith("--window-size=", StringComparison.OrdinalIgnoreCase))
                {
                    overrideSize = ParseSize(a.Substring("--window-size=".Length));
                }
                else if (a.StartsWith("--tray-seconds=", StringComparison.OrdinalIgnoreCase))
                    Int32.TryParse(a.Substring("--tray-seconds=".Length), out traySeconds);
                else if (explicitFolder == null && !a.StartsWith("--", StringComparison.Ordinal))
                {
                    explicitFolder = a;
                }
            }
#if SIDE_BUTTON_DIAGNOSTICS
            if (!test && !diagnose && !desktopCheck && !webviewCheck)
            {
                MessageBox.Show("请直接打开诊断版，或指定独立的办公测试配置目录。", AppDisplayName);
                return;
            }
#endif
            if ((test || webviewCheck) && explicitFolder == null)
                Disk.Folder = Path.Combine(Path.GetTempPath(), "X11PRO-ui-check-" + Guid.NewGuid().ToString("N"));
            if (explicitFolder != null)
            {
                string folder = Path.GetFullPath(explicitFolder).TrimEnd(Path.DirectorySeparatorChar);
                string realFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "X11PRO");
                if (String.Equals(folder, realFolder, StringComparison.OrdinalIgnoreCase) ||
                    (!test && !webviewCheck && !File.Exists(Path.Combine(folder, "配置.xml"))))
                {
                    MessageBox.Show("请选择已包含配置副本的独立诊断目录。", AppDisplayName);
                    return;
                }
                Disk.Folder = folder;
            }

            string instanceName = (test || webviewCheck) ? "X11PRO.UiTest" :
                (diagnose || desktopCheck) ? "X11PRO.SideDiagnostics" : "X11PRO.Desktop";
            string title = webviewCheck ? "X11PRO Console · 桌面验证" :
                test ? "X11PRO Console · 界面验证" :
                diagnose ? "X11PRO Console · 侧键诊断（配置副本）" :
                desktopCheck ? "X11PRO Console · 桌面验证（配置副本）" : AppDisplayName;
            uint reopenMessage = RegisterWindowMessage(instanceName + ReopenMessageSuffix);
            bool first;
            using (var instance = new Mutex(true, instanceName, out first))
            {
                if (!first)
                {
                    IntPtr running = FindWindow(null, title);
                    if (running != IntPtr.Zero && reopenMessage != 0 && PostMessage(running, reopenMessage, IntPtr.Zero, IntPtr.Zero)) return;
                    MessageBox.Show("已有 X11PRO Console 在运行。可从任务栏通知区域打开现有窗口，切换版本前请先从托盘退出旧版。", AppDisplayName);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                WebHostWindow window = null;
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs ex)
                {
                    if (window != null && window.PauseInputOnError(ex.Exception)) return;
                    MessageBox.Show(ex.Exception.Message, AppDisplayName);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs ex)
                {
                    var error = ex.ExceptionObject as Exception;
                    InputTrace.Write("thread.exception source=unhandled type=" + (error == null ? "unknown" : error.GetType().FullName));
                    if (window != null) window.ReleaseInputOnFatalError();
                };
                using (var trace = (diagnose || desktopCheck || test || webviewCheck)
                    ? new InputTrace(Disk.Folder) : InputTrace.TryStartDefault(Disk.Folder))
                using (window = new WebHostWindow(test || webviewCheck, webviewCheck, title, reopenMessage, overrideSize,
                    webviewCheck ? Math.Max(0, Math.Min(3600, traySeconds)) : 0))
                {
                    InputTrace.Write("session.start version=" + ReleaseVersion);
                    try { Application.Run(window); }
                    finally { window.DisposeHost(); }
                }
            }
        }

        private static Size? ParseSize(string raw)
        {
            if (String.IsNullOrWhiteSpace(raw)) return null;
            var parts = raw.ToLowerInvariant().Split('x', ',');
            int w, h;
            if (parts.Length == 2 && Int32.TryParse(parts[0].Trim(), out w) && Int32.TryParse(parts[1].Trim(), out h))
                return new Size(w, h);
            return null;
        }

        private static void TryEnableDpiAwareness()
        {
            try
            {
                if (!SetProcessDpiAwarenessContext(new IntPtr(-4))) SetProcessDPIAware();
            }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }
        }

        [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wparam, IntPtr lparam);
    }
}
