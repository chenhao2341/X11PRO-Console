# Privacy policy · 隐私政策

适用于 X11PRO Console Windows 桌面程序。更新于 2026 年 12 月 6 日。

- **设备和输入。** 程序在本机识别兼容鼠标、读取设备能力和电量，并按用户操作写入鼠标设置。按键映射、报告率测量和宏录制使用 Windows 原始输入或低级鼠标钩子。宏试跑和已绑定的宏可以按配置模拟键盘和鼠标动作。启用应用关联时，程序查询前台应用的进程路径来选用方案。
- **本机数据。** 配置、宏、按键映射、设备设置快照和诊断日志保存于当前 Windows 用户的 `%LOCALAPPDATA%\X11PRO`。导入或导出的 DAT、XML、诊断文本与备份由用户在本机选择。诊断中可能出现设备信息、应用或方案名称及输入事件摘要。复制或对外分享前，请检查所选内容。
- **网络与外部组件。** 程序没有自建账户或遥测上传功能。其 WebView2 页面由本机程序文件提供。用户打开外部帮助、下载或反馈页面，或主动分享导出的资料时，由所选服务处理相应信息。Microsoft Edge WebView2 Runtime 的组件行为和更新适用微软政策。安装器可在用户同意后打开微软的运行环境下载页。 [Microsoft Edge 隐私说明](https://privacy.microsoft.com/en-us/privacystatement) · [WebView2 Runtime 文档](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution)
- **联系。** 隐私疑问可在项目 Issues 中提出。请通过项目安全页面指定的渠道提交敏感内容。 [反馈](https://github.com/chenhao2341/X11PRO-Console/issues) · [安全报告](SECURITY.md)

## English

X11PRO Console processes device settings and mouse input locally. Application-based profiles use the path of the foreground process. The macro editor can record keyboard and mouse actions when requested. Playing a macro, including through a user's button binding, can generate keyboard and mouse input. Settings, macros, device snapshots and diagnostic logs are stored in `%LOCALAPPDATA%\X11PRO`. Review exported files before sharing them.

The app serves its WebView2 interface from local files and has no project telemetry upload or account service. External pages and files that a user chooses to share are handled by the relevant service. The separately installed Microsoft Edge WebView2 Runtime is subject to Microsoft's privacy terms and update behavior. [Microsoft Privacy Statement](https://privacy.microsoft.com/en-us/privacystatement) · [Security reporting](SECURITY.md)
