# 安装与校验 / Install and verify

## 获取 Windows x64 v1.0.0

下载 GitCode **v1.0.0** 安装版或便携版，再下载同页的 `SHA256SUMS.txt`。也可以和 GitHub 的原始发行记录交叉确认。 [GitCode 下载安装版](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Setup-x64.exe) · [下载便携版](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Portable-x64.zip) · [SHA-256](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/SHA256SUMS.txt) · [GitHub 原始发行版](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0)

| 文件 | 使用方法 |
| --- | --- |
| `X11PRO-Console-v1.0.0-Setup-x64.exe` | 退出正在运行的 X11PRO Console，再启动安装器。默认安装到当前用户的 `%LOCALAPPDATA%\Programs\X11PRO Console`，可选桌面快捷方式或登录时启动。 |
| `X11PRO-Console-v1.0.0-Portable-x64.zip` | 完整解压到本机目录，保留同目录下的依赖，再双击 `X11PRO.exe`。 |

安装版可从 Windows「已安装的应用」卸载。两种版本都将设置保存在本机的 `%LOCALAPPDATA%\X11PRO`，卸载程序会保留这个配置目录。

## Windows 安全提示和 SHA-256

程序和安装器未签名，Windows 可能提示未知发布者，Microsoft Defender SmartScreen 也可能显示警告。先确认下载来源，核对与该版本发行清单相同的 SHA-256。哈希一致说明文件与对应的发行原件一致。出现明确威胁报告，或文件校验不符时，请停止安装。 [Microsoft 的 SmartScreen 说明](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation)

在下载文件所在目录打开 PowerShell，按下载类型执行对应命令。将输出的 `Hash` 与 `SHA256SUMS.txt` 中同名条目对照，字母大小写均可。清单沿用 GitHub 原件，另有一条上游附件记录。核对本渠道的两种软件包时，看 EXE 与 ZIP 的同名条目即可。

```powershell
Get-FileHash -Algorithm SHA256 .\X11PRO-Console-v1.0.0-Setup-x64.exe
Get-FileHash -Algorithm SHA256 .\X11PRO-Console-v1.0.0-Portable-x64.zip
```

## 运行环境 / Runtimes

使用 Windows 10 22H2 或 Windows 11 x64。安装版和便携版都需要这两个运行环境。初次安装运行环境可能需要联网，平时可以离线配置。

- [.NET Framework 4.8 或更高版本 / .NET Framework 4.8 or later](https://dotnet.microsoft.com/download/dotnet-framework/net48)
- [Microsoft Edge WebView2 Evergreen Runtime x64](https://developer.microsoft.com/microsoft-edge/webview2/#download)

插入 2.4G 接收器并唤醒鼠标。在设备总览确认连接后，打开「性能设置」，查看 DPI 与回报率设置。 [兼容性与连接方式](compatibility.md)

## English

Open **Releases → v1.0.0** in this repository and download Setup or Portable, along with `SHA256SUMS.txt`. For Setup, quit any active instance from the Windows notification area, run the per-user installer, and open X11PRO Console from the Start menu. For Portable, extract the entire archive before running `X11PRO.exe`. Both editions store settings in `%LOCALAPPDATA%\X11PRO`.

Windows can show a publisher or SmartScreen prompt because the app and installer are unsigned. Confirm the download source and compare the hash returned by the relevant PowerShell command above with the same filename in the manifest. Stop if the hash differs or your security software identifies a threat. [Original release on GitHub](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0)
