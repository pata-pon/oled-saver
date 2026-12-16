# OLED Saver

OLED Saver is a Windows 11, tray-first WPF utility for reducing OLED burn-in risk and eye strain with per-display dimming, automation, panel-care tools, and a procedural screensaver.

This repository is a clean rebuild recovered from the last shipped portable executable. Recovery details are in [`docs/REBUILD.md`](docs/REBUILD.md).

## Design principles

- **Passive:** applies dimming and care features without requiring constant interaction.
- **No administrator rights:** runs as a normal user (`asInvoker`).
- **No telemetry / no network access:** designed to run locally with settings stored on disk.
- **Tray-first:** lives in the system tray with a quick panel for common controls.
- **Portable:** publishes as a self-contained single-file executable.

## Features

### Dimming

- Per-display extra dimming from 0-100%.
- Display modes: **Auto**, **Hardware (DDC/CI)**, **Gamma**, **Overlay**, and **Off**.
- HDR-aware suspension when HDR is active.
- Per-display blackout with configurable timer.
- Display identify and inspection tools.
- Reset-all-dimming action and panic restore on exit/failure paths.

### Automation

- **Schedule:** fixed time window or sunset mode, transition minutes, target level, and optional warmth (color temperature) during schedule.
- **Idle dim:** apply extra dim after a configurable idle period.
- **Process profiles:** match foreground process names to actions: suspend dimming, force a dim level, or blackout; optionally apply to all displays.
- **Hotkeys:** configurable dim down/up, toggle, and reset gestures.
- **Break reminders:** optional tray reminder at a configurable interval.
- **Automatic theme:** switch the app between dark and light by fixed times or sunrise/sunset. Optionally apply the same mode to Windows and apps that follow the system theme.

### Comfort / panel care

- **Fullscreen pause:** suspends dimming for fullscreen/maximized foreground windows.
- **Capture-aware pause:** suspends dimming when selected recording/capture apps are foreground.
- **Static care:** full-display idle pattern overlay for a short duration.
- **Regional care:** periodic low-opacity regional overlay while active.
- **Static session reminder:** tray reminder when the same foreground app stays on screen for too long.
- **Scheduled refresh:** optional daily refresh pattern run at a configured time.
- **Care summary:** tracks active hours, longest static session, refresh date, and a simple care score.

### Screensaver

- Idle-triggered procedural screensaver on eligible overlay displays.
- Patterns: **Glyph rain**, **Bouncing mascot**, **Fireflies**, and **Pixel aquarium**.
- Configurable idle minutes, opacity, speed, density, pattern selection, and display selection.

### App shell

- System tray icon with quick actions.
- Quick panel near tray.
- Settings window with General, Displays, Hotkeys, Profiles, Scheduling, Panel care, Screensaver, and About pages.
- OSD feedback for hotkey actions.
- Dark mode/theme support.
- Optional start-with-Windows registration.
- Debug logging and diagnostics report generation.
- Recovery state for restoring gamma/hardware changes after unexpected exits.

## Screenshots

Settings — General (dark):

![Settings General dark](docs/screenshots/01-settings-general-dark.png)

Settings — General (light):

![Settings General light](docs/screenshots/02-settings-general-light.png)

Settings — Displays:

![Settings Displays](docs/screenshots/03-settings-displays-dark.png)

Settings — About:

![Settings About](docs/screenshots/04-settings-about-dark.png)

Quick panel (dark):

![Quick panel dark](docs/screenshots/05-quickpanel-dark.png)

Quick panel (light):

![Quick panel light](docs/screenshots/06-quickpanel-light.png)

## Requirements

- **OS:** Windows 11
- **Architecture:** x64
- **Runtime:** .NET 10 Desktop runtime is not required for the self-contained publish; building from source requires the .NET 10 SDK.

## Linux (Python edition)

