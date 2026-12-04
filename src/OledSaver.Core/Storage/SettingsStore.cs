using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using OledSaver.Core.Hotkeys;
using OledSaver.Core.Models;

namespace OledSaver.Core.Storage;

public sealed class SettingsStore
{
	private readonly object _gate = new object();

	public string DirectoryPath { get; }

	public string FilePath { get; }

	public string BackupPath { get; }

	public static JsonSerializerOptions JsonOptions { get; } = CreateOptions();

	public SettingsStore(string? directory = null)
	{
		DirectoryPath = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OledSaver");
		FilePath = Path.Combine(DirectoryPath, "settings.json");
		BackupPath = FilePath + ".bak";
	}

	public AppSettings Load(out string? warning)
	{
		warning = null;
		string[] array = new string[2] { FilePath, BackupPath };
		foreach (string text in array)
		{
			if (!File.Exists(text))
			{
				continue;
			}
			try
			{
				AppSettings appSettings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(text), JsonOptions);
				if (appSettings == null)
				{
					warning = "Settings file was empty; defaults were used.";
					continue;
				}
				Normalize(appSettings);
				if (!string.Equals(text, FilePath, StringComparison.OrdinalIgnoreCase))
				{
					warning = "The settings backup was used because the main file was unreadable.";
				}
				return appSettings;
			}
			catch (Exception ex)
			{
				warning = "Could not read " + Path.GetFileName(text) + ": " + ex.Message;
			}
		}
		AppSettings appSettings2 = new AppSettings();
		Normalize(appSettings2);
		return appSettings2;
	}

	public void Save(AppSettings settings)
	{
		Normalize(settings);
		lock (_gate)
		{
			Directory.CreateDirectory(DirectoryPath);
			string contents = JsonSerializer.Serialize(settings, JsonOptions);
			string text = FilePath + ".tmp";
			try
			{
				File.WriteAllText(text, contents);
				if (File.Exists(FilePath))
				{
					File.Copy(FilePath, BackupPath, overwrite: true);
				}
				File.Move(text, FilePath, overwrite: true);
			}
			finally
			{
				if (File.Exists(text))
				{
					try
					{
						File.Delete(text);
					}
					catch
					{
					}
				}
			}
		}
	}

	public static void Normalize(AppSettings settings)
	{
		settings.SchemaVersion = 1;
		settings.Theme = (string.IsNullOrWhiteSpace(settings.Theme) ? "default" : settings.Theme);
		settings.HdrPolicy = "suspend";
		AppSettings appSettings = settings;
		if (appSettings.Hotkeys == null)
		{
			HotkeySettings hotkeySettings = (appSettings.Hotkeys = new HotkeySettings());
		}
		appSettings = settings;
		if (appSettings.Osd == null)
		{
			OsdSettings osdSettings = (appSettings.Osd = new OsdSettings());
		}
		settings.Osd.DurationMs = Math.Clamp(settings.Osd.DurationMs, 300, 10000);
		settings.BlackoutMinutes = Math.Clamp(settings.BlackoutMinutes, 1, 120);
		appSettings = settings;
		if (appSettings.IdleDim == null)
		{
			IdleDimSettings idleDimSettings = (appSettings.IdleDim = new IdleDimSettings());
		}
		settings.IdleDim.IdleMinutes = Math.Clamp(settings.IdleDim.IdleMinutes, 1, 240);
		settings.IdleDim.ExtraDimPercent = Math.Clamp(settings.IdleDim.ExtraDimPercent, 0, 100);
		appSettings = settings;
		if (appSettings.Schedule == null)
		{
			ScheduleSettings scheduleSettings = (appSettings.Schedule = new ScheduleSettings());
		}
		settings.Schedule.Mode = (string.Equals(settings.Schedule.Mode, "sunset", StringComparison.OrdinalIgnoreCase) ? "sunset" : "fixed");
		settings.Schedule.StartTime = NormalizeTime(settings.Schedule.StartTime, "23:00");
		settings.Schedule.EndTime = NormalizeTime(settings.Schedule.EndTime, "07:00");
		settings.Schedule.TransitionMinutes = Math.Clamp(settings.Schedule.TransitionMinutes, 0, 180);
		settings.Schedule.LevelPercent = Math.Clamp(settings.Schedule.LevelPercent, 0, 100);
		settings.Schedule.Latitude = Math.Clamp(settings.Schedule.Latitude, -90.0, 90.0);
		settings.Schedule.Longitude = Math.Clamp(settings.Schedule.Longitude, -180.0, 180.0);
		settings.Schedule.WarmthK = Math.Clamp(settings.Schedule.WarmthK, 2200, 6500);
		appSettings = settings;
		if (appSettings.CaptureAwarePause == null)
		{
			CaptureAwarePauseSettings captureAwarePauseSettings = (appSettings.CaptureAwarePause = new CaptureAwarePauseSettings());
		}
		appSettings = settings;
		if (appSettings.AmbientLight == null)
		{
			AmbientLightSettings ambientLightSettings = (appSettings.AmbientLight = new AmbientLightSettings());
		}
		settings.AmbientLight.Sensitivity = Math.Clamp(settings.AmbientLight.Sensitivity, 0.25, 4.0);
		settings.BreakReminderMinutes = Math.Clamp(settings.BreakReminderMinutes, 5, 180);
		appSettings = settings;
		if (appSettings.Screensaver == null)
		{
			ScreensaverSettings screensaverSettings = (appSettings.Screensaver = new ScreensaverSettings());
		}
		if (settings.Profiles == null)
		{
			settings.Profiles = new List<ProcessProfile>();
		}
		settings.Profiles = (from @group in settings.Profiles.Where((ProcessProfile profile) => !string.IsNullOrWhiteSpace(profile.ProcessName)).GroupBy((ProcessProfile profile) => profile.ProcessName.Trim(), StringComparer.OrdinalIgnoreCase)
			select @group.First()).ToList();
		foreach (ProcessProfile profile in settings.Profiles)
		{
			profile.ProcessName = profile.ProcessName.Trim();
			profile.LevelPercent = Math.Clamp(profile.LevelPercent, 0, 100);
		}
		appSettings = settings;
		StaticCareSettings staticCareSettings;
		if (appSettings.StaticCare == null)
		{
			staticCareSettings = (appSettings.StaticCare = new StaticCareSettings());
		}
		appSettings = settings;
		if (appSettings.PanelCare == null)
		{
			PanelCareSettings panelCareSettings = (appSettings.PanelCare = new PanelCareSettings());
		}
		appSettings = settings;
		if (appSettings.Profiles == null)
		{
			List<ProcessProfile> list = (appSettings.Profiles = new List<ProcessProfile>());
		}
		settings.StaticCare.IdleMinutes = Math.Clamp(settings.StaticCare.IdleMinutes, 1, 240);
		settings.StaticCare.DurationSeconds = Math.Clamp(settings.StaticCare.DurationSeconds, 5, 300);
		settings.StaticCare.Opacity = Math.Clamp(settings.StaticCare.Opacity, 0.01, 0.3);
		if (string.IsNullOrWhiteSpace(settings.StaticCare.Pattern))
		{
			settings.StaticCare.Pattern = "glyphRain";
		}
		staticCareSettings = settings.StaticCare;
		if (staticCareSettings.DisplayIds == null)
		{
			List<string> list3 = (staticCareSettings.DisplayIds = new List<string>());
		}
		settings.StaticCare.RegionIdleMinutes = Math.Clamp(settings.StaticCare.RegionIdleMinutes, 1, 240);
		settings.StaticCare.RegionDurationSeconds = Math.Clamp(settings.StaticCare.RegionDurationSeconds, 5, 300);
		settings.StaticCare.RegionCooldownMinutes = Math.Clamp(settings.StaticCare.RegionCooldownMinutes, 1, 240);
		settings.StaticCare.RegionOpacity = Math.Clamp(settings.StaticCare.RegionOpacity, 0.01, 0.3);
		settings.PanelCare.StaticSessionReminderMinutes = Math.Clamp(settings.PanelCare.StaticSessionReminderMinutes, 10, 360);
		settings.PanelCare.RefreshDurationSeconds = Math.Clamp(settings.PanelCare.RefreshDurationSeconds, 10, 600);
		if (string.IsNullOrWhiteSpace(settings.PanelCare.RefreshTime))
		{
			settings.PanelCare.RefreshTime = "21:00";
		}
		else
		{
			settings.PanelCare.RefreshTime = NormalizeTime(settings.PanelCare.RefreshTime, "21:00");
		}
		if (string.IsNullOrWhiteSpace(settings.PanelCare.RefreshPattern))
		{
			settings.PanelCare.RefreshPattern = "glyphRain";
		}
		if (settings.Screensaver.PatternIds.Count == 0)
		{
			settings.Screensaver.PatternIds = new ScreensaverSettings().PatternIds;
		}
		appSettings = settings;
		if (appSettings.Displays == null)
		{
			List<DisplaySettings> list5 = (appSettings.Displays = new List<DisplaySettings>());
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<DisplaySettings> list7 = new List<DisplaySettings>();
		foreach (DisplaySettings display in settings.Displays)
		{
			if (!string.IsNullOrWhiteSpace(display.Id) && hashSet.Add(display.Id))
			{
				DisplaySettings displaySettings = display;
				if (displaySettings.Name == null)
				{
					string text = (displaySettings.Name = string.Empty);
				}
				display.ExtraDimPercent = Math.Clamp(display.ExtraDimPercent, 0, 100);
				display.Mode = (Enum.IsDefined(display.Mode) ? display.Mode : DisplayMode.Auto);
				list7.Add(display);
			}
		}
		settings.Displays = list7;
		settings.Hotkeys.DimDown = NormalizeGesture(settings.Hotkeys.DimDown, "Ctrl+Alt+Down");
		settings.Hotkeys.DimUp = NormalizeGesture(settings.Hotkeys.DimUp, "Ctrl+Alt+Up");
		settings.Hotkeys.Toggle = NormalizeGesture(settings.Hotkeys.Toggle, "Ctrl+Alt+D");
		settings.Hotkeys.Reset = NormalizeGesture(settings.Hotkeys.Reset, "Ctrl+Alt+Shift+R");
	}

	private static string NormalizeGesture(string? value, string fallback)
	{
		if (!HotkeyGesture.TryParse(value, out var _))
		{
			return fallback;
		}
		return value;
	}

	private static string NormalizeTime(string? value, string fallback)
	{
		if (TimeSpan.TryParseExact(value, "hh\\:mm", null, out var result))
		{
			return $"{(int)result.TotalHours:00}:{result.Minutes:00}";
		}
		return fallback;
	}

	private static JsonSerializerOptions CreateOptions()
	{
		return new JsonSerializerOptions
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			PropertyNameCaseInsensitive = true,
			WriteIndented = true,
			Converters = { (JsonConverter)new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
		};
	}
}
