<img src="https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/assets/brand/png/x11pro-128.png?ref=v1.0.0" alt="X11PRO Console logo" width="72" height="72">

# X11PRO Console

**Set DPI, polling rate, buttons, and macros for the K-Snake X11PRO in one Windows app.**

After buying this mouse, I wanted a desktop app I could open whenever I needed to change a setting. I built X11PRO Console with AI coding tools and open-source software and shared it for free. Once the Windows runtimes are installed, the app works offline.

[Download Setup on GitCode](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Setup-x64.exe) · [Portable ZIP](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Portable-x64.zip) · [SHA-256 checksums](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/download/v1.0.0/SHA256SUMS.txt) · [v1.0.0 release](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.0.0)

[简体中文](README.md) · [Install and verify](docs/install.md) · [Compatibility](docs/compatibility.md) · [Main repository on GitHub](https://github.com/chenhao2341/X11PRO-Console)

![X11PRO Console v1.0.0 running on Windows, showing device status and settings](https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/screenshots/x11pro-console-home-dark.png?ref=v1.0.0)

## K-Snake X11PRO Driver for Windows · v1.0.0

GitCode hosts both Windows x64 packages and the checksum file from the original GitHub release. [GitCode release](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.0.0)

| Download | What to do |
| --- | --- |
| `X11PRO-Console-v1.0.0-Setup-x64.exe` | Run the per-user installer and open X11PRO Console from the Start menu. |
| `X11PRO-Console-v1.0.0-Portable-x64.zip` | Extract the whole archive and run `X11PRO.exe` from that folder. |
| `SHA256SUMS.txt` | Compare the SHA-256 of each package with its matching entry. |

The app targets Windows 10 22H2 and Windows 11 x64 and requires .NET Framework 4.8+ and WebView2 Evergreen Runtime. Windows may show an unknown publisher or SmartScreen prompt because the app and installer are unsigned. Verify the source and file hash before running a download. Stop if a checksum differs or Windows identifies a threat. [Installation and checksum steps](docs/install.md) · [Original GitHub release](https://github.com/chenhao2341/X11PRO-Console/releases/tag/v1.0.0)

## What you can do

- **Adjust DPI and polling rate.** Apply a change on the Performance page, then read back the device settings to check what the mouse is using. The foreground sampler can show the trend of motion reports received by Windows.
- **Map middle and side buttons.** Bind a shortcut or a macro, give different desktop apps their own profiles, and pause mapping from the Windows notification area.
- **Edit and test general-purpose macros.** Record keyboard and mouse actions, adjust timing on the timeline, and try the sequence in the test area. The first launch includes copy and paste examples. You can preview and import your own compatible DAT macros.
- **Manage profiles locally.** Back up profiles and macros to XML. Both Windows packages use `%LOCALAPPDATA%\X11PRO` for settings. Export a backup before importing an XML configuration.

![DPI, polling rate, and the foreground sampler in the running Windows app](https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/raw/screenshots/x11pro-dpi-polling-rate.png?ref=v1.0.0)

X11PRO Console is a community-built desktop configurator. Hardware settings were tested with the K-Snake X11PRO and its 2.4 GHz receiver. Keep the app running to use button mappings and macros. Wired and Bluetooth coverage varies. [Compatibility](docs/compatibility.md) · [Manufacturer's web configurator](https://x1a11.yjx2012.com/)

## Source and feedback

This distribution repository tracks X11PRO Console releases from the main GitHub repository. The v1.0.0 source comes from upstream commit `0dec8ff4fc0b10a648aee6f6d97d7e0c7fe10725`. The project code is MIT-licensed. Use GitHub for source contributions, bug reports and future releases. [Build instructions](docs/build.md) · [License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Report an issue](https://github.com/chenhao2341/X11PRO-Console/issues)
