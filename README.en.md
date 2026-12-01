<img src="assets/brand/png/x11pro-128.png" alt="White square with the black X11PRO Console snake mark" width="72" height="72">

# X11PRO Console

Unofficial open-source Windows configuration utility for the K-Snake X11PRO mouse.

[Download for Windows](https://github.com/chenhao2341/X11PRO-Console/releases/latest) · [Portable build and checksums](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0) · [简体中文](README.md)

![X11PRO Console device overview in the Obsidian theme](screenshots/x11pro-console-home-dark.png)

The K-Snake web configurator works well for occasional changes. X11PRO Console grew out of wanting DPI settings, button assignments, and macros in one Windows app that could stay in the notification area between changes.

## Install or run from a ZIP

- **Setup** — run `X11PRO-Console-v1.0.0-Setup-x64.exe`. Find the app in the Start menu after installation. Desktop shortcut and launch at sign-in are optional.
- **Portable** — extract all of `X11PRO-Console-v1.0.0-Portable-x64.zip` and open `X11PRO.exe`. Keep the DLLs and `ui-dist` beside the executable.
- **X11PRO macro pack** — [download X11PRO-Macro-Pack-v1.0.zip](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Macro-Pack-v1.0.zip) for original DAT macros and X11PRO XML imports. See the [macro library guide](macros/README.md).

Use x64 Windows 10 22H2 or Windows 11 with .NET Framework 4.8+ and WebView2 Evergreen Runtime. The app works offline once the runtimes are installed. Both editions save settings in `%LOCALAPPDATA%\X11PRO`.

The installer and portable executable are unsigned. See the [installation guide](docs/install.md) for download verification and links to the runtimes.

## What you can do

- Read device settings and change DPI stages or polling rate over a supported connection.
- Remap the middle and side buttons to Windows shortcuts or macros.
- Record, edit, and try out macros in the quick editor or the advanced timeline.
- Save local profiles, associate them with apps, and back them up as XML.
- Preview and selectively import X11PRO macros from DAT files.
- Choose the Obsidian, Light, or Graphite theme and run the app from the notification area.

<details>
<summary>More screenshots</summary>

| Macro editor | Advanced timeline |
| --- | --- |
| ![X11PRO mouse macro quick editor](screenshots/x11pro-macro-editor.png) | ![X11PRO advanced macro timeline](screenshots/x11pro-macro-timeline.png) |

| Button remapping | Device performance |
| --- | --- |
| ![K-Snake X11PRO mouse button remapping](screenshots/x11pro-button-mapping.png) | ![X11PRO DPI and polling rate configuration](screenshots/x11pro-dpi-polling-rate.png) |

| Profiles | Windows setup |
| --- | --- |
| ![X11PRO Console local profiles](screenshots/x11pro-profile-management.png) | ![X11PRO Console Windows x64 installer](screenshots/x11pro-windows-installer.png) |

| Light theme | Graphite theme |
| --- | --- |
| ![X11PRO Console in the Light theme](screenshots/x11pro-light-theme.png) | ![X11PRO Console in the Graphite theme](screenshots/x11pro-graphite-theme.png) |

</details>

## Which X11PRO mouse and connection?

Hardware configuration was exercised on a **K-Snake X11PRO with its 2.4 GHz receiver**. Wired and Bluetooth behavior varies by feature and needs more firmware and hardware testing. The Attack Shark X11 is a separate mouse model. Read the [compatibility notes](docs/compatibility.md) for the verified scope.

If you searched for a **K-Snake X11PRO driver download**, this project is a Windows desktop companion. The [manufacturer's web configurator](https://x1a11.yjx2012.com/) is available separately. DPI and polling rate use the mouse's hardware configuration interface. Desktop macros and button remaps run in Windows while X11PRO Console is running.

See the [FAQ](docs/faq.md) for DPI, side-button setup, and troubleshooting.

## Build and contribute

Run `./scripts/Build.ps1` in PowerShell 7 on Windows. The [build guide](docs/build.md) covers prerequisites, locked dependencies, and the installer. The [v1.0.0 tag](https://github.com/chenhao2341/X11PRO-Console/tree/v1.0.0) identifies the release source.

Project code is under the [MIT License](LICENSE). See the [third-party notices](THIRD-PARTY-NOTICES.md) and the [optional macro resources](macros/README.md) for their terms. Report problems or request features in [Issues](https://github.com/chenhao2341/X11PRO-Console/issues). Updates appear in [Releases](https://github.com/chenhao2341/X11PRO-Console/releases).
