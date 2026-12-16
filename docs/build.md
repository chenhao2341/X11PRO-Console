# 从源码构建 / Build from source

需要 x64 Windows 10 22H2 或 Windows 11、PowerShell 7、Node.js 22.12+ 或 24.x（含 npm），以及系统自带的 .NET Framework 4.8+ C# 编译器。运行程序还需要 [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/#download)。

Use x64 Windows 10 22H2 or Windows 11, PowerShell 7, Node.js 22.12+ or 24.x with npm, and the C# compiler that ships with .NET Framework 4.8 or later. Install WebView2 Evergreen Runtime to run the app.

```powershell
git clone https://github.com/chenhao2341/X11PRO-Console.git
cd X11PRO-Console
pwsh -NoProfile -File .\scripts\Build.ps1
.\dist\app\X11PRO.exe
```

v1.4.0 发布包使用构建修订 `5b98d146f05e6c9e0706fd0e7a7937d4eaf134a7`。公开标签包含对应的程序源码、许可、发行说明和演示图。 [发行说明](release-v1.4.0.md)

The public v1.4.0 tag contains the application source, public documentation and screenshots for that release. Distributed packages record the matching build revision in BUILD-INFO.txt. For the V1.5.0 development build, run the commands from its supplied source archive or branch.

首次构建从 npm 安装锁定依赖，从 NuGet 下载 WebView2 SDK 1.0.4370.26 并校验 SHA-256。后端使用系统 C# 编译器，前端从 `ui/` 构建到 `ui-dist/`。请把 EXE 和构建目录内依赖一起分发。再次构建时可用 `-OutputDir` 指定一个空目录。

The build uses `npm ci` and downloads the pinned WebView2 SDK from NuGet on the first run. For a clean Git checkout, `dist/app/BUILD-INFO.txt` records the exact source commit. If you build again, pass an empty directory with `-OutputDir`.

使用 [Inno Setup 7](https://jrsoftware.org/inno-setup/downloads) 生成安装版、便携版和校验文件。用本机的真实 `ISCC.exe` 路径替换示例路径。

To reproduce the Windows release layout, use the installed path to `ISCC.exe`.

```powershell
pwsh -NoProfile -File .\scripts\Package.ps1 -AppDir .\dist\app -Iscc 'C:\Program Files\Inno Setup 7\ISCC.exe'
```

安装包、ZIP 和 `SHA256SUMS.txt` 输出到 `dist/downloads/`。构建产物可能因编译环境和时间不同而有不同的哈希值。项目发布文件以 GitHub Release 的校验表为准。

The packages and checksum file are written to `dist/downloads/`. Compiler and archive timestamps can affect local hashes. Use the published checksums for the downloads on the release page.

V1.5.0 的独立校验从该构建目录引用 WebView2 运行库。三个入口可在源码根目录运行。

```powershell
pwsh -NoProfile -File .\scripts\Test-Diagnostics.ps1 -AppDir .\dist\app
pwsh -NoProfile -File .\scripts\Test-HardwareLab.ps1 -AppDir .\dist\app
pwsh -NoProfile -File .\scripts\Test-Updates.ps1
```
