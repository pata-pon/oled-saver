using System;
using System.Globalization;
using OledSaver.Core.Models;

namespace OledSaver.Core.Services;

/// <summary>
/// A human-readable snapshot of the automatic theme schedule.
/// </summary>
public readonly record struct AutoThemePreview(bool IsDark, DateTime? NextChange, string Summary);

/// <summary>
/// Decides whether the automatic theme should be dark at a given time.
/// Fixed mode uses a dark/light boundary pair; solar mode follows local
/// sunrise and sunset. All calculations are offline.
/// </summary>
public static class AutoThemePlanner
{
	public static bool IsDarkNow(AutoThemeSettings settings, DateTime now)
	{
		if (!settings.Enabled)
		{
			return false;
		}

		if (IsSolarMode(settings))
		{
			(DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(now.Date, settings.Latitude, settings.Longitude);
			if (sunset <= sunrise)
			{
				return false;
			}

			return now >= sunset || now < sunrise;
		}

		if (!TryGetFixedWindow(settings, out TimeSpan darkStart, out TimeSpan lightStart))
		{
			return false;
		}

		TimeSpan time = now.TimeOfDay;
		return darkStart < lightStart
			? time >= darkStart && time < lightStart
			: time >= darkStart || time < lightStart;
	}

	public static DateTime? NextChange(AutoThemeSettings settings, DateTime now)
	{
		if (!settings.Enabled)
		{
			return null;
		}

		if (IsSolarMode(settings))
		{
			(DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(now.Date, settings.Latitude, settings.Longitude);
			if (sunset <= sunrise)
			{
				return null;
			}
			if (now < sunrise)
			{
				return sunrise;
			}
			if (now < sunset)
			{
				return sunset;
			}
			return SolarCalculator.Calculate(now.Date.AddDays(1), settings.Latitude, settings.Longitude).Sunrise;
		}

		if (!TryGetFixedWindow(settings, out TimeSpan darkStart, out TimeSpan lightStart))
		{
			return null;
		}

		DateTime todayDark = now.Date + darkStart;
		DateTime todayLight = now.Date + lightStart;
		DateTime? next = null;
		foreach (DateTime candidate in new[] { todayDark, todayLight })
		{
			if (candidate > now && (!next.HasValue || candidate < next.Value))
			{
				next = candidate;
			}
		}

		if (!next.HasValue)
		{
			next = now.Date.AddDays(1) + (darkStart < lightStart ? darkStart : lightStart);
		}

		return next;
	}

	public static AutoThemePreview Describe(AutoThemeSettings settings, DateTime now)
	{
		if (!settings.Enabled)
		{
			return new AutoThemePreview(false, null, "Automatic theme switching is off.");
		}

		if (IsSolarMode(settings))
		{
			(DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(now.Date, settings.Latitude, settings.Longitude);
			if (sunset <= sunrise)
			{
				return new AutoThemePreview(false, null, "Sunrise and sunset are unavailable for this date and location.");
			}

			bool dark = now >= sunset || now < sunrise;
			DateTime next;
			string label;
			if (now < sunrise)
			{
				next = sunrise;
				label = "sunrise";
			}
			else if (now < sunset)
			{
				next = sunset;
				label = "sunset";
			}
			else
			{
				next = SolarCalculator.Calculate(now.Date.AddDays(1), settings.Latitude, settings.Longitude).Sunrise;
				label = "sunrise";
			}

			string summary = (dark ? "Dark now" : "Light now")
				+ $" \u00b7 {label} {next.ToString("HH:mm", CultureInfo.InvariantCulture)} ({FormatRemaining(next - now)})";
			return new AutoThemePreview(dark, next, summary);
		}

		if (!TryGetFixedWindow(settings, out TimeSpan darkStart, out TimeSpan lightStart))
		{
			return new AutoThemePreview(false, null, "Theme times must be different and use 24-hour HH:mm.");
		}

		bool isDark = IsDarkNow(settings, now);
		DateTime? nextChange = NextChange(settings, now);
		if (!nextChange.HasValue)
		{
			return new AutoThemePreview(isDark, null, isDark ? "Dark now." : "Light now.");
		}

		string nextLabel = isDark ? "light" : "dark";
		string fixedSummary = (isDark ? "Dark now" : "Light now")
			+ $" \u00b7 {nextLabel} {nextChange.Value.ToString("HH:mm", CultureInfo.InvariantCulture)} ({FormatRemaining(nextChange.Value - now)})";
		return new AutoThemePreview(isDark, nextChange, fixedSummary);
	}

	private static bool TryGetFixedWindow(AutoThemeSettings settings, out TimeSpan darkStart, out TimeSpan lightStart)
	{
		darkStart = default;
		lightStart = default;
		if (!TryParseTime(settings.DarkStart, out darkStart) || !TryParseTime(settings.LightStart, out lightStart))
		{
			return false;
		}

		return darkStart != lightStart;
	}

	private static bool IsSolarMode(AutoThemeSettings settings) =>
		string.Equals(settings.Mode, "sunset", StringComparison.OrdinalIgnoreCase);

	private static bool TryParseTime(string? value, out TimeSpan time) =>
		TimeSpan.TryParseExact(value, "hh\\:mm", CultureInfo.InvariantCulture, out time);

	private static string FormatRemaining(TimeSpan remaining)
	{
		if (remaining < TimeSpan.Zero)
		{
			remaining = TimeSpan.Zero;
		}

		if (remaining.TotalMinutes < 1.0)
		{
			return "less than a minute";
		}

		int hours = (int)remaining.TotalHours;
		int minutes = remaining.Minutes;
		return hours > 0 ? $"in {hours}h {minutes:00}m" : $"in {minutes}m";
	}
}
