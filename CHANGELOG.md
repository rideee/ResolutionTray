# Changelog

**English** | [Polski](CHANGELOG.pl.md)

All notable changes to Rid's Resolution Tray. Downloads are on the [Releases](https://github.com/rideee/ResolutionTray/releases) page.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [semantic versioning](https://semver.org/).

## Roadmap

Ideas for future versions. Nothing here is promised, and the order can change. Suggestions are welcome in [Issues](https://github.com/rideee/ResolutionTray/issues).

### Planned

- **Custom resolutions on AMD cards** (experimental) - through the driver's list of extra scaled modes in the registry, with the same backup and undo as on NVIDIA. Needs testers with AMD cards.
- **Update notifications** - the app checks GitHub for a new release and offers to install it.
- **Per-monitor favorites** - separate favorite lists for each connected display.

### Ideas

- Custom resolutions on Intel graphics (through the Intel Graphics Control Library).
- Profiles: switch resolution automatically when a chosen game or app starts, and switch back when it closes.
- HDR on/off toggle in the tray menu and as a hotkey.
- Code signing, so Windows SmartScreen doesn't warn when you first run the app.
- Installation through `winget`.

## [Unreleased]

### Added

- This changelog with a roadmap, linked from the README and the About screen.

### Changed

- The About screen describes the app as a display manager instead of "a small tray app".

## [2.3.0] - 2026-12-01

First release with a ready-to-run `.exe` - [download](https://github.com/rideee/ResolutionTray/releases/tag/v2.3.0).

### Added

- **Favorites overlay**: a global hotkey (**Win + `** by default, configurable) shows your favorite resolutions as tiles in the middle of the screen, always on top. Each tile shows the resolution, aspect ratio, megapixels and pixel count. Pick with the mouse, arrow keys, Tab / Shift+Tab, Enter or the tile number (1-9). Esc or a click outside closes it.
- Overlay hotkey setting in Hotkeys, an overlay item in the tray menu, and the overlay hotkey in configuration export.
- **`install.ps1`**: one-command install from the latest release (checksum check, Start menu shortcut, autostart), update with the same command, and `-Uninstall`.
- Screenshots in the README.

### Changed

- Features available only on NVIDIA cards are clearly marked (badge in the side menu, on the Custom resolutions screen, in Hardware, Help and the README).
- Arrow keys in hints are drawn as vectors (the `↑` character was sometimes replaced by a colored emoji).
- The README was rewritten for the current version and got a Download and install section and a Requirements section.

### Fixed

- Graphical glitches while resizing the main window. The window is now drawn into one buffer, and lists and panels redraw fully on resize.
- A crash when closing the overlay (infinite recursion when releasing the overlay windows).

## [2.2.0] - 2026-12-01

### Added

- **Global hotkeys** bound to a specific resolution and refresh rate, with a screen to manage them, conflict detection ("taken by another app") and one-click Ctrl + Alt + 1…9 for favorites.
- **Hardware** screen: monitor details from EDID (manufacturer, model, serial number, manufacture date, physical size, EDID version), graphics card (driver version, driver date, VRAM, PCI ID) and Windows version, with Copy to clipboard.
- **Configuration export and import** to a JSON file (settings, favorites, hotkeys, custom resolutions, autostart).

### Changed

- New display name: **Rid's Resolution Tray**. The `.exe` file, registry keys and repository keep the name `ResolutionTray`.

## [2.1.0] - 2026-12-01

### Added

- **Favorites**: hearts on the resolution list. When you have favorites, the tray menu shows only them and the native resolution (the rest in an "All resolutions" submenu).
- **Side menu** in the main window with Displays, Custom resolutions, Options, About and Help screens.
- **Options** screen: theme, language, native signal, scaling, confirmation and confirmation time (10 / 15 / 30 s), tray favorites, autostart.
- **English** translation of the whole app. The language follows Windows (Polish on Polish Windows, English otherwise) or can be picked in Options.

## [2.0.0] - 2026-12-01

### Added

- **Main window** (double-click the tray icon): detected monitors with names read from EDID, connector, exact refresh rate and scaling, a resolution list with aspect ratios and refresh rate selection.
- **Dark theme** (default), plus light and system themes, in the window, dialogs and tray menu.
- **Custom resolutions on NVIDIA cards** through the driver's `NV_Modes` list, saved with administrator rights, with a backup and an optional driver restart.
- **Always native signal**: the monitor keeps its native mode (e.g. 5120×1440 @ 240 Hz) and only the desktop resolution changes, with GPU scaling through `SetDisplayConfig`. Every resolution runs at the full refresh rate. Scaling options: keep aspect ratio, stretch, center.
- The confirmation dialog restores the complete previous display configuration.

### Changed

- With autostart, the app starts straight to the tray without opening the window.

## [1.0.0] - 2026-12-01

### Added

- Tray app with a menu of every resolution and refresh rate the driver reports.
- "Keep these display settings?" confirmation that restores the previous mode after 15 seconds.
- Start with Windows, single instance, multi-monitor support.
- README in English and Polish.

[Unreleased]: https://github.com/rideee/ResolutionTray/compare/v2.3.0...HEAD
[2.3.0]: https://github.com/rideee/ResolutionTray/releases/tag/v2.3.0
[2.2.0]: https://github.com/rideee/ResolutionTray/commit/3c18020
[2.1.0]: https://github.com/rideee/ResolutionTray/commit/a67acfb
[2.0.0]: https://github.com/rideee/ResolutionTray/commit/efe422a
[1.0.0]: https://github.com/rideee/ResolutionTray/commit/70c1879
