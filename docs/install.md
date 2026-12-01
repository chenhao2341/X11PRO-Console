# 安装与校验 / Install and verify

## Windows 安装版

1. 从 [v1.0.0 发布页](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0) 下载 `X11PRO-Console-v1.0.0-Setup-x64.exe`。
2. 如果已有 X11PRO Console 在运行，请在 Windows 通知区域右键选择「退出 X11PRO Console」。
3. 双击安装程序。默认安装到当前用户的 `%LOCALAPPDATA%\Programs\X11PRO Console`，无需管理员权限。可以选桌面快捷方式或登录时启动。
4. 在完成页直接启动，或在开始菜单打开 X11PRO Console。
5. 可以从 Windows 的「已安装的应用」卸载。个人配置会保留在 `%LOCALAPPDATA%\X11PRO`。

便携版请下载 `X11PRO-Console-v1.0.0-Portable-x64.zip`，整包解压后运行 `X11PRO.exe`。它使用同一个 AppData 配置目录。

## Windows setup and portable editions

1. Download the setup EXE from the [v1.0.0 release](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0).
2. Quit any running X11PRO Console instance from the Windows notification area before switching builds.
3. Run Setup. The default per-user install needs no administrator privileges. Choose the optional desktop shortcut or launch at sign-in if desired.
4. Open X11PRO Console from the final setup page or from the Start menu. Use Windows Settings → Installed apps to uninstall.
5. For the portable edition, extract the entire ZIP, keep its files together, and open `X11PRO.exe`. Both editions use `%LOCALAPPDATA%\X11PRO` for profile data. Uninstall leaves that folder in place.

## 运行环境 / Runtimes

Use x64 Windows 10 22H2 or Windows 11. If the installer reports a missing runtime, install the component from Microsoft and rerun Setup. The portable build has the same requirements.

- [.NET Framework 4.8 或更高版本 / .NET Framework 4.8 or later](https://dotnet.microsoft.com/download/dotnet-framework/net48)
- [Microsoft Edge WebView2 Evergreen Runtime x64](https://developer.microsoft.com/microsoft-edge/webview2/#download)

首次安装运行环境可能需要联网。依赖安装好后，可以离线配置鼠标和编辑宏。 The runtime downloads can require an internet connection. Configuration and editing work offline afterward.

## SHA-256

安装程序和软件均未进行数字签名，Windows 可能显示未知发布者。请从本项目的 GitHub Release 获取文件，并与同一页面的 `SHA256SUMS.txt` 对照。

The app and setup are unsigned. Compare the SHA-256 of your download with `SHA256SUMS.txt` on the release page before running it.

```powershell
Get-FileHash -Algorithm SHA256 .\X11PRO-Console-v1.0.0-Setup-x64.exe
Get-FileHash -Algorithm SHA256 .\X11PRO-Console-v1.0.0-Portable-x64.zip
Get-FileHash -Algorithm SHA256 .\X11PRO-Macro-Pack-v1.0.zip
```