WPF doesn't run on Linux, so the `linux` branch carries a Python port of the
dimming core (the C# app remains the Windows build):

```bash
sudo pacman -S brightnessctl ddcutil tesseract   # hardware dimming tools
python3 -m venv .venv
.venv/bin/pip install -r requirements.txt
.venv/bin/python -m oledsaver status            # enumerate + report
.venv/bin/python -m oledsaver --dry-run set eDP-1 30
.venv/bin/python -m oledsaver set eDP-1 30      # apply manual extra dim
.venv/bin/python -m oledsaver run               # daemon: schedule + idle engine
.venv/bin/python -m oledsaver gui               # quick panel
.venv/bin/python -m oledsaver reset             # restore original brightness
```

Mode mapping: **Hardware** → `brightnessctl` (backlight) or `ddcutil` VCP
0x10 (external monitors); **Gamma** → `gammastep` when installed (warns
otherwise); **Overlay** → translucent fullscreen windows (GUI); **Auto**
picks hardware when available else overlay. Displays are enumerated via
`hyprctl monitors`; idle via logind IdleHint; foreground/fullscreen via
`hyprctl activewindow` (process profiles + fullscreen pause). Original
brightness values are saved to a recovery file before the first change and
restored on `reset`, clean exit, or next start after a crash — same contract
as the Windows build. Settings live in
`~/.config/oled-saver/settings.json`. Verified on Omarchy/Arch (Hyprland,
single eDP panel): 15 engine tests pass, CLI reads real hardware state
(dry-run verified end-to-end), GUI launches offscreen.

Not ported yet: tray quick panel, hotkeys/OSD, panel-care patterns, the
other three screensaver patterns (glyph rain ships), HDR suspension.

## Build, run, test, publish

```powershell
# Build (Debug)
.\scripts\build.ps1

# Build (Release)
.\scripts\build.ps1 -Configuration Release

# Run from source
dotnet run --project src/OledSaver.App/OledSaver.App.csproj

# Test (dependency-free harness, no test framework required)
dotnet run --project tests/OledSaver.Tests -c Debug -- --windows
```

The harness prints `Passed: N  Failed: M` and exits non-zero on failure.

```powershell
# Publish self-contained win-x64 single-file executable
.\scripts\publish.ps1

# Optional: custom output directory or uncompressed single file
.\scripts\publish.ps1 -OutputDir publish -NoCompression
```

The publish script stops if an `OledSaver` process is running, publishes to `publish\OledSaver.exe` by default, and prints the output size and SHA-256.

## Portable usage and data locations

The published `OledSaver.exe` is self-contained and can be run from a portable folder.

| Path | Purpose |
| --- | --- |
| `%APPDATA%\OledSaver\settings.json` | Main settings file |
| `%APPDATA%\OledSaver\settings.json.bak` | Settings backup |
| `%APPDATA%\OledSaver\panelcare.json` | Panel care history/state |
| `%LOCALAPPDATA%\OledSaver\logs\app.log` | Debug/application log (when enabled) |
| `%LOCALAPPDATA%\OledSaver\logs\` | Crash reports |

## Screensaver patterns and font credit

Built-in screensaver patterns:

- Glyph rain
- Bouncing mascot
- Fireflies
- Pixel aquarium

The glyph-rain screensaver uses the **Monogram / monogram-extended** pixel font by Vinicius Menezio (datagoblin), https://datagoblin.itch.io/monogram, licensed CC0. See [`docs/CREDITS.md`](docs/CREDITS.md) for full credits and license scope.

## Troubleshooting

- **Smart App Control blocks the EXE:** freshly built unsigned executables can be blocked by Windows Smart App Control. For distribution, sign the executable with a trusted code-signing certificate.
- **Dimming looks wrong after a crash/display change:** OLED Saver writes recovery state and attempts to restore gamma/hardware changes on startup and shutdown. Use **Reset all dimming** from the tray menu if a display remains in an unexpected state.
- **Hardware/DDC/CI unavailable:** some monitors do not expose writable DDC/CI brightness controls. Use Auto, Gamma, or Overlay mode for that display.
- **HDR is active:** dimming is suspended while HDR is enabled by design.
- **Automatic theme does not update an app:** only apps that follow the Windows system theme update immediately. Apps with their own theme setting may need a restart or a manual change. Windows theme changes are written to the current user's settings and do not require administrator rights.

## Project layout

| Path | Description |
| --- | --- |
| `src/OledSaver.App/` | WPF app entry point, tray/controller, app services |
| `src/OledSaver.Core/` | Models, settings/storage, policy, logging, core services |
| `src/OledSaver.Windows/` | Windows integration: display enumeration, gamma, overlay, DDC/CI, startup/recovery |
| `src/OledSaver.Ui/` | WPF windows, themes, screensaver patterns, UI controls |
| `tests/OledSaver.Tests/` | Dependency-free Core test harness |
| `assets/` | Application icon and artwork |
| `docs/` | Rebuild notes, credits, handoff notes |
| `scripts/` | Build and publish scripts |

## License / credits

See [`docs/CREDITS.md`](docs/CREDITS.md). Third-party CC0 assets and project-owned code/assets are identified separately.
