# 安装与校验 / Install and verify

[官网下载中心](https://chenhao2341.github.io/X11PRO-Console/download/) · [English download center](https://chenhao2341.github.io/X11PRO-Console/en/download/)

## 获取 Windows x64 v1.4.1

两站提供安装版、便携版和对应的 SHA-256 校验清单。 [GitHub v1.4.1](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.4.1) · [GitCode 国内下载](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.4.1)

| 文件 | 使用方法 |
| --- | --- |
| `X11PRO-Console-v1.4.1-Setup-x64.exe` | 先从托盘退出正在运行的 X11PRO Console。双击安装器，默认安装到当前用户的 `%LOCALAPPDATA%\Programs\X11PRO Console`，可选桌面快捷方式和登录时启动。 |
| `X11PRO-Console-v1.4.1-Portable-x64.zip` | 完整解压到本地目录，保留同目录下的依赖，再双击 `X11PRO.exe`。 |

安装版可以从 Windows「已安装的应用」卸载。两个版本都读取本机 `%LOCALAPPDATA%\X11PRO` 的配置，卸载后仍可保留这些配置。

## SHA-256

程序和安装器未签名，Windows 可能显示未知发布者或 SmartScreen 提示。在下载文件所在目录打开 PowerShell，运行对应命令，将 `Hash` 与同页 `SHA256SUMS.txt` 的同名记录对照。 [GitHub 校验文件](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.4.1/SHA256SUMS.txt)

```powershell
Get-FileHash -Algorithm SHA256 .\X11PRO-Console-v1.4.1-Setup-x64.exe
Get-FileHash -Algorithm SHA256 .\X11PRO-Console-v1.4.1-Portable-x64.zip
```

## 运行环境 / Runtimes

安装版和便携版都需要 Windows 10 22H2 或 Windows 11 x64，以及以下运行环境。运行环境装好后，日常配置可以离线完成。

- [.NET Framework 4.8 或更高版本 / .NET Framework 4.8 or later](https://dotnet.microsoft.com/download/dotnet-framework/net48)
- [Microsoft Edge WebView2 Evergreen Runtime x64](https://developer.microsoft.com/microsoft-edge/webview2/#download)

插入 2.4G 接收器并唤醒鼠标，先在设备总览确认连接，再到「性能设置」查看 DPI 与回报率。 [兼容性和连接方式](compatibility.md)

## English

Download Setup or Portable and `SHA256SUMS.txt` from the v1.4.1 release. For Setup, quit any running instance from the Windows notification area, then run the per-user installer. For Portable, extract the entire ZIP and open `X11PRO.exe`. Both editions use the same local settings folder.

The app and installer are unsigned. Run the relevant PowerShell command above and compare its hash with the value listed for that filename. [GitHub v1.4.1](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.4.1) · [GitCode releases](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.4.1)
