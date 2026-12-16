<img src="assets/brand/png/x11pro-128.png" alt="X11PRO Console black snake on a white tile" width="72" height="72">

# X11PRO Console

**An unofficial Windows configuration app for the K-Snake X11PRO mouse.** Set DPI and polling rate, remap the middle and side buttons, and edit macros in one window. The app works offline after setup.

[Product website](https://chenhao2341.github.io/X11PRO-Console/en/) · [Download center](https://chenhao2341.github.io/X11PRO-Console/en/download/) · [Guides and FAQs](https://chenhao2341.github.io/X11PRO-Console/en/guides/)

**v1.5.6 · Windows x64**

[Download setup](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.5.6/X11PRO-Console-v1.5.6-Setup-x64.exe) · [Download portable ZIP](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.5.6/X11PRO-Console-v1.5.6-Portable-x64.zip) · [SHA-256](https://github.com/chenhao2341/X11PRO-Console/releases/download/v1.5.6/SHA256SUMS.txt) · [GitCode mirror](https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases) · [Release notes](docs/release-v1.5.6.md) · [中文](README.md)

v1.5.6 adds hardware tests, Bluetooth diagnostics and grouped imports with batch undo. Use the 2.4 GHz receiver for battery, DPI and configured polling rate.

![K-Snake X11PRO mouse software v1.4.0 with the orange shell, connection status, battery, DPI and polling rate](screenshots/v1.4.0/home-dark.png)

## What changed in v1.4.0

The device overview now has angled and top photos. Open the viewer to zoom or pan around the scroll wheel, side buttons, and shell. The navigation keeps its labels in narrower windows. Software preferences cover the theme, shell color, and reduced motion.

The performance page separates the values read from the mouse from pending edits. Arrow keys move the DPI slider by 100 DPI. Button recognition highlights the matching hotspot and row. You can search actions in a macro, find profiles by application, and expand or copy individual diagnostics events.

## Screenshots

These screenshots use a demo configuration.

| Light theme | Graphite theme |
| --- | --- |
| ![Light theme device overview](screenshots/v1.4.0/home-light.png) | ![Graphite theme device overview](screenshots/v1.4.0/home-graphite.png) |

![K-Snake X11PRO black, white, and orange shells](screenshots/v1.4.0/product-colors.png)

| Button mapping | Product viewer |
| --- | --- |
| ![Mouse button hotspots and bindings](screenshots/v1.4.0/bindings.png) | ![Zoomed X11PRO product photo](screenshots/v1.4.0/product-detail.png) |

| Macro action search | Advanced timeline |
| --- | --- |
| ![Action search in the X11PRO macro editor](screenshots/v1.4.0/macro-studio.png) | ![Macro timeline and action inspector](screenshots/v1.4.0/macro-timeline.png) |

| DPI and polling rate | Profile management |
| --- | --- |
| ![Six DPI stages and hardware readback](screenshots/v1.4.0/performance.png) | ![Profiles, application matching, and XML backup](screenshots/v1.4.0/profiles.png) |

[Product preview in motion](screenshots/v1.4.0/product-motion.gif) · [Top view](screenshots/v1.4.0/product-top.png) · [Preferences](screenshots/v1.4.0/preferences.png) · [Diagnostics](screenshots/v1.4.0/diagnostics.png)

## Install and try it

Run Setup or extract the entire portable ZIP and open `X11PRO.exe`. Connect the 2.4 GHz receiver, wake the mouse, and check the device overview. Use Ctrl+K to find workspaces and common actions.

Windows 10 22H2 or Windows 11 x64, .NET Framework 4.8+, and WebView2 Evergreen Runtime are required. The app and installer are unsigned. Both packages use the same local settings folder. You can export a configuration backup as XML. [Install and verify](docs/install.md)

Hardware reads and writes were primarily tested with a **K-Snake X11PRO 2.4 GHz receiver**. Wired USB, Bluetooth, and other firmware batches need more hands-on verification. Attack Shark X11 is a separate model. [Compatibility](docs/compatibility.md) · [FAQ](docs/faq.md)

The code is MIT-licensed. GitHub is the primary repository and GitCode hosts the download mirror. [Build from source](docs/build.md) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Issues](https://github.com/chenhao2341/X11PRO-Console/issues) · [Earlier releases](https://github.com/chenhao2341/X11PRO-Console/releases)
