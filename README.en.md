<img src="assets/brand/png/x11pro-128.png" alt="White square with the black X11PRO Console snake mark" width="72" height="72">

# X11PRO Console

**Set DPI, remap mouse buttons, and manage macros in one Windows app for the K-Snake X11PRO.** X11PRO Console is free, unofficial, and open source. It works offline once its Windows runtimes are installed.

[Download setup](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Setup-x64.exe) · [Download portable ZIP](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Console-v1.0.0-Portable-x64.zip) · [Download the X11PRO Macro Pack](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/X11PRO-Macro-Pack-v1.0.zip) · [简体中文](README.md)

GitCode also hosts the Windows Setup, Portable ZIP and SHA-256 checksums for downloads in mainland China. [v1.0.0 on GitCode](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.0.0)

**Start with a macro you can edit.** The optional v1.0.0 pack includes **49 original DAT files and 288 macros organized into XML groups**. Browse folders for CrossFire, CS:GO, League of Legends, PUBG, Game for Peace, Black Myth: Wukong, NARAKA: BLADEPOINT, and Ni Zhan (逆战). [Browse the macro library](macros/README.md)

![X11PRO Console device overview showing the connection, DPI, polling rate, and active profile](screenshots/x11pro-console-home-dark.png)

## What it helps you do

### Confirm your settings on the mouse

Open Performance to see the active DPI stage and configured polling rate. Apply a change and check the values read back from the device. Use foreground sampling when you want to see how often Windows receives movement reports. [See the Performance screen](screenshots/x11pro-dpi-polling-rate.png)

### Put shortcuts and macros on the mouse

Assign a shortcut or macro to the middle button or either side button. Put copy and paste under your thumb, or keep separate profiles for the apps you use. Enable foreground app switching to apply a profile when its associated program comes into focus. You can pause mappings from the Windows notification area. [Button mapping](screenshots/x11pro-button-mapping.png) · [Profiles](screenshots/x11pro-profile-management.png)

### Edit the exact step you want to change

Record keyboard and mouse actions, add steps by hand, or start with an imported macro. The timeline shows how button presses, key events, and waits fit together. Select any step to adjust its timing, then try the result in the test area before assigning it to a button. Use Emergency Stop to halt an active macro and pause mappings.

| Quick editor | Advanced timeline |
| --- | --- |
| ![X11PRO Console macro quick editor](screenshots/x11pro-macro-editor.png) | ![X11PRO Console macro timeline showing actions and waits](screenshots/x11pro-macro-timeline.png) |

## Choose what to import

- **Add a few macros to an existing library.** In Macro Studio, open **Filter and Import**, choose **Import DAT Macros**, preview the file and select the entries you want.
- **Load a whole group.** The pack contains **18 XML groups** and a copy of the maintainer’s real configuration with **13 macros**. Export a backup from Profiles first, then import the XML you want. XML import replaces the current profiles and macro library.

The app starts with Copy and Paste examples. Game macros are available as a separate, optional download. Import and assign the entries you want, and follow the relevant game and platform rules. [X11PRO Macro Pack guide](macros/README.md)

## Get started

1. Run the installer, or extract all of the portable ZIP and open `X11PRO.exe`.
2. Connect the mouse using the 2.4 GHz receiver, wake it up, and check its DPI and polling rate in Performance.
3. Try Copy or Paste in the macro test area, then assign a shortcut or an imported macro to a mouse button.

The release targets x64 Windows 10 22H2 and Windows 11. It requires .NET Framework 4.8+ and WebView2 Evergreen Runtime. Both the setup and app executables are unsigned. Settings are saved locally in `%LOCALAPPDATA%\X11PRO`, with XML export available in Profiles. [Install guide](docs/install.md) · [SHA-256 checksums](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.0.0/SHA256SUMS.txt)

<details>
<summary>Windows setup and more themes</summary>

| Windows setup | Light theme | Graphite theme |
| --- | --- | --- |
| ![X11PRO Console Windows x64 installer](screenshots/x11pro-windows-installer.png) | ![X11PRO Console in the Light theme](screenshots/x11pro-light-theme.png) | ![X11PRO Console in the Graphite theme](screenshots/x11pro-graphite-theme.png) |

</details>

## Does it work with my mouse?

Hardware read and write operations were verified with a **K-Snake X11PRO and its 2.4 GHz receiver**. Wired, Bluetooth, and additional firmware variants have limited hardware coverage. Macros and button mappings run in the Windows app. The Attack Shark X11 is a separate model. [Compatibility and known limits](docs/compatibility.md)

If you searched for a **K-Snake X11PRO driver download**, X11PRO Console is an unofficial Windows configuration app. K-Snake maintains its web configurator separately. [Manufacturer's web configurator](https://x1a11.yjx2012.com/) · [FAQ](docs/faq.md)

## Build and contribute

Run `./scripts/Build.ps1` in PowerShell 7 on Windows. The v1.0.0 tag identifies the release source. Project code is available under MIT. [Build guide](docs/build.md) · [v1.0.0 source](https://github.com/chenhao2341/X11PRO-Console/tree/v1.0.0) · [License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md)

When reporting an issue, include your Windows version, connection method, firmware, and steps to reproduce it. [Issues](https://github.com/chenhao2341/X11PRO-Console/issues) · [Releases](https://github.com/chenhao2341/X11PRO-Console/releases)
