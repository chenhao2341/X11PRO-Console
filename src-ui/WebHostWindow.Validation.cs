using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace X11App
{
    internal sealed partial class WebHostWindow
    {
        private static readonly JavaScriptSerializer ValidationJson = new JavaScriptSerializer();

        private async Task<bool> CheckTraySoakAsync(int[] browserProcesses)
        {
            long duration = validationTraySeconds * 1000L;
            var watch = Stopwatch.StartNew();
            string file = Path.Combine(Disk.Folder, "tray-soak.csv");
            using (var output = File.CreateText(file))
            using (var process = Process.GetCurrentProcess())
            {
                output.WriteLine("elapsed_ms,cpu_ms,private_bytes,working_set_bytes,handles,threads,webview_processes,hook_ready,release_pending");
                while (true)
                {
                    process.Refresh();
                    var state = coordinator.BuildEngineDto();
                    long hostMb, webviewMb;
                    int webviewProcesses;
                    SampleMemory(browserProcesses, out hostMb, out webviewMb, out webviewProcesses);
                    output.WriteLine(String.Join(",", new[] {
                        watch.ElapsedMilliseconds.ToString(), ((long)process.TotalProcessorTime.TotalMilliseconds).ToString(),
                        process.PrivateMemorySize64.ToString(), process.WorkingSet64.ToString(), process.HandleCount.ToString(),
                        process.Threads.Count.ToString(), webviewProcesses.ToString(), state.ready.ToString(), state.releasePending.ToString()
                    }));
                    output.Flush();
                    if (Visible || webView != null || webviewProcesses != 0 || !state.ready || state.releasePending) return false;
                    long remaining = duration - watch.ElapsedMilliseconds;
                    if (remaining <= 0) return true;
                    await Task.Delay((int)Math.Min(30000, remaining));
                }
            }
        }

        private async Task<string> CheckV3WorkbenchAsync(string shotDir)
        {
            if (!webViewReady || webView == null || webView.CoreWebView2 == null) return "v3Workbench=NO_WEBVIEW";
            var core = webView.CoreWebView2;
            var prior = coordinator.BuildSnapshot();
            var name = "工作台验收 " + Guid.NewGuid().ToString("N").Substring(0, 6);
            var profileName = prior.engine.selectedProfileName;
            var stage = "启动";
            Exception failure;
            try
            {
                stage = "主界面、导航和外观切换";
                await CheckV3AppearanceAsync(core, shotDir);

                stage = "打开快速编辑";
                await ClickCssAsync(core, "[data-nav-tab=macro]");
                await RequireDomAsync(core, "document.querySelector('[data-editor-view=quick] input[aria-label=宏名称]')");
                await RequireDomAsync(core, "document.querySelector('.macro-library-scroll')");

                stage = "宏包管理与撤回";
                await CheckPackManagerAsync(core, shotDir);

                stage = "宏工作台分区折叠";
                await CheckV3MacroDisclosuresAsync(core, shotDir);

                stage = "标题栏与缩放";
                await CheckV3CaptionAsync(core, shotDir);

                await ClickTextAsync(core, "新建");

                stage = "保存真实动作";
                await SetInputAsync(core, "input[aria-label=宏名称]", name);
                await ClickTextAsync(core, "文本编辑");
                var actions = new[] { "按键 Ctrl+C", "等待 150", "按键 Ctrl+V", "等待 250", "按键 End", "等待 350", "按下 Shift", "松开 Shift" };
                await SetInputAsync(core, "textarea[aria-label=动作文本]", String.Join("\n", actions));
                await core.ExecuteScriptAsync("window.dispatchEvent(new KeyboardEvent('keydown',{key:'s',ctrlKey:true,bubbles:true,cancelable:true}))");
                await WaitForSnapshotAsync(() => coordinator.BuildSnapshot().macros.Any(item => item.name == name && item.lines.SequenceEqual(actions)));
                await RequireDomAsync(core, "!document.querySelector('[aria-label=宏名称]')?.disabled");
                await ClickTextAsync(core, "快速编辑");
                await RequireDomAsync(core, "document.querySelectorAll('[data-action-row]').length === 8");
                await ClickCssAsync(core, "[aria-label=查找动作]");
                await SetInputAsync(core, "[aria-label=查找动作文本]", "等待");
                await core.ExecuteScriptAsync("document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true,cancelable:true}))");
                await RequireDomAsync(core, "document.querySelector('[aria-label=\"选择动作 2 等待 150\"]')?.getAttribute('aria-pressed') === 'true'");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "macro-action-find.png"));
                await core.ExecuteScriptAsync("document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true,cancelable:true}))");
                await RequireDomAsync(core, "!document.querySelector('#macro-action-find') && document.activeElement.matches('[aria-label=查找动作]')");
                await core.ExecuteScriptAsync(@"(() => {
                    const action = document.querySelector('[aria-label=""选择动作 2 等待 150""]');
                    action.focus();
                    action.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowDown',bubbles:true,cancelable:true}));
                })()");
                await RequireDomAsync(core, "document.activeElement.getAttribute('aria-label') === '选择动作 3 按键 Ctrl+V' && " +
                    "document.activeElement.getAttribute('aria-pressed') === 'true'");
                await RequireDomAsync(core, "!document.querySelector('.desktop-notice > div')", 4400);
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "page-1-macro.png"));

                stage = "高级时间轴与检查器";
                await ClickTextAsync(core, "高级时间轴");
                await RequireDomAsync(core, "document.querySelector('[aria-label=累计等待时间轴]') && document.querySelector('[aria-label=调整动作属性栏宽度]')");
                await ClickCssAsync(core, "button[aria-label^='定位动作 2 ']");
                await RequireDomAsync(core, "document.querySelector('#inspector-action')?.value === '等待 150'");
                await SetInputAsync(core, "#inspector-action", "等待 200");
                await ClickTextAsync(core, "应用到草稿");
                await RequireDomAsync(core, "document.querySelector('[aria-label=\"选择动作 2 等待 200\"]')?.getAttribute('aria-pressed') === 'true'");
                await ClickTextAsync(core, "保存宏");
                actions[1] = "等待 200";
                await WaitForSnapshotAsync(() => coordinator.BuildSnapshot().macros.Any(item => item.name == name && item.lines.SequenceEqual(actions)));
                var saved = Disk.Read<Preferences>(Disk.Config);
                saved.Validate();
                if (!saved.Macros.Any(item => item.Name == name && item.Lines.SequenceEqual(actions)))
                    throw new InvalidOperationException("宏保存后未在隔离配置文件中找到。");
                if (prior.macros.Any(old => !coordinator.BuildSnapshot().macros.Any(current =>
                    current.name == old.name && current.lines.SequenceEqual(old.lines))))
                    throw new InvalidOperationException("保存后原有宏的名称或动作发生变化。");
                await RequireDomAsync(core, "document.querySelector('#inspector-action')?.value === '等待 200'");
                await RequireDomAsync(core, "!document.querySelector('.desktop-notice > div')", 4400);
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "page-1b-macro-timeline.png"));

                stage = "宏工作台文字对比度";
                await CheckV3MacroContrastAsync(core, shotDir);

                stage = "命令面板与真实绑定";
                await core.ExecuteScriptAsync("window.dispatchEvent(new KeyboardEvent('keydown',{key:'k',ctrlKey:true,bubbles:true,cancelable:true}))");
                await RequireDomAsync(core, "document.querySelector('input[placeholder=查找命令或宏]') === document.activeElement");
                await core.ExecuteScriptAsync("document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}))");
                await RequireDomAsync(core, "!document.querySelector('input[placeholder=查找命令或宏]')");
                await ClickCssAsync(core, "[data-nav-tab=buttons]");
                await RequireDomAsync(core, "document.querySelector('.hardware-studio-product img')?.naturalWidth > 0");
                await ClickCssAsync(core, "[data-binding-slot='1']");
                await SetInputAsync(core, "input[aria-label=搜索可绑定的宏]", name);
                await ClickCssAsync(core, "button[aria-label=" + ValidationJson.Serialize("绑定宏 " + name) + "]");
                await WaitForSnapshotAsync(() => coordinator.BuildSnapshot().profiles.Any(item => item.name == profileName && item.bindings[1] == name));
                if (!Disk.Read<Preferences>(Disk.Config).Profiles.Any(item => item.Name == profileName && item.Bindings[1] == name))
                    throw new InvalidOperationException("槽位绑定未保存到隔离配置。");
                await RequireDomAsync(core, "document.querySelector('[data-current-binding]')?.textContent === " + ValidationJson.Serialize(name));
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "page-2-buttons.png"));

                stage = "窗口最小化";
                await ClickCssAsync(core, "button[aria-label=最小化]");
                await WaitForSnapshotAsync(() => WindowState == FormWindowState.Minimized);
                WindowState = FormWindowState.Normal;
                await WaitForSnapshotAsync(() => WindowState == FormWindowState.Normal);

                stage = "真实硬件只读";
                await coordinator.RefreshDeviceAsync(false);
                var device = coordinator.BuildDeviceDto();
                string dpiStageSelection = "SKIPPED_NO_WRITABLE_DEVICE";
                await ClickCssAsync(core, "[data-nav-tab=performance]");
                await RequireDomAsync(core, "document.querySelector('.performance-root')");
                string pollingSelection = device.connected ? "READ_ONLY" : "UNAVAILABLE";
                if (device.connected && device.dpis.Length > 0)
                {
                    await RequireDomAsync(core, "document.querySelectorAll('.dpi-stage-overview button').length === " + device.dpis.Length);
                    const string applyDpi = "document.querySelector('[data-dpi-apply]')";
                    string currentRate = "document.querySelector('[data-polling-rate=\"" + device.hertz + "\"][data-polling-confirmed=true]')";
                    await RequireDomAsync(core, "document.querySelectorAll('[data-polling-rate]').length === 4 && " + currentRate);
                    const string pendingDpi = "document.querySelector('[data-dpi-pending]')";
                    const string settledDpi = "Array.from(document.querySelectorAll('.dpi-settings-row,[data-dpi-apply]'))" +
                        ".every(e=>e.getAnimations().every(a=>a.playState!=='running'))";
                    string activeDpi = "document.querySelector('[data-dpi-active]')?.dataset.dpiActive === '" + device.activeStage + "'";
                    string confirmedDpi = "document.querySelector('[data-dpi-active]')?.textContent.trim() === '" +
                        device.dpis[device.activeStage] + " DPI'";
                    await RequireDomAsync(core, activeDpi + " && " + confirmedDpi + " && " + applyDpi + "?.disabled && " + settledDpi);
                    await RequireDomAsync(core, "!document.querySelector('.desktop-notice > div')", 4400);
                    await CaptureWebViewAsync(core, Path.Combine(shotDir, "dpi-confirmed.png"));
                    if (device.canWrite)
                    {
                        string adjustment = device.dpis[0] == 12000 ? "减少" : "增加";
                        await ClickCssAsync(core, "button[aria-label='" + adjustment + "第 1 档 DPI']");
                        await RequireDomAsync(core, "document.querySelector('input[aria-label=\"第 1 档 DPI\"]')?.value !== '" +
                            device.dpis[0] + "' && !" + pendingDpi);
                        await ClickTextAsync(core, "撤销更改");
                        string arrowKey = device.dpis[0] == 12000 ? "ArrowLeft" : "ArrowRight";
                        int steppedDpi = device.dpis[0] + (arrowKey == "ArrowLeft" ? -100 : 100);
                        if (device.dpis[0] % 100 == 0)
                        {
                            await core.ExecuteScriptAsync("document.querySelector('[role=slider][aria-label=\"调整第 1 档 DPI\"]')?.dispatchEvent(" +
                                "new KeyboardEvent('keydown',{key:'" + arrowKey + "',bubbles:true,cancelable:true}));");
                            await RequireDomAsync(core, "document.querySelector('input[aria-label=\"第 1 档 DPI\"]')?.value === '" + steppedDpi + "'" +
                                " && document.querySelector('[role=slider][aria-label=\"调整第 1 档 DPI\"]')?.getAttribute('aria-valuenow') === '" + steppedDpi + "'");
                            await ClickTextAsync(core, "撤销更改");
                        }
                        int requestedRate = device.hertz == 1000 ? 125 : 1000;
                        string rateSelector = "[data-polling-rate=\"" + requestedRate + "\"]";
                        await ClickCssAsync(core, rateSelector);
                        await RequireDomAsync(core, "document.querySelector('" + rateSelector + "')?.getAttribute('aria-pressed') === 'true' && " +
                            currentRate + " && !" + applyDpi + ".disabled");
                        await ClickTextAsync(core, "撤销更改");
                        await RequireDomAsync(core, currentRate + "?.getAttribute('aria-pressed') === 'true' && " + applyDpi + ".disabled");
                        if (coordinator.BuildDeviceDto().hertz != device.hertz)
                            throw new InvalidOperationException("回报率草稿未应用时改变了设备状态。");
                        pollingSelection = "PASS";
                        if (device.dpis.Length > 1)
                        {
                            int requested = device.activeStage == 1 ? 0 : 1;
                            string selection = "button[data-dpi-stage='" + requested + "']";
                            string pending = pendingDpi + "?.dataset.dpiPending === '" + requested + "' && !" + applyDpi + ".disabled";
                            await ClickCssAsync(core, selection);
                            await RequireDomAsync(core, pending + " && " + activeDpi + " && " + confirmedDpi + " && " + settledDpi);
                            await CaptureWebViewAsync(core, Path.Combine(shotDir, "dpi-pending.png"));
                            await ClickTextAsync(core, "撤销更改");
                            await RequireDomAsync(core, "!" + pendingDpi + " && " + applyDpi + ".disabled");
                            await ClickCssAsync(core, ".dpi-settings-row:nth-child(" + (requested + 1) + ") > button");
                            await RequireDomAsync(core, pending + " && " + activeDpi);
                            await ClickCssAsync(core, "button[data-dpi-stage='" + device.activeStage + "']");
                            await RequireDomAsync(core, "!" + pendingDpi + " && " + applyDpi + ".disabled");
                            var unchanged = coordinator.BuildDeviceDto();
                            if (unchanged.activeStage != device.activeStage || unchanged.hertz != device.hertz ||
                                !unchanged.dpis.SequenceEqual(device.dpis))
                                throw new InvalidOperationException("选择待切换档位后，硬件读回参数发生变化。");
                            dpiStageSelection = "PASS";
                        }
                    }
                }

                stage = "暂停和紧急停止";
                if (!coordinator.EnginePaused) await ClickTextAsync(core, "暂停映射");
                await WaitForSnapshotAsync(() => coordinator.EnginePaused);
                await ClickTextAsync(core, "启用映射");
                await WaitForSnapshotAsync(() => !coordinator.EnginePaused);
                await ClickTextAsync(core, "紧急停止");
                await WaitForSnapshotAsync(() => coordinator.EnginePaused && !coordinator.BuildEngineDto().releasePending);

                stage = "隔离 XML 往返";
                var cfg = Disk.Read<Preferences>(Disk.Config);
                var roundTripPath = Path.Combine(Disk.Folder, "round-trip.xml");
                Disk.Save(roundTripPath, cfg);
                var roundTrip = Disk.Read<Preferences>(roundTripPath);
                roundTrip.Validate();
                if (!roundTrip.Macros.Any(item => item.Name == name && item.Lines.SequenceEqual(actions)) ||
                    !roundTrip.Profiles.Any(item => item.Name == profileName && item.Bindings[1] == name) || !File.Exists(Disk.Config + ".bak"))
                    throw new InvalidOperationException("配置备份或 XML 往返不完整。");

                stage = "普通桌面复制粘贴";
                string clipboard = await CheckV3ClipboardAsync(core);
                stage = "工作台外观";
                await SetV3AppearanceAsync(core, "light");
                await ClickCssAsync(core, "[data-nav-tab=buttons]");
                await RequireDomAsync(core, "document.querySelector('.desktop-workspace[data-active-page=buttons] .hardware-stage')?.getClientRects().length > 0");
                await RequireDomAsync(core, "!document.querySelector('.desktop-notice > div')", 4400);
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "appearance-light-buttons.png"));
                return "v3Workbench=PASS; originalMacros=" + prior.macros.Count +
                    "; originalProfiles=" + prior.profiles.Count + "; quick=true; timeline=true; saveAndBind=true; commandFocus=true" +
                    "; minimizeRestore=true; captionScaled=true; pauseAndEmergency=true; xmlRoundTrip=true; clipboard=" + clipboard +
                    "; hardwareConnected=" + device.connected + "; hardwareConnection=" + device.connectionKind +
                    "; hardwareDpi=" + String.Join(",", device.dpis) + "; hardwareHertz=" + device.hertz +
                    "; hardwareActiveStage=" + (device.connected ? (device.activeStage + 1).ToString() : "UNAVAILABLE") +
                    "; dpiStageSelection=" + dpiStageSelection + "; pollingSelection=" + pollingSelection + "; appVersion=" + Program.ReleaseVersion +
                    "; appearance=PASS; disclosures=PASS; macroContrast=PASS; packPreviewCompareUndo=PASS";
            }
            catch (Exception ex) { failure = ex; }

            if (webViewReady && webView != null)
            {
                try { await CaptureWebViewAsync(core, Path.Combine(shotDir, "workbench-validation-failure.png")); }
                catch (Exception) { }
            }
            return "v3Workbench=FAIL; phase=" + stage + "; detail=" + failure.Message.Replace('\n', ' ').Replace('\r', ' ');
        }

        private async Task<string> CheckProductPresentationAsync(string shotDir)
        {
            if (!webViewReady || webView == null || webView.CoreWebView2 == null) return "product=NO_WEBVIEW";
            var core = webView.CoreWebView2;
            const string figure = "document.querySelector('.home-device-figure')";
            const string image = "document.querySelector('.home-stage-image')";
            const string connection = ".device-home .home-connection";
            const string escape = "document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true,cancelable:true}))";
            const string emulatedMotion = "{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"no-preference\"}]}";
            const string emulatedReduced = "{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"reduce\"}]}";
            string[] colors = { "black", "white", "orange" };
            string[] themes = { "black", "light", "graphite" };
            string result;
            try
            {
                await ClickCssAsync(core, "[data-nav-tab=home]");
                await core.ExecuteScriptAsync("document.querySelector(" + ValidationJson.Serialize(connection) + ").focus()");
                await ClickCssAsync(core, connection);
                await RequireDomAsync(core, "document.querySelectorAll('[data-connection-details] dt').length === 3");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "connection-details.png"));
                await core.ExecuteScriptAsync(escape);
                await RequireDomAsync(core, "!document.querySelector('[data-connection-details]') && document.activeElement.matches('.home-connection')");

                await core.CallDevToolsProtocolMethodAsync("Emulation.setFocusEmulationEnabled", "{\"enabled\":true}");
                await core.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia", emulatedMotion);
                await core.ExecuteScriptAsync("window.dispatchEvent(new Event('focus'))");
                await RequireDomAsync(core, figure + "?.dataset.motion === 'true'");
                const string movePointer = @"(() => {
                    const stage = document.querySelector('.home-device-figure');
                    const box = stage.getBoundingClientRect();
                    stage.dispatchEvent(new PointerEvent('pointermove', {bubbles:true, pointerType:'mouse',
                        clientX:box.left + box.width * .85, clientY:box.top + box.height * .25}));
                })()";
                await core.ExecuteScriptAsync(movePointer);
                await RequireDomAsync(core, image + "?.style.transform.includes('rotateY')");
                await core.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia", emulatedReduced);
                await RequireDomAsync(core, figure + "?.dataset.motion === 'false' && getComputedStyle(" + image + ").transform === 'none'");
                await core.ExecuteScriptAsync(movePointer);
                await Task.Delay(150);
                await RequireDomAsync(core, "getComputedStyle(" + image + ").transform === 'none'");

                for (int index = 0; index < colors.Length; index++)
                {
                    await SetV3AppearanceAsync(core, themes[index]);
                    await ClickCssAsync(core, ".device-home [data-color=" + colors[index] + "]");
                    await RequireDomAsync(core, image + "?.naturalWidth === 1024 && " +
                        image + ".getAttribute('src').endsWith('/" + colors[index] + "-angle.webp')");
                    await CaptureWebViewAsync(core, Path.Combine(shotDir, "home-product-" + colors[index] + ".png"));
                }
                await SetV3AppearanceAsync(core, "black");

                await ClickCssAsync(core, "[data-nav-tab=buttons]");
                await RequireDomAsync(core, "document.querySelector('.hardware-studio-product img')?.naturalWidth === 480");
                const string pin = ".hardware-pin[aria-label='热区 前进侧键']";
                await ClickCssAsync(core, pin);
                await RequireDomAsync(core, "document.querySelector(" + ValidationJson.Serialize(pin) + ")?.getAttribute('aria-pressed') === 'true' && " +
                    "document.querySelectorAll('.hardware-callout-lines [data-selected=true]').length === 1");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "binding-hotspot.png"));
                await ClickTextAsync(core, "产品图");
                await ClickCssAsync(core, "button[aria-label=放大产品图]");
                await RequireDomAsync(core, "Number.parseInt(document.querySelector('[aria-label=缩放比例]')?.textContent) > 100");
                await ClickCssAsync(core, ".hardware-footnote [data-color=white]");
                await RequireDomAsync(core, "document.querySelector('.product-detail-image img')?.getAttribute('src').endsWith('/white-angle.webp') && " +
                    "Number.parseInt(document.querySelector('[aria-label=缩放比例]')?.textContent) > 100");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "binding-product-zoom.png"));
                await ClickCssAsync(core, "button[aria-label=重置产品图]");
                await RequireDomAsync(core, "document.querySelector('[aria-label=缩放比例]')?.textContent === '100%'");
                await ClickTextAsync(core, "按键图");
                await ClickCssAsync(core, ".hardware-footnote [data-color=orange]");
                result = "product=PASS";
            }
            catch (Exception error) { result = "product=FAIL " + error.Message; }
            if (result != "product=PASS")
            {
                try { await CaptureWebViewAsync(core, Path.Combine(shotDir, "product-validation-failure.png")); }
                catch (Exception) { }
            }
            try
            {
                await core.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia", "{\"features\":[]}");
                await core.CallDevToolsProtocolMethodAsync("Emulation.setFocusEmulationEnabled", "{\"enabled\":false}");
                await core.ExecuteScriptAsync("window.dispatchEvent(new Event('blur'))");
            }
            catch (Exception error) { return result + " · failed to restore emulation: " + error.Message; }
            return result;
        }

        private async Task<string> CheckDiagnosticsAsync(string shotDir)
        {
            if (!webViewReady || webView == null || webView.CoreWebView2 == null) return "diagnostics=NO_WEBVIEW";
            var core = webView.CoreWebView2;
            try
            {
                await ClickCssAsync(core, "[data-nav-tab=diagnostics]");
                var initialTheme = ValidationJson.Deserialize<string>(await core.ExecuteScriptAsync("document.documentElement.dataset.theme"));
                await RequireDomAsync(core, "(() => { const text = document.querySelector('[data-diagnostics-uptime]')?.textContent;" +
                    "return text && text !== '—' && text !== '0 秒' && document.querySelector('.diag-page h1')?.textContent === '运行诊断'; })()");
                await ClickTextAsync(core, "通信记录");
                await ClickTextAsync(core, "标记刚才的异常");
                await RequireDomAsync(core, "document.querySelector('.device-history-dialog summary')?.textContent.includes('采集中')");
                await ClickCssAsync(core, ".device-history-dialog summary");
                await RequireDomAsync(core, "document.querySelector('.device-history-dialog details')?.textContent.includes('标记 ·')");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "incident.png"));
                await ClickCssAsync(core, ".device-history-dialog [aria-label=关闭弹窗]");
                await RequireDomAsync(core, "!document.querySelector('.device-history-dialog')");
                await ClickTextAsync(core, "标记提示音");
                await SetInputAsync(core, ".diag-search input", "提示音");
                await RequireDomAsync(core, "document.querySelectorAll('.diag-event').length === 1 && " +
                    "document.querySelector('.diag-event')?.textContent.includes('已标记')");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "diagnostics-filtered.png"));

                await SetInputAsync(core, ".diag-search input", "");
                await OpenV3MenuAsync(core, "button[aria-label=日志级别]");
                await ClickCssAsync(core, "[role=option]:last-child");
                await RequireDomAsync(core, "document.querySelector('[aria-label=日志级别]')?.textContent.includes('错误') && " +
                    "Array.from(document.querySelectorAll('.diag-event')).every(e => e.dataset.level === 'error')");
                await OpenV3MenuAsync(core, "button[aria-label=日志级别]");
                await ClickCssAsync(core, "[role=option]:first-child");
                await RequireDomAsync(core, "document.querySelectorAll('.diag-event').length > 1");

                await core.ExecuteScriptAsync("document.querySelector('.diag-search input').focus(); " +
                    "document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'k',ctrlKey:true,bubbles:true,cancelable:true}));");
                await RequireDomAsync(core, "document.activeElement.matches('[cmdk-input]')");
                await core.ExecuteScriptAsync("document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true,cancelable:true}))");
                await RequireDomAsync(core, "document.activeElement.matches('.diag-search input')");

                await OpenV3MenuAsync(core, "button[aria-label=切换外观]");
                await ClickCssAsync(core, "[role=menuitemradio][data-color-option=white]");
                await RequireDomAsync(core, "localStorage.getItem('x11pro.productColor') === 'white'");
                await OpenV3MenuAsync(core, "button[aria-label=切换外观]");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "appearance-preferences.png"));
                await ClickCssAsync(core, "[role=menuitemradio][data-color-option=orange]");
                await RequireDomAsync(core, "localStorage.getItem('x11pro.productColor') === 'orange'");

                foreach (string appearance in new[] { "light", "graphite", "black" })
                {
                    await SetV3AppearanceAsync(core, appearance);
                    await RequireDomAsync(core, "(() => {const p=document.querySelector('.diag-page');return p.scrollWidth <= p.clientWidth + 1;})()");
                    await RequireDomAsync(core, @"(() => {
                        if (!matchMedia('(max-width:790px)').matches) return true;
                        const events = document.querySelector('.diag-event-panel');
                        const details = [...document.querySelectorAll('.diag-overview > section')];
                        return details.length > 0 &&
                            details.every(section => section.getBoundingClientRect().bottom <= events.getBoundingClientRect().top + 1);
                    })()");
                    await CaptureWebViewAsync(core, Path.Combine(shotDir, "diagnostics-" + appearance + ".png"));
                    if (appearance == "light" && await core.ExecuteScriptAsync("matchMedia('(max-width:790px)').matches") == "true")
                    {
                        await core.ExecuteScriptAsync("document.querySelector('.diag-event-panel').scrollIntoView({block:'start',behavior:'instant'})");
                        await RequireDomAsync(core, @"(() => {
                            const page = document.querySelector('.diag-page');
                            const filter = document.querySelector('.diag-search input').getBoundingClientRect();
                            const view = page.getBoundingClientRect();
                            return filter.top >= view.top && filter.bottom <= view.bottom;
                        })()");
                        await CaptureWebViewAsync(core, Path.Combine(shotDir, "diagnostics-compact-events.png"));
                        await core.ExecuteScriptAsync("document.querySelector('.diag-page').scrollTo(0,0)");
                    }
                }
                await SetV3AppearanceAsync(core, initialTheme);
                File.WriteAllText(Path.Combine(Disk.Folder, "diagnostic-report.txt"), coordinator.BuildDiagnosticReport());
                return "diagnostics=PASS";
            }
            catch (Exception error) { return "diagnostics=FAIL " + error.Message; }
        }

        private static async Task CheckV3MacroDisclosuresAsync(CoreWebView2 core, string shotDir)
        {
            const string runPanel = "document.querySelector('.macro-workbench[data-run-open=true] [aria-label=运行方式]')";
            const string testPad = "document.querySelector('textarea[aria-label=录制与试运行测试区]')";
            await RequireDomAsync(core, "!" + runPanel + " && !" + testPad + " && !document.querySelector('input[aria-label=宏分类]')");
            await ClickCssAsync(core, "button[aria-label=运行与绑定]");
            await RequireDomAsync(core, runPanel + " && document.querySelector('.run-rail')?.getAnimations().every(a=>a.playState!=='running')");
            await CaptureWebViewAsync(core, Path.Combine(shotDir, "macro-run-panel.png"));
            await ClickCssAsync(core, "button[aria-label=收起运行与绑定]");
            await RequireDomAsync(core, "!" + runPanel);

            await ClickTextAsync(core, "编辑选项");
            await RequireDomAsync(core, "document.querySelector('input[aria-label=宏分类]') && document.querySelector('[aria-label=插入位置]')");
            await ClickTextAsync(core, "编辑选项");
            await RequireDomAsync(core, "!document.querySelector('input[aria-label=宏分类]')");
            await ClickTextAsync(core, "按分类筛选");
            await RequireDomAsync(core, "document.querySelector('.library-filters[data-state=open] [role=combobox]')");
            await ClickTextAsync(core, "按分类筛选");

            await OpenV3MenuAsync(core, "button[aria-label=添加动作]");
            await ClickCssAsync(core, "[role=menuitem][data-macro-action=等待]");
            await RequireDomAsync(core, "document.querySelector('[role=dialog][data-state=open]')");
            await ClickCssAsync(core, "[role=dialog] button[aria-label=关闭弹窗]");
            await RequireDomAsync(core, "!document.querySelector('[role=dialog]')");
        }

        private static async Task CheckV3MacroContrastAsync(CoreWebView2 core, string shotDir)
        {
            const string contrast = @"(() => {
                const main = document.querySelector('.macro-main');
                const row = main.querySelector('[data-action-selected]');
                const context = document.createElement('canvas').getContext('2d');
                const luminance = color => {
                    context.clearRect(0,0,1,1); context.fillStyle = color; context.fillRect(0,0,1,1);
                    return [...context.getImageData(0,0,1,1).data].slice(0,3).map(v => v/255)
                        .map(v => v <= .04045 ? v/12.92 : ((v+.055)/1.055)**2.4)
                        .reduce((s,v,i) => s + v * [.2126,.7152,.0722][i], 0);
                };
                const pairs = [
                    [main.querySelector('input[aria-label=宏名称]'), main],
                    [row?.querySelector('.macro-wait-value'), row],
                    [main.querySelector('#inspector-action'), main.querySelector('#inspector-action')],
                    [main.querySelector('.macro-summary'), main],
                ];
                return pairs.every(([text, surface]) => {
                    if (!text || !surface) return false;
                    const a = luminance(getComputedStyle(text).color);
                    const b = luminance(getComputedStyle(surface).backgroundColor);
                    return (Math.max(a,b)+.05)/(Math.min(a,b)+.05) >= 4.5;
                });
            })()";
            foreach (string appearance in new[] { "light", "graphite", "black" })
            {
                await SetV3AppearanceAsync(core, appearance);
                await RequireDomAsync(core, contrast);
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "appearance-" + appearance + "-macro.png"));
            }
        }

        private static async Task CaptureReleasePagesAsync(CoreWebView2 core, string shotDir)
        {
            string macroName = Environment.GetEnvironmentVariable("X11PRO_CAPTURE_MACRO");
            if (String.IsNullOrEmpty(macroName))
                throw new InvalidOperationException("Select an existing macro for the release capture.");
            var pageIds = new[] { "home", "macro", "buttons", "performance", "profiles" };
            var screenshots = new[] { "x11pro-console-home-dark.png", "x11pro-macro-editor.png", "x11pro-button-mapping.png",
                "x11pro-dpi-polling-rate.png", "x11pro-profile-management.png" };
            for (int index = 0; index < pageIds.Length; index++)
            {
                var page = pageIds[index];
                await ClickCssAsync(core, "[data-nav-tab=" + page + "]");
                await RequireDomAsync(core, "document.querySelector('.desktop-workspace[data-active-page=" + page + "]')");
                if (page == "macro")
                {
                    await ClickCssAsync(core, ".macro-library-scroll [title=" + ValidationJson.Serialize(macroName) + "]");
                    await RequireDomAsync(core, "document.querySelector('input[aria-label=宏名称]')?.value === " + ValidationJson.Serialize(macroName));
                    await ClickTextAsync(core, "快速编辑");
                }
                if (page == "home" || page == "buttons")
                    await RequireDomAsync(core, "Array.from(document.querySelectorAll('.desktop-workspace img')).some(img=>img.naturalWidth>0)");
                await Task.Delay(400);
                await CaptureWebViewAsync(core, Path.Combine(shotDir, screenshots[index]));
                if (page != "macro") continue;
                await ClickTextAsync(core, "高级时间轴");
                await RequireDomAsync(core, "document.querySelector('[aria-label=累计等待时间轴]')");
                await Task.Delay(200);
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "x11pro-macro-timeline.png"));
            }

            await ClickCssAsync(core, "[data-nav-tab=home]");
            await RequireDomAsync(core, "document.querySelector('.device-home img')?.naturalWidth > 0");
            foreach (string appearance in new[] { "light", "graphite" })
            {
                await SetV3AppearanceAsync(core, appearance);
                await Task.Delay(300);
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "x11pro-" + appearance + "-theme.png"));
            }
        }

        private static async Task CheckV3AppearanceAsync(CoreWebView2 core, string shotDir)
        {
            await ClickCssAsync(core, "[data-nav-tab=home]");
            await RequireDomAsync(core, "document.querySelector('.desktop-workspace[data-active-page=home] .device-home img')?.naturalWidth > 0");
            await RequireDomAsync(core, "document.documentElement.dataset.theme === 'black'");
            await OpenV3MenuAsync(core, "button[aria-label=切换外观]");
            await RequireDomAsync(core, "document.querySelector('.appearance-menu[data-state=open]')?.getAnimations().every(a=>a.playState!=='running')");
            await CaptureWebViewAsync(core, Path.Combine(shotDir, "appearance-menu.png"));
            await core.ExecuteScriptAsync("document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true,cancelable:true}))");
            await RequireDomAsync(core, "!document.querySelector('.appearance-menu')");
            foreach (string appearance in new[] { "light", "graphite", "black" })
            {
                await SetV3AppearanceAsync(core, appearance);
                string test = appearance == "light" ? "r > 235 && g > 235 && b > 235" :
                    appearance == "graphite" ? "g > r && g > b && g < 50" : "r < 32 && g < 32 && b < 32";
                await RequireDomAsync(core, "(() => { const c=document.createElement('canvas').getContext('2d'); " +
                    "c.fillStyle=getComputedStyle(document.querySelector('.device-home')).backgroundColor; c.fillRect(0,0,1,1); " +
                    "const [r,g,b]=c.getImageData(0,0,1,1).data; return " + test + "; })()");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "appearance-" + appearance + "-home.png"));
            }
            await core.ExecuteScriptAsync("document.querySelector('.home-entry').dispatchEvent(new MouseEvent('click',{bubbles:true,detail:1}))");
            await RequireDomAsync(core, "document.querySelector('.desktop-workspace[data-active-page=macro]') && " +
                "(document.documentElement.dataset.uiMotion === 'off' || document.getAnimations().some(a=>a.effect?.target?.classList.contains('workspace-page')))");
        }

        private async Task<string> CheckV14UxAsync(string shotDir)
        {
            if (!webViewReady || webView == null || webView.CoreWebView2 == null) return "v14Ux=NO_WEBVIEW";
            var core = webView.CoreWebView2;
            string failure;
            try
            {
                await ClickCssAsync(core, "[data-nav-tab=home]");
                await RequireDomAsync(core, @"(() => {
                    const nav = document.querySelector('.workspace-bar nav');
                    return nav.scrollWidth <= nav.clientWidth + 1 &&
                        [...nav.querySelectorAll('button')].length === 6 &&
                        [...nav.querySelectorAll('.caption-nav-label')].every(label => label.getClientRects().length);
                })()");
                await ClickTextAsync(core, "俯视");
                await RequireDomAsync(core, "document.querySelector('.home-stage-image')?.naturalWidth === 480");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "product-real-top.png"));
                await core.ExecuteScriptAsync("document.querySelector('[aria-label=查看实物细节]').focus()");
                await ClickCssAsync(core, "[aria-label=查看实物细节]");
                await RequireDomAsync(core, "document.querySelector('.product-inspection-dialog img')?.naturalWidth === 480");
                await ClickCssAsync(core, ".product-inspection-dialog [aria-label=放大产品图]");
                await RequireDomAsync(core, "parseInt(document.querySelector('.product-inspection-dialog output')?.textContent) > 100");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "product-inspection.png"));
                await ClickCssAsync(core, ".product-inspection-dialog [aria-label=关闭弹窗]");
                await RequireDomAsync(core, "document.activeElement.matches('[aria-label=查看实物细节]')");
                await ClickTextAsync(core, "斜视");

                await ClickCssAsync(core, "[aria-label=软件偏好]");
                await RequireDomAsync(core, "document.querySelector('.preferences-footer')?.textContent.trim() === " +
                    ValidationJson.Serialize(Program.AppVersionLabel));
                await ClickTextAsync(core, "减少动效");
                await RequireDomAsync(core, "localStorage.getItem('x11pro.motion') === 'reduce' && document.documentElement.dataset.uiMotion === 'off'");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "software-preferences.png"));
                await ClickCssAsync(core, ".preferences-dialog [aria-label=关闭弹窗]");
                await RequireDomAsync(core, "document.activeElement.matches('[aria-label=软件偏好]')");

                await ClickCssAsync(core, "[data-nav-tab=buttons]");
                core.PostWebMessageAsJson(router.SerializeMessage("capture/button", new { slot = 2, name = "前进侧键" }));
                await RequireDomAsync(core, "[...document.querySelectorAll('.binding-slot-list [data-physical=true], .hardware-pin[data-physical=true]')]" +
                    ".filter(e => e.getAttribute('aria-pressed') === 'true').length === 2");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "binding-physical-feedback.png"));

                await ClickCssAsync(core, "[data-nav-tab=profiles]");
                await SetInputAsync(core, "[aria-label=搜索配置方案]", "X11PRO-QA-NONMATCH");
                await RequireDomAsync(core, "!!document.querySelector('.profile-deck .workbench-empty')");
                await SetInputAsync(core, "[aria-label=搜索配置方案]", "");
                await RequireDomAsync(core, "!!document.querySelector('.profile-deck .profile-row')");

                await ClickCssAsync(core, "[data-nav-tab=diagnostics]");
                await ClickCssAsync(core, ".diag-event-summary");
                await RequireDomAsync(core, "!!document.querySelector('.diag-event details[open] .diag-event-detail button')");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "diagnostic-event-detail.png"));

                return "v14Ux=PASS";
            }
            catch (Exception error) { failure = error.Message; }
            try { await CaptureWebViewAsync(core, Path.Combine(shotDir, "v14-validation-failure.png")); }
            catch (Exception) { }
            return "v14Ux=FAIL " + failure;
        }

        private async Task<string> CheckV15WorkspaceAsync(string shotDir)
        {
            if (!webViewReady || webView == null || webView.CoreWebView2 == null)
                return "v15Workspace=FAIL WebView2 未就绪";
            var core = webView.CoreWebView2;
            string step = "硬件实验室";
            string failure;
            try
            {
                await RequireDomAsync(core, "!document.querySelector('.desktop-notice > div')", 6000);
                await ClickCssAsync(core, "[data-nav-tab=performance]");
                await ClickCssAsync(core, "[data-open-lab=rate]");
                await RequireDomAsync(core, "document.querySelector('[data-hardware-lab] [data-lab-mode=rate]')?.getAttribute('aria-pressed') === 'true'");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "v15-lab-rate.png"));
                await ClickCssAsync(core, "[data-lab-mode=stroke]");
                await RequireDomAsync(core, "document.querySelector('[aria-label=测量轴]')?.value === 'X' && document.querySelector('.lab-fields input')?.value === '50'");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "v15-lab-cpi.png"));
                await ClickCssAsync(core, "[data-lab-mode=health]");
                await RequireDomAsync(core, "document.querySelector('[data-lab-mode=health]')?.getAttribute('aria-pressed') === 'true'");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "v15-lab-health.png"));
                await ClickTextAsync(core, "返回性能设置");
                await RequireDomAsync(core, "!document.querySelector('[data-hardware-lab]')");

                step = "通信记录";
                await ClickCssAsync(core, "[data-nav-tab=diagnostics]");
                await ClickTextAsync(core, "通信记录");
                await RequireDomAsync(core, "document.querySelector('.device-history-dialog table tbody tr') !== null");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "v15-connection-history.png"));
                await ClickCssAsync(core, ".device-history-dialog [aria-label=关闭弹窗]");
                await RequireDomAsync(core, "document.activeElement.textContent.trim() === '通信记录'");

                step = "电量历史";
                await ClickTextAsync(core, "电量历史");
                await RequireDomAsync(core, "document.querySelector('.device-history-dialog table tbody tr') !== null || " +
                    "document.querySelector('.device-history-dialog .device-history-empty')?.textContent.includes('第一条有效电量')");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "v15-battery-history.png"));
                await ClickCssAsync(core, ".device-history-dialog [aria-label=关闭弹窗]");

                step = "软件更新";
                await ClickCssAsync(core, "[aria-label=软件偏好]");
                await RequireDomAsync(core, "document.querySelector('[aria-labelledby=update-preference]')?.textContent.includes('检查更新')");
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "v15-update-entry.png"));
                await ClickCssAsync(core, ".preferences-dialog [aria-label=关闭弹窗]");
                return "v15Workspace=PASS";
            }
            catch (Exception error) { failure = error.Message; }
            try { await CaptureWebViewAsync(core, Path.Combine(shotDir, "v15-workspace-failure.png")); }
            catch (Exception) { }
            return "v15Workspace=FAIL " + step + " " + failure;
        }

        private static async Task SetV3AppearanceAsync(CoreWebView2 core, string appearance)
        {
            await OpenV3MenuAsync(core, "button[aria-label=切换外观]");
            string selector = "[role=menuitemradio][data-theme-option=" + appearance + "]";
            await ClickCssAsync(core, selector);
            await RequireDomAsync(core, "document.documentElement.dataset.theme === " + ValidationJson.Serialize(appearance) +
                " && !document.documentElement.hasAttribute('data-applying-theme') && !document.querySelector('.appearance-menu')");
        }

        private static Task<string> OpenV3MenuAsync(CoreWebView2 core, string selector)
        {
            return core.ExecuteScriptAsync("(() => {const trigger=document.querySelector(" + ValidationJson.Serialize(selector) + "); trigger.focus(); " +
                "trigger.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true,cancelable:true})); })()");
        }

        private async Task CheckV3CaptionAsync(CoreWebView2 core, string shotDir)
        {
            const string fits = "[...document.querySelectorAll('.desktop-caption button')].every(e=>{" +
                "const r=e.getBoundingClientRect();return r.width>0&&r.left>=0&&r.right<=document.documentElement.clientWidth+1;})";
            await RequireDomAsync(core, fits);
            string before = await core.ExecuteScriptAsync("window.innerWidth");
            double originalZoom = webView.ZoomFactor;
            try
            {
                webView.ZoomFactor = originalZoom * 1.2;
                await RequireDomAsync(core, "window.innerWidth < " + before + " && " + fits);
                await CaptureWebViewAsync(core, Path.Combine(shotDir, "zoom-120-caption.png"));
            }
            finally { webView.ZoomFactor = originalZoom; }
            await RequireDomAsync(core, "window.innerWidth === " + before + " && " + fits);
        }

        private async Task<string> CheckV3ClipboardAsync(CoreWebView2 core)
        {
            await ClickCssAsync(core, "[data-nav-tab=macro]");
            if (await core.ExecuteScriptAsync("document.querySelector('.macro-transport button[aria-expanded]')?.getAttribute('aria-expanded')") == "\"false\"")
                await ClickCssAsync(core, ".macro-transport button[aria-expanded=false]");
            await RequireDomAsync(core, "document.querySelector('textarea[aria-label=录制与试运行测试区]')");
            const string value = "X11PRO-V3";
            const string testArea = "textarea[aria-label=录制与试运行测试区]";
            if (InputEngine.GetForegroundWindow() != Handle) return "SKIPPED_NOT_FOREGROUND";
            IDataObject saved;
            try { saved = Clipboard.GetDataObject(); }
            catch (System.Runtime.InteropServices.ExternalException) { return "SKIPPED_CLIPBOARD_BUSY"; }
            try
            {
                await SetInputAsync(core, testArea, value);
                await core.ExecuteScriptAsync("(function(){ const el=document.querySelector(" + ValidationJson.Serialize(testArea) + ");el.focus();el.select(); })()");
                if (InputEngine.GetForegroundWindow() != Handle) return "SKIPPED_FOCUS_CHANGED";
                coordinator.TestRunMacro(new MacroDto { name = "桌面复制粘贴验收", mode = "单次", repeat = 1,
                    lines = new[] { "按键 Ctrl+C", "等待 130", "按键 End", "等待 50", "按键 Ctrl+V" } });
                await RequireDomAsync(core, "document.querySelector(" + ValidationJson.Serialize(testArea) + ")?.value === '" + value + value + "'");
                return "PASS";
            }
            finally
            {
                try
                {
                    if (Clipboard.ContainsText() && Clipboard.GetText() == value)
                    {
                        if (saved == null) Clipboard.Clear();
                        else Clipboard.SetDataObject(saved, true);
                    }
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    coordinator.AddDiagnostic("warn", "validation", "剪贴板正被其他程序使用，未重写剪贴板。");
                }
            }
        }

        private static async Task PackCommandAsync(CoreWebView2 core, string label)
        {
            await RequireDomAsync(core, "document.querySelector('[data-macro-pack=隔离宏包]')");
            await core.ExecuteScriptAsync("document.querySelector('[data-macro-pack=隔离宏包]').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true,clientX:120,clientY:280,button:2}))");
            string query = "Array.from(document.querySelectorAll('[role=menuitem]')).find(e=>e.textContent.trim()===" +
                ValidationJson.Serialize(label) + ")";
            await RequireDomAsync(core, query);
            await core.ExecuteScriptAsync(query + ".click()");
        }

        private async Task CheckPackManagerAsync(CoreWebView2 core, string shotDir)
        {
            if (!uiTest) throw new InvalidOperationException("Requires isolated configuration.");
            var original = coordinator.BuildSnapshot();
            var pack = Preferences.Defaults();
            pack.Macros[1].Name = "隔离新增";
            pack.Macros.Add(new Macro { Name = "复制", Lines = new[] { "按键 A" } });
            Disk.Save(Path.Combine(Disk.MacroPacks, "隔离宏包", "示例.xml"), pack);
            await ClickCssAsync(core, "[aria-label=新建文件夹]");
            await SetInputAsync(core, "[aria-label=文件夹名称]", "隔离宏包");
            await ClickTextAsync(core, "确定");
            await PackCommandAsync(core, "从原目录检查新增");
            await RequireDomAsync(core, "document.querySelector('.pack-totals b')?.textContent === '2'");
            await ClickTextAsync(core, "同名版本");
            await ClickTextAsync(core, "同名 · 对比");
            await RequireDomAsync(core, "document.querySelectorAll('.pack-compare section').length===2");
            await CaptureWebViewAsync(core, Path.Combine(shotDir, "pack-versions.png"));
            await ClickTextAsync(core, "返回预览");
            await ClickCssAsync(core, ".pack-dialog .pack-tab");
            await RequireDomAsync(core, "document.querySelectorAll('.pack-list .pack-entry').length===3");
            await ClickTextAsync(core, "取消全选");
            await RequireDomAsync(core, "document.querySelector('.pack-totals b')?.textContent === '0'");
            await ClickTextAsync(core, "全选可用");
            await RequireDomAsync(core, "document.querySelector('.pack-totals b')?.textContent === '2'");
            await CaptureWebViewAsync(core, Path.Combine(shotDir, "pack-import.png"));
            await ClickTextAsync(core, "导入 2 条");
            await WaitForSnapshotAsync(() => coordinator.BuildSnapshot().macros.Count == original.macros.Count + 2);
            await RequireDomAsync(core, "!document.querySelector('.pack-dialog')");
            await PackCommandAsync(core, "本次导入记录");
            await ClickTextAsync(core, "预览撤回");
            await ClickTextAsync(core, "确认撤回 2 条");
            await WaitForSnapshotAsync(() => coordinator.BuildSnapshot().macros.Count == original.macros.Count);
            await RequireDomAsync(core, "!document.querySelector('.pack-dialog')");
            await PackCommandAsync(core, "删除文件夹…");
            await ClickTextAsync(core, "只删除文件夹");
            await RequireDomAsync(core, "!document.querySelector('.pack-dialog') && !document.querySelector('[data-macro-pack=隔离宏包]')");
        }

        private static async Task RequireDomAsync(CoreWebView2 core, string predicate, int timeoutMs = 3200)
        {
            var wait = Stopwatch.StartNew();
            while (wait.ElapsedMilliseconds < timeoutMs)
            {
                if (await core.ExecuteScriptAsync("Boolean(" + predicate + ")") == "true") return;
                await Task.Delay(55);
            }
            throw new InvalidOperationException("控件或界面状态超时（" + predicate + "）。");
        }

        private static async Task WaitForSnapshotAsync(Func<bool> check)
        {
            var wait = Stopwatch.StartNew();
            while (wait.ElapsedMilliseconds < 3200)
            {
                if (check()) return;
                await Task.Delay(55);
            }
            throw new InvalidOperationException("宿主或配置未返回预期状态。");
        }

        private static async Task ClickCssAsync(CoreWebView2 core, string selector)
        {
            var query = "document.querySelector(" + ValidationJson.Serialize(selector) + ")";
            await RequireDomAsync(core, query + " && !" + query + ".disabled");
            await core.ExecuteScriptAsync(query + ".click()");
        }

        private static async Task ClickTextAsync(CoreWebView2 core, string label)
        {
            var query = "Array.from(document.querySelectorAll('button')).find(e=>e.getClientRects().length && e.textContent.trim()===" +
                ValidationJson.Serialize(label) + " && !e.disabled)";
            await RequireDomAsync(core, query);
            await core.ExecuteScriptAsync(query + ".click()");
        }

        private static async Task SetInputAsync(CoreWebView2 core, string selector, string value)
        {
            var query = "document.querySelector(" + ValidationJson.Serialize(selector) + ")";
            await RequireDomAsync(core, query);
            await core.ExecuteScriptAsync("(function(){const e=" + query + ";const p=e.tagName==='TEXTAREA'?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;" +
                "Object.getOwnPropertyDescriptor(p,'value').set.call(e," + ValidationJson.Serialize(value) + ");" +
                "e.dispatchEvent(new Event('input',{bubbles:true}));})()");
        }

        private static async Task CaptureWebViewAsync(CoreWebView2 core, string file)
        {
            using (var output = File.Create(file))
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, output);
        }
    }
}
