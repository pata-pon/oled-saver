using System;
using System.Globalization;
using OledSaver.Core.Models;

namespace OledSaver.Core.Services;

/// <summary>
/// A human-readable snapshot of the schedule at a point in time.
/// </summary>
public readonly record struct SchedulePreview(
	bool IsActive,
	int TargetPercent,
	DateTime? NextChange,
	string Summary);

/// <summary>
/// Shared schedule evaluation for the controller and the settings preview.
/// Fixed schedules use a start/end window; sunset schedules follow local
/// sunrise and sunset and dim overnight.
/// </summary>
public static class SchedulePlanner
{
	public static bool IsActive(ScheduleSettings schedule, DateTime now)
	{
		if (!schedule.Enabled)
		{
			return false;
		}

		if (IsSunsetMode(schedule))
		{
			(DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(now.Date, schedule.Latitude, schedule.Longitude);
			return sunset > sunrise && (now >= sunset || now <= sunrise);
		}

		if (!TryGetWindow(schedule, now, out DateTime _, out DateTime _, out bool active))
		{
			return false;
		}

		return active;
	}

	public static int TargetPercent(ScheduleSettings schedule, DateTime now)
	{
		if (!schedule.Enabled)
		{
			return 0;
		}

		int level = Math.Clamp(schedule.LevelPercent, 0, 100);
		int transition = Math.Max(1, schedule.TransitionMinutes);

		if (IsSunsetMode(schedule))
		{
			(DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(now.Date, schedule.Latitude, schedule.Longitude);
			if (sunset <= sunrise)
			{
				return 0;
			}

			double factor;
			if (now >= sunset)
			{
				factor = Math.Clamp((now - sunset).TotalMinutes, 0.0, transition) / transition;
			}
			else if (now <= sunrise)
			{
				factor = Math.Clamp((sunrise - now).TotalMinutes, 0.0, transition) / transition;
			}
			else
			{
				return 0;
			}

			return (int)Math.Round(level * factor);
		}

		if (!TryGetWindow(schedule, now, out DateTime windowStart, out DateTime windowEnd, out bool active) || !active)
		{
			return 0;
		}

		double sinceStart = Math.Max(0.0, (now - windowStart).TotalMinutes);
		double untilEnd = Math.Max(0.0, (windowEnd - now).TotalMinutes);
		double ramp = 1.0;
		if (sinceStart < transition)
		{
			ramp = Math.Clamp(sinceStart, 0.0, transition) / transition;
		}
		else if (untilEnd < transition)
		{
			ramp = Math.Clamp(untilEnd, 0.0, transition) / transition;
		}

		return (int)Math.Round(level * ramp);
	}

	public static SchedulePreview Describe(ScheduleSettings schedule, DateTime now)
	{
		if (!schedule.Enabled)
		{
			return new SchedulePreview(false, 0, null, "Schedule is off.");
		}

		if (IsSunsetMode(schedule))
		{
			return DescribeSunset(schedule, now);
		}

		return DescribeFixed(schedule, now);
	}

	private static SchedulePreview DescribeFixed(ScheduleSettings schedule, DateTime now)
	{
		if (!TryGetWindow(schedule, now, out DateTime windowStart, out DateTime windowEnd, out bool active))
		{
			return new SchedulePreview(false, 0, null, "Schedule times must use 24-hour HH:mm.");
		}

		int target = TargetPercent(schedule, now);
		DateTime next = active ? windowEnd : NextStart(schedule, now);
		if (next <= now)
		{
			next = next.AddDays(1);
		}

		string summary = active
			? $"Active now: {target}% \u00b7 ends {next.ToString("HH:mm", CultureInfo.InvariantCulture)} ({FormatRemaining(next - now)})"
			: $"Inactive \u00b7 starts {next.ToString("HH:mm", CultureInfo.InvariantCulture)} ({FormatRemaining(next - now)})";
		return new SchedulePreview(active, target, next, summary);
	}

	private static SchedulePreview DescribeSunset(ScheduleSettings schedule, DateTime now)
	{
		(DateTime sunrise, DateTime sunset) = SolarCalculator.Calculate(now.Date, schedule.Latitude, schedule.Longitude);
		if (sunset <= sunrise)
		{
			return new SchedulePreview(false, 0, null, "Sunrise and sunset are unavailable for this date and location.");
		}

		int target = TargetPercent(schedule, now);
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
			next = SolarCalculator.Calculate(now.Date.AddDays(1), schedule.Latitude, schedule.Longitude).Sunrise;
			label = "sunrise";
		}

		string summary = now >= sunset || now <= sunrise
			? $"Active now: {target}% \u00b7 {label} {next.ToString("HH:mm", CultureInfo.InvariantCulture)} ({FormatRemaining(next - now)})"
			: $"Inactive \u00b7 sunset {next.ToString("HH:mm", CultureInfo.InvariantCulture)} ({FormatRemaining(next - now)})";
		return new SchedulePreview(now >= sunset || now <= sunrise, target, next, summary);
	}

	private static bool TryGetWindow(ScheduleSettings schedule, DateTime now, out DateTime windowStart, out DateTime windowEnd, out bool active)
	{
		windowStart = default;
		windowEnd = default;
		active = false;
		if (!TryParseTime(schedule.StartTime, out TimeSpan start) || !TryParseTime(schedule.EndTime, out TimeSpan end))
		{
			return false;
		}

		bool crossesMidnight = start > end;
		windowStart = now.Date + start;
		windowEnd = now.Date + end;
		if (windowStart > windowEnd)
		{
			windowEnd = windowEnd.AddDays(1);
		}

		if (crossesMidnight && now < windowStart)
		{
			windowStart = windowStart.AddDays(-1);
			windowEnd = windowEnd.AddDays(-1);
		}

		active = now >= windowStart && now < windowEnd;
		if (!active && crossesMidnight && now < windowEnd)
		{
			active = true;
		}

		return true;
	}

	private static DateTime NextStart(ScheduleSettings schedule, DateTime now)
	{
		if (!TryParseTime(schedule.StartTime, out TimeSpan start))
		{
			return now;
		}

		DateTime today = now.Date + start;
		return now < today ? today : today.AddDays(1);
	}

	private static bool IsSunsetMode(ScheduleSettings schedule) =>
		string.Equals(schedule.Mode, "sunset", StringComparison.OrdinalIgnoreCase);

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
