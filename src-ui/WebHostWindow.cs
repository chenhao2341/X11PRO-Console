using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace X11App
{
    internal sealed partial class WebHostWindow : Form, IWindowController
    {
        private static readonly Color FrameBack = Color.FromArgb(11, 13, 17);
        private static readonly Color FrameInnerBorder = Color.FromArgb(35, 41, 51);
        private static readonly Color DwmBorderColor = Color.FromArgb(40, 48, 60);
        private const string VirtualHost = "app.x11pro.local";
        private const int BrowserExitTimeoutMs = 8000;
        private const int EmergencyHotkeyId = 830;

        private const int WM_SETICON = 0x0080;
        private const int ICON_SMALL = 0;
        private const int ICON_BIG = 1;
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int WM_DPICHANGED = 0x02E0;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        private readonly bool uiTest;
        private readonly bool webviewCheck;
        private readonly Size? overrideInitialSize;
        private readonly int validationTraySeconds;
        private readonly uint reopenMessage;
        private readonly NotifyIcon tray = new NotifyIcon();
        private Icon appLargeIcon;
        private Icon appSmallIcon;
        private Icon traySmallIcon;
        private ConsoleTrayMenu trayMenu;
        private readonly System.Windows.Forms.Timer monitor = new System.Windows.Forms.Timer { Interval = 350 };
        private readonly DriverCoordinator coordinator;
        private readonly BridgeRouter router;
        private readonly Panel fallbackHost = new Panel { Dock = DockStyle.Fill, BackColor = FrameBack };
        private readonly Label fallbackLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(184, 195, 210),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Microsoft YaHei UI", 10.5F),
            Text = "正在加载 X11PRO Console…"
        };

        private WebView2 webView;
        private Task browserExitTask;
        private Task<bool> attachingWebView;
        private int webViewGeneration;
        private bool webViewReady, forceExit;
        private readonly string userDataFolder;
        private readonly string uiDistPath;
        private Rectangle lastNormalBounds;
        private bool suppressBoundsSave;

        internal WebHostWindow(bool uiTest, bool webviewCheck, string title, uint reopenMessage, Size? overrideInitialSize = null,
            int validationTraySeconds = 0)
        {
            this.uiTest = uiTest;
            this.webviewCheck = webviewCheck;
            this.overrideInitialSize = overrideInitialSize;
            this.validationTraySeconds = validationTraySeconds;
            this.reopenMessage = reopenMessage;

            Text = title;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Microsoft YaHei UI", 10F);
            ForeColor = Color.FromArgb(241, 245, 249);
            BackColor = FrameBack;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            MinimumSize = new Size(500, 420);
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);

            appLargeIcon = LoadResourceIcon("X11App.x11pro.ico", SystemInformation.IconSize) ?? LoadEmbeddedIcon();
            appSmallIcon = LoadResourceIcon("X11App.x11pro.ico", SystemInformation.SmallIconSize);
            traySmallIcon = LoadResourceIcon("X11App.x11pro-tray.ico", SystemInformation.SmallIconSize) ?? appSmallIcon ?? appLargeIcon;
            Icon = appLargeIcon;

            uiDistPath = ResolveUiDistPath();
            userDataFolder = uiTest
                ? Path.Combine(Path.GetTempPath(), "X11PRO-webview-test-" + Guid.NewGuid().ToString("N"))
                : Path.Combine(Disk.Folder, "WebView2Cache");

            ApplyInitialWindowPlacement();
            UpdateResizePadding();

            fallbackHost.Controls.Add(fallbackLabel);
            Controls.Add(fallbackHost);

            coordinator = new DriverCoordinator(Handle, uiTest, PushToWeb, action =>
            {
                if (!IsDisposed && IsHandleCreated) BeginInvoke(action);
            }, GetWindowState);
            router = new BridgeRouter(coordinator, this);

            HandleCreated += delegate
            {
                ApplyDarkChrome();
                ApplyNativeWindowIcons();
                double scale = CurrentDpi / 96.0;
                Rectangle work = Screen.FromHandle(Handle).WorkingArea;
                MinimumSize = new Size(
                    Math.Min(work.Width, (int)Math.Round(500 * scale)),
                    Math.Min(work.Height, (int)Math.Round(420 * scale)));
            };
            Load += delegate
            {
                if (overrideInitialSize.HasValue && WindowState == FormWindowState.Normal)
                {
                    Rectangle work = Screen.FromHandle(Handle).WorkingArea;
                    int w = Math.Max(MinimumSize.Width, Math.Min(overrideInitialSize.Value.Width, work.Width));
                    int h = Math.Max(MinimumSize.Height, Math.Min(overrideInitialSize.Value.Height, work.Height));
                    Bounds = new Rectangle(work.Left + (work.Width - w) / 2, work.Top + (work.Height - h) / 2, w, h);
                }
                else if (!File.Exists(WindowStateFile) && WindowState == FormWindowState.Normal)
                {
                    double scale = CurrentDpi / 96.0;
                    Rectangle work = Screen.FromHandle(Handle).WorkingArea;
                    int defW = Math.Max(MinimumSize.Width, Math.Min((int)Math.Round(1360 * scale), work.Width - 36));
                    int defH = Math.Max(MinimumSize.Height, Math.Min((int)Math.Round(840 * scale), work.Height - 36));
                    Bounds = new Rectangle(work.Left + (work.Width - defW) / 2, work.Top + (work.Height - defH) / 2, defW, defH);
                    lastNormalBounds = Bounds;
                }
            };
            SetupTray(traySmallIcon);

            Shown += async delegate
            {
                bool hotkey = RegisterHotKey(Handle, EmergencyHotkeyId, 0x4006, (uint)Keys.F12);
                int error = hotkey ? 0 : Marshal.GetLastWin32Error();
                coordinator.Start(hotkey, error);
                UpdateTrayPauseText();
                monitor.Start();
                await EnsureWebViewAttachedAsync();
                await coordinator.RefreshDeviceAsync(passive: !uiTest);
                if (webviewCheck) await RunWebViewSelfCheckAsync();
            };

            SizeChanged += delegate
            {
                UpdateResizePadding();
                if (WindowState == FormWindowState.Normal && Visible)
                    lastNormalBounds = Bounds;
                Invalidate();
                PushWindowState();
            };

            ResizeEnd += delegate
            {
                if (WindowState == FormWindowState.Normal)
                    lastNormalBounds = Bounds;
                SaveWindowPlacement();
            };

            Move += delegate
            {
                if (WindowState == FormWindowState.Normal && Visible && !suppressBoundsSave)
                    lastNormalBounds = Bounds;
            };

            monitor.Tick += delegate
            {
                coordinator.OnTimerTick(Visible && WindowState != FormWindowState.Minimized);
            };
            FormClosing += OnClosing;
        }

        public void RetryEmergencyHotkey()
        {
            if (coordinator.HotkeyRegistered) return;
            bool registered = RegisterHotKey(Handle, EmergencyHotkeyId, 0x4006, (uint)Keys.F12);
            int error = registered ? 0 : Marshal.GetLastWin32Error();
            coordinator.SetHotkeyRegistration(registered, error);
        }

        private int CurrentDpi
        {
            get
            {
                try
                {
                    if (IsHandleCreated)
                    {
                        uint d = GetDpiForWindow(Handle);
                        if (d >= 96) return (int)d;
                    }
                }
                catch { }
                return DeviceDpi >= 96 ? DeviceDpi : 96;
            }
        }

        private int ResizeBorderPx
        {
            get { return Math.Max(4, (int)Math.Round(5.0 * CurrentDpi / 96.0)); }
        }

        private void UpdateResizePadding()
        {
            Padding = WindowState == FormWindowState.Maximized ? Padding.Empty : new Padding(ResizeBorderPx);
        }

        private static Icon LoadResourceIcon(string resourceName, Size desiredSize)
        {
            try
            {
                using (var stream = typeof(WebHostWindow).Assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream != null) return new Icon(stream, desiredSize);
                }
            }
            catch { }
            return null;
        }

        private void ApplyNativeWindowIcons()
        {
            if (!IsHandleCreated) return;
            if (appLargeIcon != null) SendMessage(Handle, WM_SETICON, (IntPtr)ICON_BIG, appLargeIcon.Handle);
            if (appSmallIcon != null) SendMessage(Handle, WM_SETICON, (IntPtr)ICON_SMALL, appSmallIcon.Handle);
        }

        private static Icon LoadEmbeddedIcon()
        {
            try
            {
                var exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) return exeIcon;
            }
            catch { }
            return SystemIcons.Application;
        }

        private string WindowStateFile
        {
            get { return Path.Combine(Disk.Folder, "window-state.json"); }
        }

        private void ApplyInitialWindowPlacement()
        {
            suppressBoundsSave = true;
            try
            {
                Rectangle work = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.WorkingArea : new Rectangle(0, 0, 1440, 900);
                if (overrideInitialSize.HasValue)
                {
                    int w = Math.Max(MinimumSize.Width, Math.Min(overrideInitialSize.Value.Width, work.Width));
                    int h = Math.Max(MinimumSize.Height, Math.Min(overrideInitialSize.Value.Height, work.Height));
                    StartPosition = FormStartPosition.CenterScreen;
                    Size = new Size(w, h);
                    lastNormalBounds = new Rectangle(work.Left + (work.Width - w) / 2, work.Top + (work.Height - h) / 2, w, h);
                    return;
                }

                if (!uiTest && !webviewCheck && File.Exists(WindowStateFile))
                {
                    try
                    {
                        var ser = new JavaScriptSerializer();
                        var saved = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(WindowStateFile));
                        if (saved != null)
                        {
                            int x = Convert.ToInt32(saved["x"]);
                            int y = Convert.ToInt32(saved["y"]);
                            int w = Math.Max(MinimumSize.Width, Convert.ToInt32(saved["width"]));
                            int h = Math.Max(MinimumSize.Height, Convert.ToInt32(saved["height"]));
                            bool max = saved.ContainsKey("maximized") && Convert.ToBoolean(saved["maximized"]);
                            var rect = new Rectangle(x, y, w, h);
                            if (IsOnVisibleScreen(rect))
                            {
                                StartPosition = FormStartPosition.Manual;
                                Bounds = rect;
                                lastNormalBounds = rect;
                                if (max) WindowState = FormWindowState.Maximized;
                                return;
                            }
                        }
                    }
                    catch { }
                }

                int defW = Math.Max(MinimumSize.Width, Math.Min(1380, work.Width - 40));
                int defH = Math.Max(MinimumSize.Height, Math.Min(860, work.Height - 36));
                StartPosition = FormStartPosition.CenterScreen;
                Size = new Size(defW, defH);
                lastNormalBounds = new Rectangle(work.Left + (work.Width - defW) / 2, work.Top + (work.Height - defH) / 2, defW, defH);
            }
            finally
            {
                suppressBoundsSave = false;
            }
        }

        private static bool IsOnVisibleScreen(Rectangle rect)
        {
            foreach (var screen in Screen.AllScreens)
            {
                var inter = Rectangle.Intersect(screen.WorkingArea, rect);
                if (inter.Width >= 140 && inter.Height >= 120) return true;
            }
            return false;
        }

        private void SaveWindowPlacement()
        {
            if (uiTest || webviewCheck || overrideInitialSize.HasValue || suppressBoundsSave) return;
            try
            {
                Rectangle r = WindowState == FormWindowState.Normal ? Bounds : lastNormalBounds;
                if (r.Width < MinimumSize.Width || r.Height < MinimumSize.Height) return;
                Directory.CreateDirectory(Disk.Folder);
                var ser = new JavaScriptSerializer();
                string payload = ser.Serialize(new
                {
                    x = r.X,
                    y = r.Y,
                    width = r.Width,
                    height = r.Height,
                    maximized = WindowState == FormWindowState.Maximized
                });
                File.WriteAllText(WindowStateFile, payload);
            }
            catch { }
        }

        public WindowStateDto GetWindowState()
        {
            return new WindowStateDto
            {
                maximized = WindowState == FormWindowState.Maximized,
                width = Width,
                height = Height,
                dpiScale = Math.Round(CurrentDpi / 96.0, 2)
            };
        }

        public void StartDrag()
        {
            if (IsDisposed || !IsHandleCreated) return;
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }

        public void Minimize()
        {
            if (IsDisposed) return;
            WindowState = FormWindowState.Minimized;
        }

        public WindowStateDto ToggleMaximize()
        {
            if (IsDisposed) return GetWindowState();
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            UpdateResizePadding();
            SaveWindowPlacement();
            var st = GetWindowState();
            PushWindowState();
            return st;
        }

        public void CloseWindow()
        {
            if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(Close));
        }

        public void ShowSystemMenu(int? screenX, int? screenY)
        {
            if (IsDisposed || !IsHandleCreated) return;
            IntPtr menu = GetSystemMenu(Handle, false);
            if (menu == IntPtr.Zero) return;

            bool isMax = WindowState == FormWindowState.Maximized;
            EnableMenuItem(menu, 0xF120 /* SC_RESTORE */, (uint)(isMax ? 0 : 1));
            EnableMenuItem(menu, 0xF010 /* SC_MOVE */, (uint)(isMax ? 1 : 0));
            EnableMenuItem(menu, 0xF000 /* SC_SIZE */, (uint)(isMax ? 1 : 0));
            EnableMenuItem(menu, 0xF020 /* SC_MINIMIZE */, 0);
            EnableMenuItem(menu, 0xF030 /* SC_MAXIMIZE */, (uint)(isMax ? 1 : 0));

            Point pt = screenX.HasValue && screenY.HasValue ? new Point(screenX.Value, screenY.Value) : Cursor.Position;
            int cmd = TrackPopupMenu(menu, 0x0100 /* TPM_RETURNCMD */ | 0x0002 /* TPM_RIGHTBUTTON */, pt.X, pt.Y, 0, Handle, IntPtr.Zero);
            if (cmd > 0) PostMessage(Handle, WM_SYSCOMMAND, (IntPtr)cmd, IntPtr.Zero);
        }

        private void PushWindowState()
        {
            PushToWeb("window/state", GetWindowState());
        }

        protected override Size SizeFromClientSize(Size clientSize)
        {
            return clientSize;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (WindowState == FormWindowState.Maximized) return;
            using (var pen = new Pen(FrameInnerBorder, 1f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        private static string ResolveUiDistPath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string p1 = Path.Combine(baseDir, "ui-dist");
            if (Directory.Exists(p1) && File.Exists(Path.Combine(p1, "index.html"))) return p1;
            string p2 = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "ui-dist"));
            if (Directory.Exists(p2) && File.Exists(Path.Combine(p2, "index.html"))) return p2;
            return p1;
        }

        private void SetupTray(Icon trayIcon)
        {
            tray.Icon = trayIcon;
            trayMenu = new ConsoleTrayMenu(Program.AppDisplayName, appLargeIcon ?? trayIcon,
                RestoreWindow,
                delegate { coordinator.TogglePause(); UpdateTrayPauseText(); },
                coordinator.EmergencyStop,
                delegate { forceExit = true; Close(); });
            trayMenu.Opening += delegate
            {
                DeviceReadingDto device = coordinator.BuildDeviceDto();
                EngineStateDto engine = coordinator.BuildEngineDto();
                trayMenu.SetStatus(device.statusText, device.connected, engine.ready, engine.paused, engine.hotkeyText);
            };
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { RestoreWindow(); };
            UpdateTrayPauseText();
            tray.Visible = !uiTest;
        }

        public void SetTrayAppearance(string appearance)
        {
            if (trayMenu != null) trayMenu.SetAppearance(appearance);
        }

        private void UpdateTrayPauseText()
        {
            bool paused = coordinator == null || coordinator.EnginePaused;
            if (trayMenu != null) trayMenu.SetPaused(paused);
            string statusText = paused ? "X11PRO Console · 已暂停" : "X11PRO Console · 运行中";
            tray.Text = statusText.Length > 63 ? statusText.Substring(0, 63) : statusText;
        }

        private async void RestoreWindow()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            InputTrace.Write("tray.restore requested");
            await EnsureWebViewAttachedAsync();
            PushWindowState();
        }

        private async Task EnsureWebViewAttachedAsync()
        {
            while (CanAttach(webViewGeneration) && !webViewReady)
            {
                var pending = attachingWebView;
                if (pending == null || pending.IsCompleted)
                {
                    attachingWebView = AttachWebViewAsync(webViewGeneration);
                    await attachingWebView;
                    return;
                }

                // A restore can arrive while the initialization invalidated by a hide is still finishing.
                if (!await pending) return;
            }
        }

        private bool CanAttach(int generation)
        {
            return !IsDisposed && !Disposing && Visible && generation == webViewGeneration;
        }

        // Return true when hide or exit superseded this attempt, allowing a waiting restore to attach.
        private async Task<bool> AttachWebViewAsync(int generation)
        {
            if (!Directory.Exists(uiDistPath) || !File.Exists(Path.Combine(uiDistPath, "index.html")))
            {
                fallbackLabel.Text = "未找到前端离线包（ui-dist/index.html）。请重新运行构建脚本或检查交付目录。";
                coordinator.AddDiagnostic("error", "webview", fallbackLabel.Text);
                InputTrace.Write("webview.attach missing-ui");
                return false;
            }

            try
            {
                await Task.Yield();
                if (!CanAttach(generation)) return true;
                var pendingExit = browserExitTask;
                if (pendingExit != null && !pendingExit.IsCompleted)
                {
                    await Task.WhenAny(pendingExit, Task.Delay(BrowserExitTimeoutMs));
                    if (!CanAttach(generation)) return true;
                    if (!pendingExit.IsCompleted) InputTrace.Write("webview.detach timeout");
                }
                browserExitTask = null;

                Directory.CreateDirectory(userDataFolder);
                var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
                if (!CanAttach(generation)) return true;
                var exitTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                environment.BrowserProcessExited += delegate(object sender, CoreWebView2BrowserProcessExitedEventArgs e)
                {
                    InputTrace.Write("webview.browser-exited kind=" + e.BrowserProcessExitKind);
                    exitTcs.TrySetResult(true);
                };
                browserExitTask = exitTcs.Task;

                var wv = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = FrameBack };
                webView = wv;
                Controls.Add(wv);
                wv.BringToFront();

                await wv.EnsureCoreWebView2Async(environment);
                if (!CanAttach(generation)) return true;

                var core = wv.CoreWebView2;
                core.Settings.AreHostObjectsAllowed = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsBuiltInErrorPageEnabled = true;
                core.Settings.AreBrowserAcceleratorKeysEnabled = uiTest;
                core.Settings.AreDefaultContextMenusEnabled = uiTest || InputTrace.VerboseEnabled;
                core.Settings.AreDevToolsEnabled = uiTest || InputTrace.VerboseEnabled;

                core.SetVirtualHostNameToFolderMapping(VirtualHost, uiDistPath, CoreWebView2HostResourceAccessKind.Allow);
                core.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs e)
                {
                    if (!e.Uri.StartsWith("https://" + VirtualHost + "/", StringComparison.OrdinalIgnoreCase))
                        e.Cancel = true;
                };
                bool failureHandled = false;
                core.ProcessFailed += delegate(object s, CoreWebView2ProcessFailedEventArgs e)
                {
                    if (webView != wv || IsDisposed || failureHandled) return;
                    string detail = e.ProcessFailedKind + " (" + e.Reason + ")";
                    if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.GpuProcessExited ||
                        e.ProcessFailedKind == CoreWebView2ProcessFailedKind.UtilityProcessExited)
                    {
                        InputTrace.Write("webview.ancillary-process-failed " + detail);
                        return;
                    }
                    failureHandled = true;
                    coordinator.HandleWebViewCrashed(detail);
                    UpdateTrayPauseText();
                    BeginInvoke(new Action(delegate
                    {
                        if (webView != wv || IsDisposed) return;
                        DetachAndDisposeWebView();
                        fallbackLabel.Text = "界面渲染组件发生异常，映射已安全暂停。\n请关闭窗口后从托盘重新打开。";
                        fallbackHost.BringToFront();
                    }));
                };
                core.WebMessageReceived += async delegate(object s, CoreWebView2WebMessageReceivedEventArgs e)
                {
                    if (webView != wv || !e.Source.StartsWith("https://" + VirtualHost + "/", StringComparison.OrdinalIgnoreCase))
                        return;
                    string raw;
                    try { raw = e.TryGetWebMessageAsString(); }
                    catch (ArgumentException) { return; }
                    string reply = await router.HandleRawAsync(raw);
                    if (!IsDisposed && webView == wv && wv.CoreWebView2 != null)
                        wv.CoreWebView2.PostWebMessageAsString(reply);
                };

                core.Navigate("https://" + VirtualHost + "/index.html");
                webViewReady = true;
                InputTrace.Write("webview.attach ready");
            }
            catch (Exception ex)
            {
                if (!CanAttach(generation)) return true;
                InputTrace.Write("webview.attach failed type=" + ex.GetType().FullName);
                coordinator.AddDiagnostic("error", "webview", "WebView2 初始化失败：" + ex.Message);
                fallbackLabel.Text = "WebView2 界面初始化失败：" + ex.Message + "\n请确认系统已安装 Microsoft Edge WebView2 Runtime。";
                browserExitTask = null;
                DetachAndDisposeWebView();
                fallbackHost.BringToFront();
            }
            return false;
        }

        private void DetachAndDisposeWebView()
        {
            webViewGeneration++;
            coordinator.MacroDraftDirty = false;
            webViewReady = false;
            var wv = webView;
            webView = null;
            if (wv == null) return;
            try
            {
                if (Controls.Contains(wv)) Controls.Remove(wv);
                wv.Dispose();
            }
            catch { }
        }

        private void PushToWeb(string type, object payload)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(delegate { PushToWeb(type, payload); })); } catch { }
                return;
            }
            if (type == "engine/state") UpdateTrayPauseText();
            if (!Visible || !webViewReady || webView == null || webView.CoreWebView2 == null) return;
            try
            {
                string json = router.SerializeMessage(type, payload);
                webView.CoreWebView2.PostWebMessageAsString(json);
            }
            catch { }
        }

        internal bool PauseInputOnError(Exception error) { return coordinator.PauseInputOnError(error); }
        internal void ReleaseInputOnFatalError() { coordinator.ReleaseInputOnFatalError(); }

        internal void DisposeHost()
        {
            coordinator.Dispose();
            DetachAndDisposeWebView();
            if (uiTest && Directory.Exists(userDataFolder))
            {
                try { Directory.Delete(userDataFolder, true); } catch { }
            }
        }

        private void OnClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && coordinator.MacroDraftDirty && !uiTest &&
                MessageBox.Show(this, "当前宏有未保存的更改。确定放弃更改并关闭窗口？", Program.AppDisplayName,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                e.Cancel = true;
                forceExit = false;
                return;
            }
            if (!forceExit && e.CloseReason == CloseReason.UserClosing && !uiTest && !InputTrace.VerboseEnabled)
            {
                e.Cancel = true;
                SaveWindowPlacement();
                coordinator.OnHideToTray();
                Hide();
                // Release Chromium renderer memory while keeping WinForms HWND/RawInput/Hotkey/Tray alive.
                DetachAndDisposeWebView();
                InputTrace.Write("tray.hide webview-detached");
                coordinator.AddDiagnostic("info", "tray", "主窗口已收起至托盘并释放界面渲染进程；输入引擎保持后台待命。");
                return;
            }
            SaveWindowPlacement();
            string blockReason;
            if (e.CloseReason == CloseReason.UserClosing && !coordinator.CanExitCleanly(out blockReason))
            {
                e.Cancel = true;
                forceExit = false;
                RestoreWindow();
                MessageBox.Show(this, blockReason, Program.AppDisplayName);
                return;
            }
            monitor.Stop();
            monitor.Dispose();
            coordinator.Dispose();
            DetachAndDisposeWebView();
            tray.Dispose();
            if (trayMenu != null) trayMenu.Dispose();
            if (traySmallIcon != null && !ReferenceEquals(traySmallIcon, appSmallIcon) && !ReferenceEquals(traySmallIcon, appLargeIcon))
                traySmallIcon.Dispose();
            if (appSmallIcon != null && !ReferenceEquals(appSmallIcon, appLargeIcon))
                appSmallIcon.Dispose();
            if (appLargeIcon != null)
                appLargeIcon.Dispose();
            UnregisterHotKey(Handle, EmergencyHotkeyId);
        }

        protected override void WndProc(ref Message m)
        {
            if (reopenMessage != 0 && (uint)m.Msg == reopenMessage)
            {
                RestoreWindow();
                return;
            }
            if (m.Msg == WM_NCCALCSIZE)
            {
                if (m.WParam != IntPtr.Zero)
                {
                    if (IsZoomed(Handle))
                    {
                        var nc = (NCCALCSIZE_PARAMS)Marshal.PtrToStructure(m.LParam, typeof(NCCALCSIZE_PARAMS));
                        IntPtr mon = MonitorFromWindow(Handle, 2 /* MONITOR_DEFAULTTONEAREST */);
                        var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                        if (mon != IntPtr.Zero && GetMonitorInfo(mon, ref mi))
                        {
                            RECT work = mi.rcWork;
                            if (work.Left == mi.rcMonitor.Left && work.Top == mi.rcMonitor.Top &&
                                work.Right == mi.rcMonitor.Right && work.Bottom == mi.rcMonitor.Bottom)
                            {
                                work.Bottom -= 1;
                            }
                            nc.rgrc0 = work;
                            Marshal.StructureToPtr(nc, m.LParam, false);
                        }
                    }
                    m.Result = IntPtr.Zero;
                    return;
                }
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if (WindowState == FormWindowState.Normal && (int)m.Result == HTCLIENT)
                {
                    int x = (short)(m.LParam.ToInt64() & 0xFFFF);
                    int y = (short)((m.LParam.ToInt64() >> 16) & 0xFFFF);
                    Point pt = PointToClient(new Point(x, y));
                    int edge = Math.Max(6, ResizeBorderPx + 2);
                    int corner = edge * 2;
                    bool left = pt.X <= edge;
                    bool right = pt.X >= ClientSize.Width - edge;
                    bool top = pt.Y <= edge;
                    bool bottom = pt.Y >= ClientSize.Height - edge;

                    if (pt.X <= corner && pt.Y <= corner) m.Result = (IntPtr)HTTOPLEFT;
                    else if (pt.X >= ClientSize.Width - corner && pt.Y <= corner) m.Result = (IntPtr)HTTOPRIGHT;
                    else if (pt.X <= corner && pt.Y >= ClientSize.Height - corner) m.Result = (IntPtr)HTBOTTOMLEFT;
                    else if (pt.X >= ClientSize.Width - corner && pt.Y >= ClientSize.Height - corner) m.Result = (IntPtr)HTBOTTOMRIGHT;
                    else if (left) m.Result = (IntPtr)HTLEFT;
                    else if (right) m.Result = (IntPtr)HTRIGHT;
                    else if (top) m.Result = (IntPtr)HTTOP;
                    else if (bottom) m.Result = (IntPtr)HTBOTTOM;
                }
                return;
            }
            if (m.Msg == WM_DPICHANGED)
            {
                base.WndProc(ref m);
                UpdateResizePadding();
                PushWindowState();
                return;
            }

            if (m.Msg == 0xff) coordinator.OnRawInput(m.LParam, (m.WParam.ToInt64() & 0xFFL) != 0L);
            else if (m.Msg == 0xfe) coordinator.OnRawDeviceChange(m.WParam, m.LParam);
            else if (m.Msg == 0x312 && m.WParam.ToInt32() == EmergencyHotkeyId)
            {
                coordinator.EmergencyStop();
                UpdateTrayPauseText();
            }
            else if (m.Msg == 0x218) coordinator.OnPowerBroadcast(m.WParam.ToInt32());
            base.WndProc(ref m);
        }

        private async Task RunWebViewSelfCheckAsync()
        {
            var totalWatch = Stopwatch.StartNew();
            var watch = Stopwatch.StartNew();
            string domProbe = "0";
            while (watch.ElapsedMilliseconds < 12000)
            {
                if (webViewReady && webView != null && webView.CoreWebView2 != null)
                {
                    domProbe = await webView.CoreWebView2.ExecuteScriptAsync(
                        "document.querySelector('.desktop-workspace[data-active-page=home] .device-home') ? document.body.innerText.length : 0");
                    int textLen;
                    if (Int32.TryParse(domProbe, out textLen) && textLen > 80) break;
                }
                await Task.Delay(150);
            }
            long readyMs = watch.ElapsedMilliseconds;
            bool homeAtStartup = domProbe != "0";
            string navTitle = webViewReady && webView != null && webView.CoreWebView2 != null
                ? await webView.CoreWebView2.ExecuteScriptAsync("document.title")
                : "none";

            // Capture the rendered workspaces and check their actual viewport sizes.
            string shotDir = Path.Combine(Disk.Folder, "screenshots");
            Directory.CreateDirectory(shotDir);
            if (Environment.GetEnvironmentVariable("X11PRO_CAPTURE_RELEASE") == "1")
            {
                try
                {
                    if (!homeAtStartup || !webViewReady || webView == null || webView.CoreWebView2 == null)
                        throw new InvalidOperationException("The installed workspace did not load.");
                    await CaptureReleasePagesAsync(webView.CoreWebView2, shotDir);
                    File.WriteAllText(Path.Combine(Disk.Folder, "webview验证.txt"),
                        "webviewReady=True; version=" + Program.ReleaseVersion + "; releaseScreens=PASS");
                }
                catch (Exception error)
                {
                    File.WriteAllText(Path.Combine(Disk.Folder, "webview验证.txt"), "releaseScreens=FAIL; " + error.Message);
                    Environment.ExitCode = 1;
                }
                forceExit = true;
                Close();
                return;
            }
            string[] tabIds = { "home", "macro", "buttons", "performance", "profiles", "diagnostics" };
            string[] shotNames = { "page-0-home.png", "page-1-macro.png", "page-2-buttons.png", "page-3-perf.png", "page-4-profiles.png", "page-5-diagnostics.png" };
            var overflowResults = new List<string>();
            for (int i = 0; i < tabIds.Length; i++)
            {
                if (webViewReady && webView != null && webView.CoreWebView2 != null)
                {
                    string clickJs = "(function(){ var el=document.querySelector('[data-nav-tab=\"" + tabIds[i] + "\"]'); if(el){ el.click(); return true; } return false; })()";
                    await webView.CoreWebView2.ExecuteScriptAsync(clickJs);
                    await Task.Delay(420);
                    string ov = await webView.CoreWebView2.ExecuteScriptAsync(
                        "(function(){ var d=document.documentElement; return d.scrollWidth + 'x' + d.clientWidth + '/' + d.scrollHeight + 'x' + d.clientHeight; })()");
                    overflowResults.Add(tabIds[i] + "=" + ov.Trim('"'));
                    using (var fs = File.Create(Path.Combine(shotDir, shotNames[i])))
                        await webView.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
                }
            }

            // Capture OS desktop window bounds screenshot for initial state & maximize/restore check
            Activate();
            await Task.Delay(250);
            CaptureWindowScreenShot(Path.Combine(shotDir, "os-window-normal.png"));

            var preMax = Size;
            ToggleMaximize();
            await Task.Delay(450);
            bool maxOk = WindowState == FormWindowState.Maximized && Size.Width >= preMax.Width;
            CaptureWindowScreenShot(Path.Combine(shotDir, "os-window-maximized.png"));
            ToggleMaximize();
            await Task.Delay(350);
            bool restoreSizeOk = WindowState == FormWindowState.Normal;

            // Return to the editor. Test-pad focus and input are exercised by CheckV3ClipboardAsync.
            if (webViewReady && webView != null && webView.CoreWebView2 != null)
            {
                await ClickCssAsync(webView.CoreWebView2, "[data-nav-tab=macro]");
            }

            // 2. Measure only WebView2 processes belonging to this isolated user-data folder.
            await Task.Delay(300);
            var browserProcesses = webViewReady && webView != null
                ? webView.CoreWebView2.Environment.GetProcessInfos().Select(info => info.ProcessId).ToArray()
                : new int[0];
            long hostOpenMb, wvOpenMb;
            int wvOpenCount;
            SampleMemory(browserProcesses, out hostOpenMb, out wvOpenMb, out wvOpenCount);
            string productCheck = await CheckProductPresentationAsync(shotDir);
            string workbenchCheck = await CheckV3WorkbenchAsync(shotDir);
            string diagnosticsCheck = await CheckDiagnosticsAsync(shotDir);
            string v14UxCheck = await CheckV14UxAsync(shotDir);
            string v15Workspace = await CheckV15WorkspaceAsync(shotDir);

            // 3. Verify Hide-to-Tray WebView2 Disposal & Restore
            coordinator.OnHideToTray();
            Hide();
            var exitWait = browserExitTask;
            var exitWatch = Stopwatch.StartNew();
            DetachAndDisposeWebView();
            if (exitWait != null) await Task.WhenAny(exitWait, Task.Delay(BrowserExitTimeoutMs));
            else await Task.Delay(1800);
            await Task.Delay(250);
            long hostTrayMb, wvTrayMb;
            int wvTrayCount;
            SampleMemory(browserProcesses, out hostTrayMb, out wvTrayMb, out wvTrayCount);
            bool browserExitObserved = exitWait != null && exitWait.IsCompleted;
            long browserExitWaitMs = exitWatch.ElapsedMilliseconds;
            bool hookStillReady = coordinator.BuildEngineDto().ready;
            string traySoak = "SKIPPED";
            if (validationTraySeconds > 0 && workbenchCheck.StartsWith("v3Workbench=PASS", StringComparison.Ordinal))
                traySoak = await CheckTraySoakAsync(browserProcesses) ? "PASS" : "FAIL";

            var restoreWatch = Stopwatch.StartNew();
            Show();
            var interruptedAttach = EnsureWebViewAttachedAsync();
            Hide();
            DetachAndDisposeWebView();
            bool wasInterrupted = !interruptedAttach.IsCompleted;
            Show();
            Activate();
            await EnsureWebViewAttachedAsync();
            await interruptedAttach;
            string restoredText = "false";
            while (restoreWatch.ElapsedMilliseconds < 6000)
            {
                if (webViewReady && webView != null && webView.CoreWebView2 != null)
                {
                    restoredText = await webView.CoreWebView2.ExecuteScriptAsync("Boolean(document.querySelector('.desktop-workspace'))");
                    if (restoredText == "true") break;
                }
                await Task.Delay(60);
            }
            long restoreMs = restoreWatch.ElapsedMilliseconds;
            bool draftPreserved = false, crashPaused = false, crashRestored = false, appearanceRestored = false, motionPreferenceRestored = false;
            if (restoredText == "true" && webView != null)
            {
                appearanceRestored = await webView.CoreWebView2.ExecuteScriptAsync("document.documentElement.dataset.theme === 'light'") == "true";
                motionPreferenceRestored = await webView.CoreWebView2.ExecuteScriptAsync(
                    "localStorage.getItem('x11pro.motion') === 'reduce' && document.documentElement.dataset.uiMotion === 'off'") == "true";
                await ClickCssAsync(webView.CoreWebView2, "[data-nav-tab=macro]");
                await RequireDomAsync(webView.CoreWebView2, "document.querySelector('.library-rail')?.getClientRects().length > 0");
                draftPreserved = await CheckMacroDraftAsync();
                // The WebView self-check owns a unique user-data folder and its browser process.
                using (var browser = Process.GetProcessById(checked((int)webView.CoreWebView2.BrowserProcessId)))
                {
                    if (!browser.ProcessName.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Unexpected browser process in WebView2 self-check.");
                    browser.Kill();
                }
                var faultWatch = Stopwatch.StartNew();
                while (webView != null && faultWatch.ElapsedMilliseconds < 5000) await Task.Delay(60);
                crashPaused = webView == null && coordinator.EnginePaused;
                if (crashPaused)
                {
                    await EnsureWebViewAttachedAsync();
                    var recoverWatch = Stopwatch.StartNew();
                    while (webViewReady && webView != null && recoverWatch.ElapsedMilliseconds < 6000)
                    {
                        if (await webView.CoreWebView2.ExecuteScriptAsync("Boolean(document.querySelector('.desktop-workspace'))") == "true")
                        {
                            crashRestored = coordinator.EnginePaused;
                            break;
                        }
                        await Task.Delay(60);
                    }
                }
            }

            string report = "webviewReady=" + webViewReady +
                "; readyMs=" + readyMs +
                "; domTextLen=" + domProbe +
                "; homeAtStartup=" + homeAtStartup +
                "; title=" + navTitle +
                "; windowBounds=" + Width + "x" + Height +
                "; dpi=" + CurrentDpi +
                "; maximizeOk=" + maxOk +
                "; restoreNormalOk=" + restoreSizeOk +
                "; viewportAudit=" + String.Join(",", overflowResults.ToArray()) +
                "; macrosLoaded=" + coordinator.BuildSnapshot().macros.Count +
                "; hostOpenMb=" + hostOpenMb +
                "; webviewChildOpenMb=" + wvOpenMb + " (procs=" + wvOpenCount + ")" +
                "; hostTrayMb=" + hostTrayMb +
                "; webviewChildTrayMb=" + wvTrayMb + " (procs=" + wvTrayCount + ")" +
                "; browserExitObserved=" + browserExitObserved +
                "; browserExitWaitMs=" + browserExitWaitMs +
                "; hookReadyInTray=" + hookStillReady +
                "; traySoak=" + traySoak +
                "; restoreMs=" + restoreMs +
                "; attachInterrupted=" + wasInterrupted +
                "; restoredOk=" + restoredText +
                "; draftPreserved=" + draftPreserved +
                "; appearanceRestored=" + appearanceRestored +
                "; motionPreferenceRestored=" + motionPreferenceRestored +
                "; crashPaused=" + crashPaused +
                "; crashRestored=" + crashRestored +
                "; totalCheckMs=" + totalWatch.ElapsedMilliseconds + "; " + workbenchCheck + "; " + diagnosticsCheck +
                "; " + productCheck + "; " + v14UxCheck + "; " + v15Workspace;
            Directory.CreateDirectory(Disk.Folder);
            File.WriteAllText(Path.Combine(Disk.Folder, "webview验证.txt"), report);
            bool lifecyclePassed = homeAtStartup && maxOk && restoreSizeOk && browserExitObserved && hookStillReady &&
                restoredText == "true" && draftPreserved && appearanceRestored && motionPreferenceRestored && crashPaused && crashRestored &&
                (validationTraySeconds == 0 || traySoak == "PASS");
            if (!lifecyclePassed || !workbenchCheck.StartsWith("v3Workbench=PASS", StringComparison.Ordinal) ||
                diagnosticsCheck != "diagnostics=PASS" || productCheck != "product=PASS" || v14UxCheck != "v14Ux=PASS" ||
                v15Workspace != "v15Workspace=PASS")
                Environment.ExitCode = 1;
            forceExit = true;
            Close();
        }

        private void CaptureWindowScreenShot(string path)
        {
            try
            {
                if (Width <= 0 || Height <= 0 || !IsHandleCreated) return;
                using (var bmp = new Bitmap(Width, Height))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        IntPtr hdc = g.GetHdc();
                        bool ok = PrintWindow(Handle, hdc, 2 /* PW_RENDERFULLCONTENT */);
                        g.ReleaseHdc(hdc);
                        if (!ok) return;
                    }
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex)
            {
                coordinator.AddDiagnostic("warn", "screenshot", "窗口截图失败：" + ex.Message);
            }
        }

        private async Task<bool> CheckMacroDraftAsync()
        {
            var core = webView.CoreWebView2;
            string nameInput = "document.querySelector('input[placeholder^=输入宏名称]')";
            if (await core.ExecuteScriptAsync(
                "(function(){ var input=" + nameInput + "; if (!input) return false;" +
                "Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(input,'隔离草稿');" +
                "input.dispatchEvent(new Event('input',{bubbles:true})); return true; })()") != "true") return false;
            await Task.Delay(150);
            if (!coordinator.MacroDraftDirty) return false;
            await core.ExecuteScriptAsync("document.querySelector('[data-nav-tab=home]').click()");
            await Task.Delay(150);
            await SetV3AppearanceAsync(core, "graphite");
            await core.ExecuteScriptAsync("document.querySelector('[data-nav-tab=macro]').click()");
            await SetV3AppearanceAsync(core, "light");
            return await core.ExecuteScriptAsync(nameInput + "?.value === '隔离草稿'") == "true";
        }

        private static void SampleMemory(int[] browserProcesses, out long hostMb, out long childWvMb, out int childCount)
        {
            using (var self = Process.GetCurrentProcess()) hostMb = self.PrivateMemorySize64 / (1024 * 1024);
            long bytes = 0;
            childCount = 0;
            foreach (int pid in browserProcesses)
            {
                try
                {
                    using (var process = Process.GetProcessById(pid))
                    {
                        if (process.HasExited) continue;
                        bytes += process.WorkingSet64;
                        childCount++;
                    }
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            }
            childWvMb = bytes / (1024 * 1024);
        }

        private void ApplyDarkChrome()
        {
            int dark = 1;
            int corner = 2; // DWMWCP_ROUND on Windows 11
            int border = ColorTranslator.ToWin32(DwmBorderColor);
            DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
            try { DwmSetWindowAttribute(Handle, 33, ref corner, sizeof(int)); } catch { }
            try { DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int)); } catch { }
            var margins = new MARGINS { cxLeftWidth = 0, cxRightWidth = 0, cyTopHeight = 1, cyBottomHeight = 0 };
            try { DwmExtendFrameIntoClientArea(Handle, ref margins); } catch { }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS { public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct NCCALCSIZE_PARAMS
        {
            public RECT rgrc0, rgrc1, rgrc2;
            public IntPtr lppos;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);
        [DllImport("user32.dll")] private static extern bool EnableMenuItem(IntPtr hMenu, uint uIDEnableItem, uint uEnable);
        [DllImport("user32.dll")] private static extern int TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint keys);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
    }
}
