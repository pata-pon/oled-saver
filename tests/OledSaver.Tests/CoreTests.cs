using System.Globalization;
using System.Text.Json;
using OledSaver.Core.Hotkeys;
using OledSaver.Core.Models;
using OledSaver.Core.Policy;
using OledSaver.Core.Services;
using OledSaver.Core.Storage;

namespace OledSaver.Tests;

internal static class CoreTests
{
    public static IEnumerable<TestCase> All()
    {
        yield return new TestCase("DimmingPolicy.ClampPercent clamps to 0-100", () =>
        {
            Assert.Equal(0, DimmingPolicy.ClampPercent(-5), "negative should clamp to 0");
            Assert.Equal(0, DimmingPolicy.ClampPercent(0), "0 should remain 0");
            Assert.Equal(42, DimmingPolicy.ClampPercent(42), "in-range should pass through");
            Assert.Equal(100, DimmingPolicy.ClampPercent(100), "100 should remain 100");
            Assert.Equal(100, DimmingPolicy.ClampPercent(150), "above 100 should clamp");
        });

        yield return new TestCase("DimmingPolicy: 0% is true no-op for gamma, overlay, and hardware target", () =>
        {
            Assert.Equal(1.0, DimmingPolicy.GammaFactor(0), "0% gamma should be identity factor");
            Assert.Equal((byte)0, DimmingPolicy.OverlayAlpha(0), "0% overlay alpha should be 0");
            Assert.Equal(120u, DimmingPolicy.HardwareTarget(120, 1, 200, 0), "0% hardware should keep baseline");
        });

        yield return new TestCase("DimmingPolicy.GammaFactor and OverlayAlpha clamp and hit documented maxima", () =>
        {
            Assert.True(Math.Abs(0.2 - DimmingPolicy.GammaFactor(100)) < 1e-12, "100% gamma factor should be 0.2");
            Assert.True(Math.Abs(0.2 - DimmingPolicy.GammaFactor(999)) < 1e-12, "over-100 gamma should clamp to 0.2");
            Assert.Equal(1.0, DimmingPolicy.GammaFactor(-10), "under-0 gamma should clamp");
            Assert.Equal((byte)204, DimmingPolicy.OverlayAlpha(100), "100% overlay alpha");
            Assert.Equal((byte)204, DimmingPolicy.OverlayAlpha(999), "over-100 overlay should clamp");
            Assert.Equal((byte)0, DimmingPolicy.OverlayAlpha(-10), "under-0 overlay should clamp");
        });

        yield return new TestCase("DimmingPolicy.HardwareTarget clamps to monitor range and minimum 1", () =>
        {
            uint atMaxDim = DimmingPolicy.HardwareTarget(100, 10, 100, 100);
            Assert.Equal(20u, atMaxDim, "100% dim should target 20% of baseline");
            uint belowMin = DimmingPolicy.HardwareTarget(5, 10, 100, 100);
            Assert.Equal(10u, belowMin, "result should clamp to minimum");
            uint aboveMax = DimmingPolicy.HardwareTarget(500, 10, 100, 0);
            Assert.Equal(100u, aboveMax, "result should clamp to maximum");
            uint minFloor = DimmingPolicy.HardwareTarget(0, 0, 0, 100);
            Assert.Equal(1u, minFloor, "minimum should never be below 1");
        });

        yield return new TestCase("DimmingPolicy.ResolveAuto selects mechanism by HDR/gamma availability", () =>
        {
            Assert.Equal(EffectiveMechanism.HdrSuspended, DimmingPolicy.ResolveAuto(hdrActive: true, gammaAvailable: true), "HDR active wins");
            Assert.Equal(EffectiveMechanism.HdrSuspended, DimmingPolicy.ResolveAuto(hdrActive: true, gammaAvailable: false), "HDR active wins even without gamma");
            Assert.Equal(EffectiveMechanism.Overlay, DimmingPolicy.ResolveAuto(hdrActive: false, gammaAvailable: false), "no gamma falls back to overlay");
            Assert.Equal(EffectiveMechanism.Gamma, DimmingPolicy.ResolveAuto(hdrActive: false, gammaAvailable: true), "gamma preferred when available");
        });

        yield return new TestCase("DimmingPolicy.Describe returns readable names", () =>
        {
            Assert.Equal("Auto", DimmingPolicy.Describe(DisplayMode.Auto), "DisplayMode.Auto");
            Assert.Equal("HDR suspended", DimmingPolicy.Describe(EffectiveMechanism.HdrSuspended), "EffectiveMechanism.HdrSuspended");
            Assert.Equal("Blacked out", DimmingPolicy.Describe(EffectiveMechanism.Blackout), "EffectiveMechanism.Blackout");
            Assert.Equal("Off", DimmingPolicy.Describe(EffectiveMechanism.None), "EffectiveMechanism.None");
        });

        yield return new TestCase("AppSettings.Clone deep-copies nested objects and collections", () =>
        {
            AppSettings original = new();
            original.Displays.Add(new DisplaySettings { Id = "d1", Name = "Main", ExtraDimPercent = 30 });
            original.Profiles.Add(new ProcessProfile { ProcessName = "game.exe", Action = ProcessProfileAction.ForceLevel, LevelPercent = 50 });
            original.StaticCare.DisplayIds.Add("d1");
            original.Screensaver.PatternIds.Add("custom");
            original.Hotkeys.DimUp = "Ctrl+Alt+F9";
            original.AutoTheme.DarkStart = "21:00";

            AppSettings clone = original.Clone();
            clone.Displays[0].Name = "Changed";
            clone.Profiles[0].ProcessName = "other.exe";
            clone.StaticCare.DisplayIds.Add("d2");
            clone.Screensaver.PatternIds.Add("other");
            clone.Hotkeys.DimUp = "Ctrl+Alt+F10";
            clone.Osd.DurationMs = 5000;
            clone.AutoTheme.DarkStart = "22:00";

            Assert.Equal("Main", original.Displays[0].Name, "display name should be isolated");
            Assert.Equal("game.exe", original.Profiles[0].ProcessName, "profile should be isolated");
            Assert.Equal(1, original.StaticCare.DisplayIds.Count, "static care display ids should be isolated");
            Assert.Equal(5, original.Screensaver.PatternIds.Count, "screensaver pattern ids should be isolated");
            Assert.Equal("Ctrl+Alt+F9", original.Hotkeys.DimUp, "hotkeys should be isolated");
            Assert.Equal(1200, original.Osd.DurationMs, "OSD should be isolated");
            Assert.Equal("21:00", original.AutoTheme.DarkStart, "auto theme settings should be isolated");
        });

        yield return new TestCase("AppSettings.Clone clamps out-of-range values", () =>
        {
            AppSettings original = new();
            original.BreakReminderMinutes = 999;
            original.StaticCare.Opacity = 5.0;
            original.StaticCare.DurationSeconds = -1;
            original.PanelCare.RefreshDurationSeconds = 9999;
            original.Screensaver.Opacity = 0.0;
            original.Screensaver.Speed = 99.0;

            AppSettings clone = original.Clone();

            Assert.Equal(180, clone.BreakReminderMinutes, "break reminder should clamp to 180");
            Assert.Equal(0.3, clone.StaticCare.Opacity, "static care opacity should clamp to 0.3");
            Assert.Equal(5, clone.StaticCare.DurationSeconds, "static care duration should clamp to min 5");
            Assert.Equal(600, clone.PanelCare.RefreshDurationSeconds, "refresh duration should clamp to 600");
            Assert.Equal(0.1, clone.Screensaver.Opacity, "screensaver opacity should clamp to 0.1");
            Assert.Equal(4.0, clone.Screensaver.Speed, "screensaver speed should clamp to 4.0");
        });

        yield return new TestCase("SettingsStore.Normalize migrates legacy 'starfield' pattern to 'glyphRain'", () =>
        {
            AppSettings settings = new();
            settings.StaticCare.Pattern = "starfield";
            settings.PanelCare.RefreshPattern = "starfield";

            SettingsStore.Normalize(settings);

            Assert.Equal("glyphRain", settings.StaticCare.Pattern, "StaticCare.Pattern legacy starfield should normalize to glyphRain");
            Assert.Equal("glyphRain", settings.PanelCare.RefreshPattern, "PanelCare.RefreshPattern legacy starfield should normalize to glyphRain");
        });

        yield return new TestCase("SettingsStore.Normalize clamps, defaults, and deduplicates", () =>
        {
            AppSettings settings = new()
            {
                SchemaVersion = 99,
                Theme = " ",
                HdrPolicy = "anything",
                BlackoutMinutes = 0,
                BreakReminderMinutes = 1,
                IdleDim = new IdleDimSettings { IdleMinutes = 0, ExtraDimPercent = 500 },
                Schedule = new ScheduleSettings { Mode = "SUNSET", StartTime = "bad", EndTime = "25:99", TransitionMinutes = -1, LevelPercent = 101, Latitude = 999, Longitude = -999, WarmthK = 1 },
                AutoTheme = new AutoThemeSettings { Mode = "SUNSET", DarkStart = "bad", LightStart = "25:99", Latitude = 999, Longitude = -999 },
                AmbientLight = new AmbientLightSettings { Sensitivity = 0.0 },
                StaticCare = new StaticCareSettings { Pattern = "", Opacity = 0, IdleMinutes = 0, DurationSeconds = 0, RegionIdleMinutes = 0, RegionDurationSeconds = 0, RegionCooldownMinutes = 0, RegionOpacity = 0 },
                PanelCare = new PanelCareSettings { RefreshTime = "", RefreshPattern = "", RefreshDurationSeconds = 1, StaticSessionReminderMinutes = 1 },
                Profiles = new List<ProcessProfile>
                {
                    new() { ProcessName = " Game.exe ", LevelPercent = 200 },
                    new() { ProcessName = "game.exe", LevelPercent = -1 },
                    new() { ProcessName = " ", LevelPercent = 50 },
                },
                Displays = new List<DisplaySettings>
                {
                    new() { Id = "d1", Name = null!, ExtraDimPercent = 999, Mode = (DisplayMode)999 },
                    new() { Id = "d1", Name = "dup", ExtraDimPercent = 10 },
                    new() { Id = " ", Name = "bad", ExtraDimPercent = 10 },
                },
                Hotkeys = new HotkeySettings { DimDown = "not-a-hotkey", DimUp = "Ctrl+Alt+Up", Toggle = "Ctrl+Alt+D", Reset = "Ctrl+Alt+Shift+R" },
                Osd = new OsdSettings { DurationMs = 1 }
            };

            SettingsStore.Normalize(settings);

            Assert.Equal(1, settings.SchemaVersion, "schema should normalize to 1");
            Assert.Equal("default", settings.Theme, "empty theme should default");
            Assert.Equal("suspend", settings.HdrPolicy, "hdr policy should normalize");
            Assert.Equal(1, settings.BlackoutMinutes, "blackout minutes clamp");
            Assert.Equal(5, settings.BreakReminderMinutes, "break reminder clamp");
            Assert.Equal(1, settings.IdleDim.IdleMinutes, "idle dim minutes clamp");
            Assert.Equal(100, settings.IdleDim.ExtraDimPercent, "idle dim percent clamp");
            Assert.Equal("sunset", settings.Schedule.Mode, "sunset mode preserved case-insensitively");
            Assert.Equal("23:00", settings.Schedule.StartTime, "bad start time falls back");
            Assert.Equal("07:00", settings.Schedule.EndTime, "bad end time falls back");
            Assert.Equal(0, settings.Schedule.TransitionMinutes, "transition minutes clamp");
            Assert.Equal(100, settings.Schedule.LevelPercent, "schedule level clamp");
            Assert.Equal(90.0, settings.Schedule.Latitude, "latitude clamp");
            Assert.Equal(-180.0, settings.Schedule.Longitude, "longitude clamp");
            Assert.Equal(2200, settings.Schedule.WarmthK, "warmth clamp");
            Assert.Equal("sunset", settings.AutoTheme.Mode, "auto theme sunset mode preserved case-insensitively");
            Assert.Equal("20:00", settings.AutoTheme.DarkStart, "bad auto dark time falls back");
            Assert.Equal("07:00", settings.AutoTheme.LightStart, "bad auto light time falls back");
            Assert.Equal(90.0, settings.AutoTheme.Latitude, "auto theme latitude clamp");
            Assert.Equal(-180.0, settings.AutoTheme.Longitude, "auto theme longitude clamp");
            Assert.Equal(0.25, settings.AmbientLight.Sensitivity, "ambient sensitivity clamp");
            Assert.Equal("glyphRain", settings.StaticCare.Pattern, "empty static care pattern defaults");
            Assert.Equal(0.01, settings.StaticCare.Opacity, "static opacity clamp");
            Assert.Equal("21:00", settings.PanelCare.RefreshTime, "empty refresh time defaults");
            Assert.Equal("glyphRain", settings.PanelCare.RefreshPattern, "empty refresh pattern defaults");
            Assert.Equal(1, settings.Profiles.Count, "profiles should be deduped by process name");
            Assert.Equal("Game.exe", settings.Profiles[0].ProcessName, "first profile name should be trimmed/preserved");
            Assert.Equal(100, settings.Profiles[0].LevelPercent, "profile level clamp");
            Assert.Equal(1, settings.Displays.Count, "duplicate/invalid displays removed");
            Assert.Equal(string.Empty, settings.Displays[0].Name, "null display name normalized");
            Assert.Equal(100, settings.Displays[0].ExtraDimPercent, "display dim clamp");
            Assert.Equal(DisplayMode.Auto, settings.Displays[0].Mode, "invalid display mode defaults to Auto");
            Assert.Equal("Ctrl+Alt+Down", settings.Hotkeys.DimDown, "invalid hotkey falls back");
            Assert.Equal(300, settings.Osd.DurationMs, "osd duration clamp");
        });

        yield return new TestCase("SettingsStore round-trips settings and creates backup on save", () =>
        {
            string dir = CreateTempDir();
            try
            {
                SettingsStore store = new(dir);
                AppSettings settings = new();
                settings.Theme = "test-theme";
                settings.Displays.Add(new DisplaySettings { Id = "display-1", Name = "OLED", ExtraDimPercent = 25, Mode = DisplayMode.Gamma });
                settings.Hotkeys.DimUp = "Ctrl+Alt+F12";

                store.Save(settings);
                Assert.True(File.Exists(store.FilePath), "settings file should exist after save");

                store.Save(settings.Clone());
                Assert.True(File.Exists(store.BackupPath), "backup should exist after second save");

                AppSettings loaded = store.Load(out string? warning);
                Assert.Null(warning, "round-trip load should not warn");
                Assert.Equal("test-theme", loaded.Theme, "theme should round-trip");
                Assert.Equal(1, loaded.Displays.Count, "display count should round-trip");
                Assert.Equal("OLED", loaded.Displays[0].Name, "display name should round-trip");
                Assert.Equal(DisplayMode.Gamma, loaded.Displays[0].Mode, "display mode should round-trip");
                Assert.Equal("Ctrl+Alt+F12", loaded.Hotkeys.DimUp, "hotkey should round-trip");
            }
            finally
            {
                DeleteTempDir(dir);
            }
        });

        yield return new TestCase("SettingsStore falls back to defaults on corrupt file and uses backup when main is corrupt", () =>
        {
            string dir = CreateTempDir();
            try
            {
                SettingsStore store = new(dir);
                Directory.CreateDirectory(dir);
                File.WriteAllText(store.FilePath, "{ not json");
                AppSettings defaults = store.Load(out string? warning);
                Assert.NotNull(warning, "corrupt main file should produce warning");
                Assert.Equal(1, defaults.SchemaVersion, "defaults should be returned");
                Assert.Equal("default", defaults.Theme, "default theme expected");

                AppSettings good = new() { Theme = "backup-theme" };
                File.WriteAllText(store.BackupPath, JsonSerializer.Serialize(good, SettingsStore.JsonOptions));
                File.WriteAllText(store.FilePath, "{ still broken");
                AppSettings fromBackup = store.Load(out string? backupWarning);
                Assert.NotNull(backupWarning, "backup fallback should warn");
                Assert.True(backupWarning!.Contains("backup", StringComparison.OrdinalIgnoreCase), "warning should mention backup");
                Assert.Equal("backup-theme", fromBackup.Theme, "backup theme should be loaded");
            }
            finally
            {
                DeleteTempDir(dir);
            }
        });

        yield return new TestCase("HotkeyGesture.TryParse accepts valid gestures and rejects invalid input", () =>
        {
            Assert.True(HotkeyGesture.TryParse("Ctrl+Alt+Down", out HotkeyGesture gesture), "valid gesture should parse");
            Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, gesture.Modifiers, "modifiers should parse");
            Assert.Equal(40u, gesture.VirtualKey, "Down key should parse");

            Assert.True(HotkeyGesture.TryParse("ctrl+shift+f12", out HotkeyGesture lower), "case-insensitive parse should work");
            Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Shift, lower.Modifiers, "lowercase modifiers");
            Assert.Equal(123u, lower.VirtualKey, "F12 vk");

            Assert.False(HotkeyGesture.TryParse("", out _), "empty should reject");
            Assert.False(HotkeyGesture.TryParse("Ctrl+Alt", out _), "missing key should reject");
            Assert.False(HotkeyGesture.TryParse("A", out _), "missing modifier should reject");
            Assert.False(HotkeyGesture.TryParse("Ctrl+Alt+Bogus", out _), "unknown key should reject");
            Assert.False(HotkeyGesture.TryParse("Ctrl+Alt+Down+Up", out _), "multiple keys should reject");
        });

        yield return new TestCase("HotkeyGesture.ToString formats and round-trips canonical gestures", () =>
        {
            Assert.True(HotkeyGesture.TryParse("Ctrl+Alt+Shift+Win+F1", out HotkeyGesture gesture), "parse full modifier gesture");
            string text = gesture.ToString();
            Assert.Equal("Ctrl+Alt+Shift+Win+F1", text, "formatted gesture should be canonical");
            Assert.True(HotkeyGesture.TryParse(text, out HotkeyGesture roundTrip), "formatted gesture should parse");
            Assert.Equal(gesture, roundTrip, "round-trip should preserve gesture");
        });

        yield return new TestCase("PanelCareTracker.AddActiveSeconds accumulates per display and ignores inactive/invalid input", () =>
        {
            string dir = CreateTempDir();
            try
            {
                PanelCareTracker tracker = new(new PanelCareStore(dir));
                DisplayState d1 = new() { Id = "d1", Name = "One" };
                DisplayState d2 = new() { Id = "d2", Name = "Two" };

                tracker.AddActiveSeconds(new[] { d1, d2 }, 10, active: true);
                tracker.AddActiveSeconds(new[] { d1 }, 5, active: false);
                tracker.AddActiveSeconds(new[] { d1 }, 0, active: true);
                tracker.AddActiveSeconds(new[] { d1 }, -1, active: true);

                PanelCareDay today = tracker.State.Days.Single();
                Assert.Equal(DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), today.Date, "day should be today");
                Assert.Equal(10.0, today.ActiveSeconds, "only active positive seconds should count");
                Assert.Equal(10.0, today.DisplaySeconds["d1"], "d1 seconds");
                Assert.Equal(10.0, today.DisplaySeconds["d2"], "d2 seconds");
            }
            finally
            {
                DeleteTempDir(dir);
            }
        });

        yield return new TestCase("PanelCareTracker.RecordStaticSession ignores <30s and keeps longest", () =>
        {
            string dir = CreateTempDir();
            try
            {
                PanelCareTracker tracker = new(new PanelCareStore(dir));
                tracker.RecordStaticSession(29.9);
                Assert.Equal(0.0, tracker.State.LongestStaticSeconds, "below 30s should be ignored");
                tracker.RecordStaticSession(30.0);
                Assert.Equal(30.0, tracker.State.LongestStaticSeconds, "30s should be recorded");
                tracker.RecordStaticSession(45.0);
                Assert.Equal(45.0, tracker.State.LongestStaticSeconds, "longer session should replace");
                tracker.RecordStaticSession(40.0);
                Assert.Equal(45.0, tracker.State.LongestStaticSeconds, "shorter session should not replace");
            }
            finally
            {
                DeleteTempDir(dir);
            }
        });

        yield return new TestCase("PanelCareTracker.GetSummary computes weekly hours, score, and refresh label", () =>
        {
            string dir = CreateTempDir();
            try
            {
                PanelCareTracker tracker = new(new PanelCareStore(dir));
                DateTime today = DateTime.Now.Date;
                tracker.State.Days.Clear();
                tracker.State.Days.Add(new PanelCareDay { Date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ActiveSeconds = 2 * 3600 });
                tracker.State.Days.Add(new PanelCareDay { Date = today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ActiveSeconds = 3 * 3600 });
                tracker.State.Days.Add(new PanelCareDay { Date = today.AddDays(-8).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ActiveSeconds = 10 * 3600 }); // outside 7-day window
                tracker.State.LongestStaticSeconds = 90 * 60;
                tracker.RecordRefresh(today.AddDays(-1));

                PanelCareSummary summary = tracker.GetSummary(new PanelCareSettings(), new StaticCareSettings());

                Assert.Equal(5.0, summary.ActiveHoursThisWeek, "only last 7 days should count");
                Assert.Equal(90.0, summary.LongestStaticMinutes, "longest static minutes should round");
                Assert.Equal(today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), summary.LastRefreshDate, "last refresh date");
                Assert.True(summary.CareScore >= 0 && summary.CareScore <= 100, "score should be clamped");
                Assert.True(summary.ScoreLabel is "Healthy" or "Moderate" or "Watch" or "Tired", "score label should be known");
            }
            finally
            {
                DeleteTempDir(dir);
            }
        });

        yield return new TestCase("PanelCareTracker.GetSummary score thresholds return expected labels", () =>
        {
            string dir = CreateTempDir();
            try
            {
                PanelCareTracker tracker = new(new PanelCareStore(dir));
                DateTime today = DateTime.Now.Date;
                tracker.State.Days.Clear();
                tracker.State.LastRefreshDate = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                tracker.State.LongestStaticSeconds = 0;
                PanelCareSummary healthy = tracker.GetSummary(new PanelCareSettings(), new StaticCareSettings());
                Assert.Equal("Healthy", healthy.ScoreLabel, "fresh refresh and no usage should be healthy");
                Assert.Equal(100, healthy.CareScore, "score should cap at 100");

                tracker.State.LastRefreshDate = null;
                tracker.State.Days.Add(new PanelCareDay { Date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ActiveSeconds = 80 * 3600 });
                tracker.State.LongestStaticSeconds = 200 * 60;
                PanelCareSummary tired = tracker.GetSummary(new PanelCareSettings(), new StaticCareSettings());
                Assert.Equal("Tired", tired.ScoreLabel, "heavy usage should be tired");
                Assert.True(tired.CareScore < 40, "tired score should be below 40");
            }
            finally
            {
                DeleteTempDir(dir);
            }
        });

        yield return new TestCase("PanelCareStore round-trip, backup fallback, and normalization prune to 90 days", () =>
        {
            string dir = CreateTempDir();
            try
            {
                PanelCareStore store = new(dir);
                PanelCareState state = new();
                for (int i = 0; i < 95; i++)
                {
                    state.Days.Add(new PanelCareDay
                    {
                        Date = DateTime.Now.Date.AddDays(-i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        ActiveSeconds = i
                    });
                }
                state.LongestStaticSeconds = -5;
                store.Save(state);
                store.Save(state); // second save creates .bak from previous main file
                Assert.True(File.Exists(store.FilePath), "panel care file should exist");
                Assert.True(File.Exists(store.BackupPath), "backup should exist after second save");

                PanelCareState loaded = store.Load();
                Assert.Equal(90, loaded.Days.Count, "should keep newest 90 days");
                Assert.Equal(0.0, loaded.LongestStaticSeconds, "negative longest static should normalize to 0");

                File.WriteAllText(store.FilePath, "{ broken");
                PanelCareState backupLoaded = store.Load();
                Assert.Equal(90, backupLoaded.Days.Count, "corrupt main should fall back to backup");
            }
            finally
            {
                DeleteTempDir(dir);
            }
        });

        yield return new TestCase("DisplaySettings defaults and Clone preserve values", () =>
        {
            DisplaySettings settings = new();
            Assert.Equal(string.Empty, settings.Id, "default id");
            Assert.Equal(string.Empty, settings.Name, "default name");
            Assert.True(settings.Enabled, "enabled by default");
            Assert.Equal(DisplayMode.Auto, settings.Mode, "auto mode default");
            Assert.Equal(0, settings.ExtraDimPercent, "0 dim default");

            DisplaySettings clone = settings.Clone();
            clone.Id = "x";
            clone.Name = "y";
            clone.Enabled = false;
            clone.Mode = DisplayMode.Overlay;
            clone.ExtraDimPercent = 33;
            Assert.Equal(string.Empty, settings.Id, "clone should not mutate original id");
            Assert.Equal(DisplayMode.Auto, settings.Mode, "clone should not mutate original mode");
        });

        yield return new TestCase("DisplayState defaults and computed properties reflect state", () =>
        {
            DisplayState state = new() { Id = "d1" };
            Assert.True(state.Enabled, "enabled default");
            Assert.Equal(0, state.ExtraDimPercent, "dim default");
            Assert.Equal(DisplayMode.Auto, state.Mode, "mode default");
            Assert.Equal(EffectiveMechanism.None, state.Effective, "effective default");
            Assert.Equal("0%", state.ExtraDimText, "extra dim text");
            Assert.Equal("Not applied", state.Status, "default status");
            Assert.False(state.HasError, "no error by default");
            Assert.False(state.HasNotice, "no notice by default");
            Assert.True(state.CanDim, "can dim by default");

            state.HdrEnabled = true;
            Assert.False(state.CanDim, "HDR active should prevent dimming");
            Assert.Equal("HDR active - dimming suspended", state.HdrText, "HDR active text");

            state.HdrEnabled = false;
            state.IsPaused = true;
            Assert.False(state.CanDim, "paused should prevent dimming");

            state.IsPaused = false;
            state.Effective = EffectiveMechanism.Gamma;
            Assert.True(state.IsActiveDimming, "gamma is active dimming");
            state.Effective = EffectiveMechanism.Overlay;
            Assert.True(state.IsActiveDimming, "overlay is active dimming");
            state.Effective = EffectiveMechanism.Hardware;
            Assert.True(state.IsActiveDimming, "hardware is active dimming");
            state.Effective = EffectiveMechanism.Paused;
            Assert.False(state.IsActiveDimming, "paused is not active dimming");
        });

        yield return new TestCase("DisplayBounds.Contains uses inclusive start and exclusive end", () =>
        {
            DisplayBounds bounds = new(10, 20, 100, 50);
            Assert.True(bounds.Contains(10, 20), "top-left inclusive");
            Assert.True(bounds.Contains(109, 69), "bottom-right edge inside");
            Assert.False(bounds.Contains(110, 69), "right edge exclusive");
            Assert.False(bounds.Contains(109, 70), "bottom edge exclusive");
            Assert.False(bounds.Contains(9, 20), "left of bounds");
        });

        yield return new TestCase("RecoveryStore round-trips, reports missing/corrupt state, and deletes", () =>
        {
            string dir = CreateTempDir();
            try
            {
                RecoveryStore store = new(dir);
                Assert.False(store.Exists, "new store should not exist");
                RecoveryState? missing = store.Load(out string? missingWarning);
                Assert.Null(missing, "missing file returns null");
                Assert.Null(missingWarning, "missing file should not warn");

                RecoveryState state = new()
                {
                    Gamma = new List<GammaRecovery> { new() { DisplayId = "d1", GdiDeviceName = @"\\.\DISPLAY1", Ramp = new ushort[] { 1, 2, 3 } } },
                    Hardware = new List<HardwareRecovery> { new() { DisplayId = "d1", GdiDeviceName = @"\\.\DISPLAY1", Baseline = 80, LastWritten = 20 } }
                };
                store.Save(state);
                Assert.True(store.Exists, "saved store should exist");

                RecoveryState? loaded = store.Load(out string? warning);
                Assert.Null(warning, "load should not warn");
                Assert.NotNull(loaded, "loaded state should exist");
                Assert.Equal(1, loaded!.Gamma.Count, "gamma count");
                Assert.Equal(80u, loaded.Hardware[0].Baseline, "hardware baseline");
                Assert.False(loaded.IsEmpty, "state with entries is not empty");

                store.Delete();
                Assert.False(store.Exists, "delete should remove file");

                Directory.CreateDirectory(dir);
                File.WriteAllText(store.FilePath, "not json");
                RecoveryState? corrupt = store.Load(out string? corruptWarning);
                Assert.Null(corrupt, "corrupt should return null");
                Assert.NotNull(corruptWarning, "corrupt should warn");
            }
            finally
            {
                DeleteTempDir(dir);
            }
        });

        yield return new TestCase("RecoveryState.IsEmpty reflects gamma and hardware collections", () =>
        {
            RecoveryState state = new();
            Assert.True(state.IsEmpty, "default is empty");
            state.Gamma.Add(new GammaRecovery());
            Assert.False(state.IsEmpty, "gamma makes non-empty");
            state.Gamma.Clear();
            state.Hardware.Add(new HardwareRecovery());
            Assert.False(state.IsEmpty, "hardware makes non-empty");
        });

        yield return new TestCase("SettingsStore.Normalize normalizes schedule and panel refresh times", () =>
        {
            AppSettings settings = new();
            settings.Schedule.StartTime = "1:05";
            settings.Schedule.EndTime = "07:00";
            settings.PanelCare.RefreshTime = "09:30";
            SettingsStore.Normalize(settings);
            Assert.Equal("01:05", settings.Schedule.StartTime, "single-digit start hour should be padded");
            Assert.Equal("07:00", settings.Schedule.EndTime, "valid end should remain");
            Assert.Equal("09:30", settings.PanelCare.RefreshTime, "valid refresh time should normalize/retain");

            settings.Schedule.StartTime = "07:05";
            settings.Schedule.EndTime = "08:06";
            SettingsStore.Normalize(settings);
            Assert.Equal("07:05", settings.Schedule.StartTime, "valid start should normalize");
            Assert.Equal("08:06", settings.Schedule.EndTime, "valid end should normalize");
        });

        yield return new TestCase("SchedulePlanner reports fixed-window state, ramps, and overnight windows", () =>
        {
            ScheduleSettings schedule = new()
            {
                Enabled = true,
                Mode = "fixed",
                StartTime = "23:00",
                EndTime = "07:00",
                TransitionMinutes = 10,
                LevelPercent = 80
            };

            SchedulePreview midday = SchedulePlanner.Describe(schedule, new DateTime(2026, 1, 1, 12, 0, 0));
            Assert.False(midday.IsActive, "midday should be outside the window");
            Assert.Equal(0, midday.TargetPercent, "inactive target should be 0");
            Assert.Equal(new DateTime(2026, 1, 1, 23, 0, 0), midday.NextChange, "next change should be the start");
            Assert.True(midday.Summary.Contains("starts 23:00"), "summary should mention the next start");

            SchedulePreview lateNight = SchedulePlanner.Describe(schedule, new DateTime(2026, 1, 1, 23, 30, 0));
            Assert.True(lateNight.IsActive, "late night should be active");
            Assert.Equal(80, lateNight.TargetPercent, "past the transition the full level applies");
            Assert.Equal(new DateTime(2026, 1, 2, 7, 0, 0), lateNight.NextChange, "next change should be the end");

            SchedulePreview afterMidnight = SchedulePlanner.Describe(schedule, new DateTime(2026, 1, 2, 1, 0, 0));
            Assert.True(afterMidnight.IsActive, "overnight windows must remain active after midnight");
            Assert.Equal(80, afterMidnight.TargetPercent, "after midnight should still apply the full level");
            Assert.True(afterMidnight.Summary.Contains("ends 07:00"), "summary should mention the end");

            SchedulePreview ending = SchedulePlanner.Describe(schedule, new DateTime(2026, 1, 2, 6, 55, 0));
            Assert.Equal(40, ending.TargetPercent, "the closing transition should ramp the level down");
        });

        yield return new TestCase("SchedulePlanner reports sunset mode and invalid settings", () =>
        {
            DateTime date = new(2026, 6, 21, 0, 0, 0);
            (DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(date, 40.0, -74.0);
            Assert.True(sunrise < sunset, "sunrise should precede sunset");

            ScheduleSettings schedule = new()
            {
                Enabled = true,
                Mode = "sunset",
                TransitionMinutes = 45,
                LevelPercent = 80,
                Latitude = 40.0,
                Longitude = -74.0
            };

            SchedulePreview afterSunset = SchedulePlanner.Describe(schedule, sunset.AddMinutes(30));
            Assert.True(afterSunset.IsActive, "after sunset should be active");
            Assert.Equal(53, afterSunset.TargetPercent, "sunset transition should ramp up");
            Assert.True(afterSunset.Summary.Contains("sunrise"), "next change should be sunrise");

            SchedulePreview daytime = SchedulePlanner.Describe(schedule, sunrise.AddHours(1));
            Assert.False(daytime.IsActive, "daytime should be inactive");
            Assert.Equal(0, daytime.TargetPercent, "daytime target should be 0");
            Assert.True(daytime.Summary.Contains("sunset"), "next change should be sunset");

            schedule.Mode = "fixed";
            schedule.StartTime = "nope";
            SchedulePreview invalid = SchedulePlanner.Describe(schedule, date);
            Assert.False(invalid.IsActive, "invalid times should not be active");
            Assert.True(invalid.Summary.Contains("HH:mm"), "invalid summary should explain the format");

            schedule.Enabled = false;
            SchedulePreview disabled = SchedulePlanner.Describe(schedule, date);
            Assert.Equal("Schedule is off.", disabled.Summary, "disabled summary");
        });

        yield return new TestCase("AutoThemePlanner follows fixed dark and light boundaries", () =>
        {
            AutoThemeSettings settings = new()
            {
                Enabled = true,
                Mode = "fixed",
                DarkStart = "20:00",
                LightStart = "07:00"
            };

            DateTime day = new(2026, 1, 1, 0, 0, 0);
            Assert.False(AutoThemePlanner.IsDarkNow(settings, day.AddHours(19)), "19:00 should be light");
            Assert.True(AutoThemePlanner.IsDarkNow(settings, day.AddHours(20)), "20:00 should switch to dark");
            Assert.True(AutoThemePlanner.IsDarkNow(settings, day.AddHours(23)), "late evening should be dark");
            Assert.True(AutoThemePlanner.IsDarkNow(settings, day.AddDays(1).AddHours(2)), "after midnight should stay dark");
            Assert.False(AutoThemePlanner.IsDarkNow(settings, day.AddDays(1).AddHours(7)), "07:00 should switch to light");

            AutoThemePreview evening = AutoThemePlanner.Describe(settings, day.AddHours(19));
            Assert.False(evening.IsDark, "evening preview should be light");
            Assert.Equal(day.AddHours(20), evening.NextChange, "next change should be dark start");
            Assert.True(evening.Summary.Contains("dark 20:00"), "summary should name the dark start");

            AutoThemePreview night = AutoThemePlanner.Describe(settings, day.AddHours(22));
            Assert.True(night.IsDark, "night preview should be dark");
            Assert.Equal(day.AddDays(1).AddHours(7), night.NextChange, "next change should be light start");
            Assert.True(night.Summary.Contains("light 07:00"), "summary should name the light start");

            settings.DarkStart = "01:00";
            settings.LightStart = "06:00";
            Assert.True(AutoThemePlanner.IsDarkNow(settings, day.AddHours(2)), "same-day dark window should work");
            Assert.False(AutoThemePlanner.IsDarkNow(settings, day.AddHours(7)), "same-day window should end");
        });

        yield return new TestCase("AutoThemePlanner follows sunrise and sunset and rejects invalid input", () =>
        {
            DateTime date = new(2026, 6, 21, 0, 0, 0);
            (DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(date, 40.0, -74.0);

            AutoThemeSettings settings = new()
            {
                Enabled = true,
                Mode = "sunset",
                Latitude = 40.0,
                Longitude = -74.0
            };

            Assert.True(AutoThemePlanner.IsDarkNow(settings, sunset.AddMinutes(30)), "after sunset should be dark");
            Assert.False(AutoThemePlanner.IsDarkNow(settings, sunrise.AddHours(1)), "daytime should be light");

            AutoThemePreview night = AutoThemePlanner.Describe(settings, sunset.AddMinutes(30));
            Assert.True(night.Summary.Contains("sunrise"), "night summary should name sunrise");
            AutoThemePreview day = AutoThemePlanner.Describe(settings, sunrise.AddHours(1));
            Assert.True(day.Summary.Contains("sunset"), "day summary should name sunset");

            settings.Mode = "fixed";
            settings.DarkStart = "nope";
            AutoThemePreview invalid = AutoThemePlanner.Describe(settings, date);
            Assert.True(invalid.Summary.Contains("HH:mm"), "invalid times should explain the format");

            settings.Enabled = false;
            Assert.Equal("Automatic theme switching is off.", AutoThemePlanner.Describe(settings, date).Summary, "disabled summary");
        });

        yield return new TestCase("SettingsStore.Normalize repairs equal auto theme boundaries", () =>
        {
            AppSettings settings = new();
            settings.AutoTheme.DarkStart = "09:00";
            settings.AutoTheme.LightStart = "09:00";
            SettingsStore.Normalize(settings);
            Assert.Equal("20:00", settings.AutoTheme.DarkStart, "equal boundaries should restore the dark default");
            Assert.Equal("07:00", settings.AutoTheme.LightStart, "equal boundaries should restore the light default");
        });

        yield return new TestCase("SettingsStore.Normalize pads single-digit time hours", () =>
        {
            AppSettings settings = new();
            settings.Schedule.StartTime = "7:05";
            settings.AutoTheme.DarkStart = "8:30";
            settings.AutoTheme.LightStart = "6:15";
            SettingsStore.Normalize(settings);
            Assert.Equal("07:05", settings.Schedule.StartTime, "schedule time should pad the hour");
            Assert.Equal("08:30", settings.AutoTheme.DarkStart, "auto dark time should pad the hour");
            Assert.Equal("06:15", settings.AutoTheme.LightStart, "auto light time should pad the hour");
        });

        yield return new TestCase("SolarCalculator clamps extreme latitudes instead of throwing", () =>
        {
            (DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(new DateTime(2026, 12, 21), 999.0, 999.0);
            Assert.True(sunrise < sunset, "extreme inputs should return usable local times");
        });
    }

    private static string CreateTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "OledSaver.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void DeleteTempDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup for temp test data.
        }
    }
}
