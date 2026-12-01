# ResolutionTray

**English** | [Polski](README.pl.md)

A small Windows system tray app for changing screen resolution and refresh rate with a single click.

## Features

- **Resolution list**: every mode the graphics driver reports. These are the same options you see in *Settings → System → Display*. The current resolution is checked, and clicking another one applies it right away.
- **Keeps your refresh rate**: when you switch resolution, the current refresh rate stays if the new resolution supports it. If it doesn't, the highest available rate is used.
- **Refresh rate submenu**: lists every refresh rate (Hz) available for the current resolution.
- **Multi-monitor support**: each display gets its own submenu.
- **Safe changes**: after each change, a "Keep these display settings?" dialog appears. If you don't confirm within 15 seconds, the previous mode is restored, just like in Windows. This protects you from a black screen. You can turn the dialog off in the menu.
- **Starts with Windows**: autostart is enabled on first launch and can be toggled in the menu.
- **Single file, no dependencies**: one small `.exe` that runs on any Windows 10/11 out of the box.

## Usage

Right-click (or left-click) the monitor icon in the system tray to open the menu.

| Menu item | What it does |
|---|---|
| *Resolutions* | Click one to switch to it |
| **Częstotliwość odświeżania** (refresh rate) | Pick a refresh rate for the current resolution |
| **Pytaj o potwierdzenie zmian** | Turns the 15-second confirmation dialog on or off |
| **Uruchamiaj razem z Windows** | Turns autostart on or off |
| **Ustawienia ekranu Windows…** | Opens the Windows display settings |
| **Zamknij** | Quits the app |

> The app's interface is currently in Polish.

## Building

You don't need Visual Studio or the .NET SDK. The build script uses the C# compiler that ships with Windows (.NET Framework 4.x):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This produces `bin\ResolutionTray.exe`. You can move it anywhere you like. The next time it starts, the app updates its own autostart path.

## How it works

- Display modes come from the WinAPI `EnumDisplaySettings`. The list skips interlaced modes, modes in a different color depth, and modes below 800×600, matching what Windows Settings shows.
- Modes are applied with `ChangeDisplaySettingsEx`. Each mode is validated with `CDS_TEST` first, then applied and saved with `CDS_UPDATEREGISTRY`.
- Autostart is a value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Settings are stored in `HKCU\Software\ResolutionTray`.

## Project structure

- `src/Program.cs`: all of the code (WinAPI calls, tray menu, confirmation dialog, autostart)
- `src/app.manifest`: per-monitor DPI awareness, so the icon and menu stay sharp when scaling is on
- `build.ps1`: generates the icon (`src/app.ico`) and compiles the app

## Uninstalling

1. Turn off **Uruchamiaj razem z Windows** in the menu.
2. Close the app.
3. Delete the `.exe`.
4. Optionally, delete the `HKCU\Software\ResolutionTray` registry key.
