<img src="assets/brand/png/x11pro-128.png" alt="X11PRO Console black snake logo on white" width="72" height="72">

# X11PRO Console

**Set DPI and polling rate, remap mouse buttons, and edit macros in one Windows app for the K-Snake X11PRO.** X11PRO Console is a free, unofficial, open-source mouse utility I built for day-to-day use. It works offline once the Windows runtimes are installed.

**v1.1.0 · Windows x64**

[Download Setup](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.1.0/X11PRO-Console-v1.1.0-Setup-x64.exe) · [Download Portable](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.1.0/X11PRO-Console-v1.1.0-Portable-x64.zip) · [SHA-256](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.1.0/SHA256SUMS.txt) · [Downloads in China via GitCode](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases/v1.1.0) · [Release notes](docs/release-v1.1.0.md) · [简体中文](README.md)

![X11PRO Mouse Software v1.1.0 Obsidian dashboard with an orange mouse, connection status, battery, DPI and polling rate](screenshots/ui-round-2/home-dark.png)

## What changed in v1.1.0

After using the first release for a while, I reworked the home screen so I could see the connection, battery, DPI, polling rate and active profile at a glance.

Choose a black, white, or orange shell image and the app remembers it across Home and Button Mapping. Click a hotspot in the top view to pick a button, or switch to Product Image to see the whole mouse. Zoom in, drag or use the arrow keys to pan, and reset whenever you want the full view back.

I also fixed the product image in the Light theme, tidied up controls across all three themes, and kept the top navigation steady during device updates. The new native Windows tray menu follows the active theme. [UI notes and gallery](docs/frontend-visual-round-2.md)

## What you can do with it

- **Set DPI and polling rate.** Use the 2.4 GHz receiver and open Performance. Apply a change and read back the setting from the mouse. Foreground sampling shows how often Windows receives movement reports. [Performance screenshot](screenshots/ui-round-2/performance.png)
- **Map mouse buttons.** Assign a shortcut or macro to the middle button or either side button. Set up separate profiles for different apps, and pause mappings from the notification area. [Button Mapping](screenshots/ui-round-2/bindings-dark.png) · [Profiles](screenshots/ui-round-2/profiles.png)
- **Edit keyboard and mouse macros.** Record actions, adjust individual steps in the timeline, and try the sequence before binding it. The app starts with Copy and Paste examples and supports previewing and importing compatible DAT files. [Import FAQ](docs/faq.md)

## Screenshots

The app screens use demo settings. The colour comparison uses the product images included in the app.

| Light home screen | Graphite home screen |
| --- | --- |
| ![X11PRO Console Light theme with the white mouse](screenshots/ui-round-2/home-light.png) | ![X11PRO Console Graphite theme with the black mouse](screenshots/ui-round-2/home-graphite.png) |

| Black, white and orange | Button hotspots | Zoomed product view |
| --- | --- | --- |
| ![K-Snake X11PRO black, white and orange shell image comparison](screenshots/ui-round-2/product-colors.png) | ![K-Snake X11PRO mouse button mapping and clickable device hotspots](screenshots/ui-round-2/bindings-dark.png) | ![Orange X11PRO shell enlarged in the product image viewer](screenshots/ui-round-2/product-detail.png) |

| Macro Studio | Advanced timeline |
| --- | --- |
| ![X11PRO mouse macro editor with action steps](screenshots/ui-round-2/macro-studio.png) | ![Advanced macro timeline showing keyboard actions and waits](screenshots/ui-round-2/macro-timeline.png) |

| Performance | Profiles |
| --- | --- |
| ![X11PRO DPI stages, polling rate settings and input report sampling](screenshots/ui-round-2/performance.png) | ![X11PRO profiles, foreground application matching and XML backups](screenshots/ui-round-2/profiles.png) |

![X11PRO Console native Windows notification area menu](screenshots/ui-round-2/tray-menu.png)

## Get started

1. Run Setup, or extract the entire portable ZIP and open `X11PRO.exe`.
2. Use the 2.4 GHz receiver, wake the mouse, and confirm the connection on Home. Check the current hardware settings in Performance.
3. Try a built-in macro in Macro Studio or assign a shortcut in Button Mapping.

The app targets Windows 10 22H2 and Windows 11 x64 with .NET Framework 4.8+ and WebView2 Evergreen Runtime. Both the app and installer are unsigned. The two editions use the same local profile directory, and Profiles can export a backup as XML. [Install and verification guide](docs/install.md)

## Does it work with my mouse?

Hardware read and write operations were verified with a **K-Snake X11PRO and its 2.4 GHz receiver**. Wired USB, Bluetooth, and other hardware or firmware variants have limited coverage. The Attack Shark X11 is a separate model. [Compatibility](docs/compatibility.md)

If you were looking for a **K-Snake X11PRO driver**, the downloads above provide an unofficial Windows configuration app. K-Snake maintains its web configurator separately. [Manufacturer's web configurator](https://x1a11.yjx2012.com/) · [FAQ](docs/faq.md)

## Source and feedback

GitHub is the main repository. GitCode provides a download mirror in China. The project code uses the MIT license. When reporting an issue, include your Windows version, connection type, firmware, and the steps to reproduce it. [Build guide](docs/build.md) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [GitHub issues](https://github.com/chenhao2341/X11PRO-Console/issues) · [Release history](https://github.com/chenhao2341/X11PRO-Console/releases)
