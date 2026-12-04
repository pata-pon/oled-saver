# OLED Saver

A passive, tray-first Windows 11 utility that reduces OLED burn-in risk and eye strain with per-display dimming, panel-care tools, and a procedural screensaver.

This repository is a clean rebuild recovered from the last shipped portable executable after the original source tree was lost.

## Status

- Windows 11, .NET 10, WPF
- Portable, self-contained single-file publish
- No telemetry, no network access, no administrator rights
- Per-display Hardware (DDC/CI), Gamma, and Overlay dimming
- Screensaver, panel care, schedule, idle dimming, profiles, hotkeys, OSD

## Build

```powershell
dotnet build OledSaver.slnx -c Debug
dotnet run --project src/OledSaver.App/OledSaver.App.csproj
```

## Publish

```powershell
./scripts/publish.ps1
```

The publish script produces `publish/OledSaver.exe` (compressed, self-contained, single file).

## Documentation

- `docs/REBUILD.md` - recovery and rebuild notes
- `docs/INSPIRATION.md` - comparable tools and design references
- `docs/CREDITS.md` - third-party assets and licenses
