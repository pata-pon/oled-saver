# Rebuild notes

The original `C:\Dev\OLED Saver` source tree was lost. The last shipped portable build (`publish-test\OledSaver.exe`, ~72 MB, built 2026-10-28) survived and was used as the recovery source.

## Recovery method

1. The running app had extracted its single-file bundle to `%TEMP%\.net\OledSaver\<id>`.
2. The managed assemblies were copied to `_recovery\bin`:
   - `OledSaver.dll` (host / services)
   - `OledSaver.Core.dll`
   - `OledSaver.Windows.dll`
   - `OledSaver.Ui.dll`
3. `ilspycmd -p` decompiled each assembly back into a compilable project, including:
   - C# source
   - XAML recovered from BAML resources
   - the embedded `monogram-extended.ttf` font
4. The projects were reorganised into `src/` with a new SDK-style solution and clean project files.

## What was recovered

- Full feature set: per-display dimming, gamma/DDC/CI/overlay, recovery, settings, profiles, hotkeys, OSD, idle dim, schedule, blackout, break reminders, panel care, static care, regional care, screensaver, inspection, tray.
- All WPF windows and theme dictionaries.
- The monogram pixel font used by the glyph-rain screensaver.

## What was reconstructed

- `.csproj` files, solution file, `Directory.Build.props`
- Application icon (`assets/OledSaverPixIcon.ico`, generated from the recovered PNG)
- Tests (the test assembly was never part of the shipped bundle)
- Documentation, credits, and publish tooling

## Known follow-ups

- Code signing for Smart App Control compatibility.
- The screensaver only starts on displays set to **Overlay** mode; consider explaining that in the UI when no eligible display exists.
- Tray behavior, dark-theme contrast, info buttons, and screensaver visuals still need a human visual pass on a real desktop.
