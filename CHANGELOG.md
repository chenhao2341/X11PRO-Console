# Changelog

## [v1.5.6](docs/release-v1.5.6.md)

- Add Bluetooth and hardware diagnostics, separate measured values from device readings, group macro imports with batch undo and provide manual update checks.

## v1.4.1

- Pause automatic receiver queries when the Console loses focus, including reads queued just before the window switches to the background.
- Resume automatic queries when the Console is in the foreground. The Refresh button continues to read the receiver on demand.

[Release notes](docs/release-v1.4.1.md)

## v1.4.0

Windows x64 public release. [Release notes](docs/release-v1.4.0.md)

- Separated native window controls from workspace navigation and added a software preferences dialog with theme previews, shell colors, and reduced motion.
- Added two real photo angles to the device overview, an inspector with zoom and pan, and focus-aware lighting and photo transitions.
- Linked physical button recognition to the assigned slot and the corresponding product hotspot.
- Added precise 100 DPI keyboard increments, separate device readback and pending values, and measured host polling charts with time and rate axes.
- Added action search and keyboard movement between rows in the macro editor, a focus-aware timeline preview, profile search, confirmation before clearing bindings, and expandable session events with individual clipboard export.

## v1.3.0

Local Windows x64 build.

- Added connection details showing Windows input interfaces, observed mouse input, and hardware parameter access.
- Retained the last known battery reading on the same confirmed interface during a temporary battery query failure. Added a low-battery indicator and raw battery reply evidence.
- Shortened recovery after motion resumes on a recognized device, with a cooldown and visible-window gate.
- Added pointer-reactive product lighting and tilt, shell color transitions, clearer binding hotspots, and zoom retention when changing colors.

## v1.2.0

Local Windows x64 development build.

- Added an operational diagnostics page with device read results, raw battery readings, build information, and filterable session events.
- Added local copy and export for privacy-filtered diagnostics reports and retry for emergency hotkey registration.
- Fixed outdated onboard check results after a connection change and classified failed checks as warnings.
- Grouped theme and shell color preferences, improved command palette focus restoration, and deferred the macro workspace until first use.
- Matched installer metadata and filenames to the built executable version.

## v1.1.0

Local Windows x64 release based on the second frontend freeze.

- Redesigned the device overview and button assignment view with black, white, and orange product images.
- Added product image zoom, pan, and reset in the button assignment view.
- Updated theme and control styling, kept the toolbar steady during background device reads, and added a native tray menu that follows the active theme.

See the [local release record](docs/release-v1.1.0-local.md) for the frozen source and optional follow-ups.

## v1.0.0

First public release for Windows x64.

- Configure DPI stages and polling rate on a supported K-Snake X11PRO connection.
- Assign desktop shortcuts and macros to the middle and side buttons.
- Record, edit, and test macros in the quick editor or advanced timeline.
- Manage local profiles, application associations, and XML backups.
- Preview and import X11PRO macros from DAT files.
- Choose Obsidian, Light, or Graphite. The desktop app can run in the notification area.

The release includes a per-user installer, portable ZIP, SHA-256 checksums, and an optional macro pack. See [compatibility and known limits](docs/compatibility.md).
