# Rid's Resolution Tray

**English** | [Polski](README.pl.md)

A small Windows system tray app for changing screen resolution and refresh rate. It also has a main window with details about your monitors and support for custom resolutions on NVIDIA graphics cards.

## Features

- **Tray menu** (right-click): every resolution the graphics driver reports, the same ones you see in *Settings → System → Display*. Clicking a resolution applies it right away. Refresh rates are in a submenu.
- **Main window** (double-click the tray icon):
  - every connected monitor with its real name (read from EDID, e.g. "Odyssey G95C"), connector, exact refresh rate, native resolution, scaling, orientation and position on the desktop,
  - a resolution list with aspect ratios, available refresh rates and labels (current, native, custom),
  - refresh rate selection and an Apply button. Double-clicking a resolution applies it immediately.
- **Favorites**: click the heart next to a resolution. When you have at least one favorite, the tray menu shows only your favorites and the monitor's native resolution (the rest are in an "All resolutions" submenu). You can turn this off in Options.
- **Side menu** in the main window with Displays, Custom resolutions, Options, About and Help screens.
- **Hotkeys**: bind a global key combination (e.g. Ctrl + Alt + 1) to a specific resolution and refresh rate. Works system-wide, including in games. One click assigns Ctrl + Alt + 1…9 to your favorites.
- **Favorites overlay**: press a hotkey (Ctrl + Alt + Space by default, configurable) to show your favorite resolutions as tiles in the middle of the screen, always on top. Each tile shows the resolution, aspect ratio, megapixels and pixel count. Pick with the mouse, arrow keys or Tab and Enter, or press the tile number (1-9). Esc closes it.
- **Hardware screen**: monitor details read from EDID (manufacturer, model, serial number, manufacture date, physical size), graphics card (driver version, VRAM, PCI ID) and Windows version, with a Copy to clipboard button.
- **Configuration export/import**: save all settings, favorites, hotkeys and custom resolutions to a JSON file and restore them later.
- **English and Polish**: English by default; Polish when Windows is set to Polish. You can also pick the language in Options.
- **Custom resolutions** (**NVIDIA only**): add any resolution up to your monitor's native one. It runs at the full refresh rate, e.g. 240 Hz (see [How custom resolutions work](#how-custom-resolutions-work-nvidia-only)).
- **Dark theme** (default), light theme, or follow the system theme. The theme applies to the window, the dialogs and the tray menu.
- **Safe changes**: after each change, a "Keep these display settings?" dialog appears. If you don't confirm within 15 seconds, the previous mode is restored, just like in Windows.
- **Starts with Windows**: on startup the app goes straight to the tray, without opening the window.
- **Multi-monitor support**.
- **Single file, no dependencies**: one small `.exe` that runs on any Windows 10/11 out of the box.

## Usage

| Action | Result |
|---|---|
| Right-click the tray icon | Menu with resolutions, refresh rates and settings |
| Double-click the tray icon | Opens the main window |
| Run the `.exe` again | Opens the window of the copy that is already running |

## Always native signal (GPU scaling)

This option is on by default. When it's on, the monitor always receives its native signal (e.g. 5120×1440 @ 240 Hz) and only the desktop resolution changes. The graphics card scales the image, so every resolution runs at the full refresh rate, including ones the monitor itself would only accept at 60 Hz. Games and the desktop render at the resolution you picked.

How it works: the app uses the Windows DisplayConfig API (`SetDisplayConfig`). It changes only the source mode (the desktop) and keeps the target mode (the signal sent to the monitor) at the native timing, with GPU scaling. Windows Settings does the same thing internally.

You can choose how the image is scaled: **keep aspect ratio** (black bars), **stretch**, or **center** (no scaling). The main window shows both the desktop resolution and the actual signal sent to the monitor.

## How custom resolutions work (NVIDIA only)

The NVIDIA driver only accepts desktop resolutions from its own list of modes, which it keeps in the registry (the `NV_Modes` value in the graphics card's key). ResolutionTray adds your resolutions to this list. Combined with the **always native signal** option, they run at the full refresh rate.

1. Enter a width and height in the **Custom resolutions** tab (Własne rozdzielczości) and click **Add** (Dodaj).
2. Click **Save to driver** (Zapisz w sterowniku). Windows asks for administrator rights.
3. The new resolutions appear after the graphics driver restarts. The app can restart it for you: the screen goes black for a few seconds and open games may close. Restarting the computer also works.

Notes:

- A custom resolution can't be larger than the native one in either dimension, because the card can only scale the image down.
- Before the first change, the original `NV_Modes` value is backed up to `%LOCALAPPDATA%\ResolutionTray\NV_Modes_backup.txt`.
- The app only removes entries it added itself. It never touches the driver's default modes.
- A driver update may reset the list. In that case, click **Save to driver** again.
- AMD and Intel cards are not supported yet for custom resolutions. Everything else (switching modes, the native signal, favorites, hotkeys) works on any graphics card.

## Building

You don't need Visual Studio or the .NET SDK. The build script uses the C# compiler that ships with Windows (.NET Framework 4.x):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This produces `bin\ResolutionTray.exe`. You can move it anywhere you like. The next time it starts, the app updates its own autostart path.

## Project structure

| File | Contents |
|---|---|
| `src/Program.cs` | Entry point, single instance, command-line arguments |
| `src/TrayApp.cs` | Tray icon and menu |
| `src/MainForm.cs` | Main window: navigation, Displays, Custom resolutions, Options, About, Help |
| `src/MainForm.Pages.cs` | Hotkeys and Hardware screens, configuration export/import |
| `src/Overlay.cs` | Favorites overlay (tiles, keyboard and mouse navigation) |
| `src/Hotkeys.cs` | Global hotkeys (RegisterHotKey), hotkey field and list |
| `src/SystemInfo.cs` | Graphics card info (WMI, registry), EDID parsing, Windows version |
| `src/ConfigFile.cs` | Configuration export/import (JSON) |
| `src/Lang.cs` | Polish and English translations |
| `src/Display.cs` | Detecting monitors and modes, changing the mode |
| `src/NvModes.cs` | Custom resolutions on NVIDIA (`NV_Modes`) |
| `src/Theme.cs` | Dark and light themes, menu renderer |
| `src/Controls.cs` | Themed controls (buttons, lists, cards) |
| `src/Dialogs.cs` | Dialogs and the confirmation flow for mode changes |
| `src/Settings.cs` | Settings and autostart |
| `src/Native.cs` | WinAPI declarations |
| `build.ps1` | Generates the icon and compiles the app |

Settings are stored in `HKCU\Software\ResolutionTray`. Autostart is a value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Uninstalling

1. If you added custom resolutions, remove them in the **Custom resolutions** tab and click **Save to driver**.
2. Turn off **Uruchamiaj razem z Windows** (start with Windows).
3. Close the app (**Zamknij** in the menu).
4. Delete the `.exe`.
5. Optionally, delete the `HKCU\Software\ResolutionTray` registry key.
