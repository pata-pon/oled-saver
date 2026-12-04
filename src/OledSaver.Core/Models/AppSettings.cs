using System;
using System.Collections.Generic;
using System.Linq;

namespace OledSaver.Core.Models;

public sealed class AppSettings
{
	public const int CurrentSchemaVersion = 1;

	public int SchemaVersion { get; set; } = 1;

	public bool StartWithWindows { get; set; }

	public bool StartWithWindowsPrompted { get; set; }

	public string Theme { get; set; } = "default";

	public string HdrPolicy { get; set; } = "suspend";

	public bool DebugLogging { get; set; }

	public bool BlackoutAvailable { get; set; } = true;

	public int BlackoutMinutes { get; set; } = 5;

	public bool DarkMode { get; set; }

	public AutoThemeSettings AutoTheme { get; set; } = new AutoThemeSettings();

	public IdleDimSettings IdleDim { get; set; } = new IdleDimSettings();

	public ScheduleSettings Schedule { get; set; } = new ScheduleSettings();

	public bool FullscreenDimPauseEnabled { get; set; } = true;

	public CaptureAwarePauseSettings CaptureAwarePause { get; set; } = new CaptureAwarePauseSettings();

	public AmbientLightSettings AmbientLight { get; set; } = new AmbientLightSettings();

	public bool BreakRemindersEnabled { get; set; }

	public int BreakReminderMinutes { get; set; } = 20;

	public ScreensaverSettings Screensaver { get; set; } = new ScreensaverSettings();

	public StaticCareSettings StaticCare { get; set; } = new StaticCareSettings();

	public PanelCareSettings PanelCare { get; set; } = new PanelCareSettings();

	public List<ProcessProfile> Profiles { get; set; } = new List<ProcessProfile>();

	public List<DisplaySettings> Displays { get; set; } = new List<DisplaySettings>();

	public HotkeySettings Hotkeys { get; set; } = new HotkeySettings();

	public OsdSettings Osd { get; set; } = new OsdSettings();

	public AppSettings Clone()
	{
		return new AppSettings
		{
			SchemaVersion = SchemaVersion,
			StartWithWindows = StartWithWindows,
			StartWithWindowsPrompted = StartWithWindowsPrompted,
			Theme = Theme,
			DarkMode = DarkMode,
			AutoTheme = AutoTheme == null
				? new AutoThemeSettings()
				: new AutoThemeSettings
				{
					Enabled = AutoTheme.Enabled,
					ApplyToWindows = AutoTheme.ApplyToWindows,
					Mode = AutoTheme.Mode,
					DarkStart = AutoTheme.DarkStart,
					LightStart = AutoTheme.LightStart,
					Latitude = AutoTheme.Latitude,
					Longitude = AutoTheme.Longitude
				},
			HdrPolicy = HdrPolicy,
			DebugLogging = DebugLogging,
			BlackoutAvailable = BlackoutAvailable,
			BlackoutMinutes = BlackoutMinutes,
			IdleDim = IdleDim == null
				? new IdleDimSettings()
				: new IdleDimSettings
				{
					Enabled = IdleDim.Enabled,
					IdleMinutes = IdleDim.IdleMinutes,
					ExtraDimPercent = IdleDim.ExtraDimPercent
				},
			Schedule = Schedule == null
				? new ScheduleSettings()
				: new ScheduleSettings
				{
					Enabled = Schedule.Enabled,
					Mode = Schedule.Mode,
					StartTime = Schedule.StartTime,
					EndTime = Schedule.EndTime,
					TransitionMinutes = Schedule.TransitionMinutes,
					LevelPercent = Schedule.LevelPercent,
					Latitude = Schedule.Latitude,
					Longitude = Schedule.Longitude,
					WarmthEnabled = Schedule.WarmthEnabled,
					WarmthK = Schedule.WarmthK
				},
			FullscreenDimPauseEnabled = FullscreenDimPauseEnabled,
			CaptureAwarePause = CaptureAwarePause == null
				? new CaptureAwarePauseSettings()
				: new CaptureAwarePauseSettings
				{
					Enabled = CaptureAwarePause.Enabled,
					PauseOnRecordingApps = CaptureAwarePause.PauseOnRecordingApps
				},
			AmbientLight = AmbientLight == null
				? new AmbientLightSettings()
				: new AmbientLightSettings
				{
					Enabled = AmbientLight.Enabled,
					Sensitivity = AmbientLight.Sensitivity
				},
			BreakRemindersEnabled = BreakRemindersEnabled,
			BreakReminderMinutes = Math.Clamp(BreakReminderMinutes, 5, 180),
			StaticCare = StaticCare == null
				? new StaticCareSettings()
				: new StaticCareSettings
				{
					Enabled = StaticCare.Enabled,
					IdleMinutes = Math.Clamp(StaticCare.IdleMinutes, 1, 240),
					DurationSeconds = Math.Clamp(StaticCare.DurationSeconds, 5, 300),
					Opacity = Math.Clamp(StaticCare.Opacity, 0.01, 0.3),
					Pattern = ScreensaverPatterns.Normalize(StaticCare.Pattern),
					DisplayIds = StaticCare.DisplayIds == null ? new List<string>() : new List<string>(StaticCare.DisplayIds),
					RegionEnabled = StaticCare.RegionEnabled,
					RegionIdleMinutes = Math.Clamp(StaticCare.RegionIdleMinutes, 1, 240),
					RegionDurationSeconds = Math.Clamp(StaticCare.RegionDurationSeconds, 5, 300),
					RegionCooldownMinutes = Math.Clamp(StaticCare.RegionCooldownMinutes, 1, 240),
					RegionOpacity = Math.Clamp(StaticCare.RegionOpacity, 0.01, 0.3)
				},
			PanelCare = PanelCare == null
				? new PanelCareSettings()
				: new PanelCareSettings
				{
					StaticSessionReminderEnabled = PanelCare.StaticSessionReminderEnabled,
					StaticSessionReminderMinutes = Math.Clamp(PanelCare.StaticSessionReminderMinutes, 10, 360),
					RefreshEnabled = PanelCare.RefreshEnabled,
					RefreshTime = string.IsNullOrWhiteSpace(PanelCare.RefreshTime) ? "21:00" : PanelCare.RefreshTime,
					RefreshDurationSeconds = Math.Clamp(PanelCare.RefreshDurationSeconds, 10, 600),
					RefreshPattern = ScreensaverPatterns.Normalize(PanelCare.RefreshPattern)
				},
			Profiles = Profiles.Select((ProcessProfile profile) => profile.Clone()).ToList(),
			Screensaver = Screensaver == null
				? new ScreensaverSettings()
				: new ScreensaverSettings
				{
					Enabled = Screensaver.Enabled,
					IdleMinutes = Math.Clamp(Screensaver.IdleMinutes, 1, 240),
					Opacity = Math.Clamp(Screensaver.Opacity, 0.1, 1.0),
					Speed = Math.Clamp(Screensaver.Speed, 0.25, 4.0),
					Density = Math.Clamp(Screensaver.Density, 0.25, 4.0),
					PatternIds = ScreensaverPatterns.NormalizeList(Screensaver.PatternIds),
					DisplayIds = Screensaver.DisplayIds == null ? new List<string>() : new List<string>(Screensaver.DisplayIds)
				},
			Displays = Displays.Select((DisplaySettings display) => display.Clone()).ToList(),
			Hotkeys = Hotkeys.Clone(),
			Osd = new OsdSettings
			{
				Enabled = Osd.Enabled,
				DurationMs = Osd.DurationMs
			}
		};
	}
}
