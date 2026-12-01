# Rid's Resolution Tray

**English** | [Polski](README.pl.md)

A Windows display manager that lives in the system tray. Switch screen resolution and refresh rate in a click, from a favorites overlay or with global hotkeys - always at your monitor's full refresh rate thanks to GPU scaling. It also shows detailed monitor and graphics card info and supports custom resolutions on NVIDIA graphics cards.

<p align="center">
  <img src="docs/screenshots/en/displays.png" alt="Main window - Displays screen" width="860">
</p>

## Download and install

You don't need to build anything. A ready-to-run `.exe` is attached to every [release](https://github.com/rideee/ResolutionTray/releases/latest).

### Option 1: one command (recommended)

Open **PowerShell** (press Win, type `powershell`, press Enter), paste this line and press Enter:

```powershell
irm https://raw.githubusercontent.com/rideee/ResolutionTray/main/install.ps1 | iex
```

The script downloads the latest release, checks its SHA-256 checksum, installs it to `%LOCALAPPDATA%\Programs\ResolutionTray`, adds a Start menu shortcut and starts the app. It doesn't need administrator rights. Run the same command again to update.

### Option 2: manual download

1. Open the [latest release](https://github.com/rideee/ResolutionTray/releases/latest) and download **`ResolutionTray.exe`** (or the `.zip` with the same file).
2. Move it to a folder where it can stay, e.g. `%LOCALAPPDATA%\Programs\ResolutionTray`. The app starts with Windows from this location, so don't leave it in Downloads.
3. Double-click `ResolutionTray.exe`.
4. If Windows shows **"Windows protected your PC"**, click **More info → Run anyway**. The warning appears because the app isn't digitally signed. If you downloaded the `.zip`, you can also right-click it → **Properties → Unblock** before extracting.

### After the first start

- The main window opens, and a monitor icon appears in the system tray next to the clock. If you don't see it, click the **^** arrow and drag the icon onto the taskbar.
- The app adds itself to Windows startup and from then on starts quietly in the tray.
- Right-click the icon for the resolution menu, double-click it to open the window, press **Win + `** for the favorites overlay.

### Update and uninstall

- **Update**: run the install command again, or close the app (**Exit** in the tray menu) and replace the `.exe` with the new one.
- **Uninstall**: see [Uninstalling](#uninstalling), or run:

  ```powershell
  & ([scriptblock]::Create((irm https://raw.githubusercontent.com/rideee/ResolutionTray/main/install.ps1))) -Uninstall
  ```

## Features

- **Tray menu** (right-click the icon): every resolution the graphics driver reports, the same ones you see in *Settings → System → Display*. Clicking a resolution applies it right away. Refresh rates are in a submenu.
- **Always full refresh rate**: the monitor keeps receiving its native signal (e.g. 5120×1440 @ 240 Hz) and only the desktop resolution changes. See [Always native signal](#always-native-signal-gpu-scaling).
- **Favorites**: click the heart next to a resolution. When you have at least one favorite, the tray menu shows only your favorites and the monitor's native resolution (the rest are in an "All resolutions" submenu). You can turn this off in Options.
- **Favorites overlay**: press **Win + `** (configurable) to show your favorite resolutions as tiles in the middle of the screen, always on top. Each tile shows the resolution, aspect ratio, megapixels and pixel count. Pick with the mouse, the arrow keys or Tab and Enter, or press the tile number (1-9). Esc closes it.
- **Hotkeys**: bind a global key combination (e.g. Ctrl + Alt + 1) to a specific resolution and refresh rate. Works system-wide, including in games. One click assigns Ctrl + Alt + 1…9 to your favorites.
- **Main window** (double-click the tray icon) with a side menu:
  - **Displays**: every connected monitor with its real name (from EDID, e.g. "Odyssey G95C"), desktop resolution, the actual signal sent to the monitor, connector and scaling, plus a resolution list with aspect ratios, refresh rates and labels (current, native, custom),
  - **Hotkeys**: the overlay hotkey and your resolution hotkeys,
  - **Custom resolutions** (NVIDIA only),
  - **Hardware**: monitor details from EDID (manufacturer, model, serial number, manufacture date, physical size), graphics card (driver version, VRAM, PCI ID) and Windows version, with a Copy to clipboard button,
  - **Options**, **About** and **Help**.
- **Custom resolutions** (**NVIDIA only**): add any resolution up to your monitor's native one. It runs at the full refresh rate, e.g. 240 Hz. See [Custom resolutions](#custom-resolutions-nvidia-only).
- **Safe changes**: after each change, a "Keep these display settings?" dialog appears. If you don't confirm in time (10, 15 or 30 seconds, set in Options), the previous mode comes back, just like in Windows.
- **Configuration export/import**: save all settings, favorites, hotkeys and custom resolutions to a JSON file and restore them later, e.g. after reinstalling Windows.
- **English and Polish**: English by default, Polish when Windows is set to Polish. You can also pick the language in Options.
- **Dark theme** (default), light theme, or follow the system theme. The theme applies to the window, the dialogs, the overlay and the tray menu.
- **Starts with Windows**: on startup the app goes straight to the tray, without opening the window.
- **Multi-monitor support**.
- **Single file, no dependencies**: one `.exe` (about 200 KB) that runs on any Windows 10/11 out of the box.

## Screenshots

<table>
  <tr>
    <td colspan="2" align="center"><img src="docs/screenshots/en/overlay.png" alt="Favorites overlay" width="820"><br><b>Favorites overlay</b> (Win + `)</td>
  </tr>
  <tr>
    <td align="center" width="50%"><img src="docs/screenshots/en/tray-menu.png" alt="Tray menu" width="260"><br><b>Tray menu</b> with favorites</td>
    <td align="center" width="50%"><img src="docs/screenshots/en/hotkeys.png" alt="Hotkeys" width="420"><br><b>Hotkeys</b></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/screenshots/en/custom-resolutions.png" alt="Custom resolutions" width="420"><br><b>Custom resolutions</b> (NVIDIA only)</td>
    <td align="center"><img src="docs/screenshots/en/options.png" alt="Options" width="420"><br><b>Options</b></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/screenshots/en/displays-light.png" alt="Light theme" width="420"><br><b>Light theme</b></td>
    <td align="center"><img src="docs/screenshots/en/help.png" alt="Help" width="420"><br><b>Help</b></td>
  </tr>
</table>

## Usage
| Action | Result |
|---|---|
| Right-click the tray icon | Menu with resolutions, refresh rates and quick settings |
| Double-click the tray icon | Opens the main window |
| **Win + `** | Opens the favorites overlay (change it in Hotkeys) |
| Your hotkeys (e.g. Ctrl + Alt + 1) | Switch straight to the assigned resolution |
| Run the `.exe` again | Opens the window of the copy that is already running |

## Always native signal (GPU scaling)

This option is on by default (Options → Changing resolution). When it's on, the monitor always receives its native signal (e.g. 5120×1440 @ 240 Hz) and only the desktop resolution changes. The graphics card scales the image, so every resolution runs at the full refresh rate, including ones the monitor itself would only accept at 60 Hz. Games and the desktop render at the resolution you picked.

How it works: the app uses the Windows DisplayConfig API (`SetDisplayConfig`). It changes only the source mode (the desktop) and keeps the target mode (the signal sent to the monitor) at the native timing, with GPU scaling. Windows Settings does the same thing internally.

You can choose how the image is scaled: **keep aspect ratio** (black bars), **stretch**, or **center** (no scaling). The Displays screen shows both the desktop resolution and the actual signal sent to the monitor.

This works on any graphics card. The range of resolutions depends on what the driver offers.

## Custom resolutions (NVIDIA only)

The NVIDIA driver only accepts desktop resolutions from its own list of modes, which it keeps in the registry (the `NV_Modes` value in the graphics card's key). The app adds your resolutions to this list. Combined with the always native signal option, they run at the full refresh rate.

1. In **Custom resolutions**, enter a width and height and click **Add**.
2. Click **Save to driver**. Windows asks for administrator rights.
3. Choose **Save and restart driver**. The screen goes black for a few seconds and open games may close. Restarting the computer also works.

Notes:

- A custom resolution can't be larger than the native one in either dimension, because the card can only scale the image down.
- Before the first change, the original `NV_Modes` value is backed up to `%LOCALAPPDATA%\ResolutionTray\NV_Modes_backup.txt`.
- The app only removes entries it added itself. It never touches the driver's default modes.
- A driver update may reset the list. In that case, click **Save to driver** again.
- AMD and Intel cards are not supported for custom resolutions yet. Everything else (switching modes, the native signal, favorites, hotkeys, the overlay) works on any graphics card.

## Changelog and roadmap

See [CHANGELOG.md](CHANGELOG.md) for what changed in each version and what is planned next.

## Requirements

- Windows 10 or 11.
- .NET Framework 4.8, which is built into Windows 10 (1903+) and Windows 11.
- Custom resolutions: an NVIDIA graphics card.

## Building

Only if you want to build it yourself - the [releases](https://github.com/rideee/ResolutionTray/releases) have a ready `.exe`. You don't need Visual Studio or the .NET SDK. The build script uses the C# compiler that ships with Windows (.NET Framework 4.x):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This produces `bin\ResolutionTray.exe`. You can move it anywhere you like. The next time it starts, the app updates its own autostart path.

## Project structure

| File | Contents |
|---|---|
| `src/Program.cs` | Entry point, app name, single instance, command-line arguments |
| `src/TrayApp.cs` | Tray icon and menu, hotkey handling |
| `src/MainForm.cs` | Main window: side menu, Displays, Custom resolutions, Options, About, Help |
| `src/MainForm.Pages.cs` | Hotkeys and Hardware screens, configuration export/import |
| `src/Overlay.cs` | Favorites overlay (tiles, keyboard and mouse navigation) |
| `src/Hotkeys.cs` | Global hotkeys (RegisterHotKey), hotkey field and list |
| `src/Display.cs` | Detecting monitors and modes, changing the mode, GPU scaling (DisplayConfig) |
| `src/NvModes.cs` | Custom resolutions on NVIDIA (`NV_Modes`) |
| `src/SystemInfo.cs` | Graphics card info (WMI, registry), EDID parsing, Windows version |
| `src/ConfigFile.cs` | Configuration export/import (JSON) |
| `src/Settings.cs` | Settings and autostart |
| `src/Lang.cs` | English and Polish translations |
| `src/Theme.cs` | Dark and light themes, menu renderer |
| `src/Controls.cs` | Themed controls (buttons, lists, cards, navigation) |
| `src/Dialogs.cs` | Dialogs and the confirmation flow for mode changes |
| `src/Native.cs` | WinAPI declarations |
| `build.ps1` | Generates the icon and compiles the app |
| `install.ps1` | Installer, updater and uninstaller for the latest release |

Settings are stored in `HKCU\Software\ResolutionTray`. Autostart is a value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Uninstalling

1. If you added custom resolutions, remove them in **Custom resolutions** and click **Save to driver**.
2. Turn off **Start with Windows** in Options → System.
3. Close the app (**Exit** in the tray menu).
4. Delete the `.exe`.
5. Optionally, delete the `HKCU\Software\ResolutionTray` registry key and the `%LOCALAPPDATA%\ResolutionTray` folder.

If you installed with the script, steps 2-4 are done by `install.ps1 -Uninstall` (see [Update and uninstall](#update-and-uninstall)).
