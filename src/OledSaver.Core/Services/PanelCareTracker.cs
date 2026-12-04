using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OledSaver.Core.Models;
using OledSaver.Core.Storage;

namespace OledSaver.Core.Services;

public sealed class PanelCareTracker
{
	private readonly object _gate = new object();

	private readonly PanelCareStore _store;

	public PanelCareState State { get; }

	public PanelCareTracker(PanelCareStore? store = null)
	{
		_store = store ?? new PanelCareStore();
		State = _store.Load();
	}

	public void AddActiveSeconds(IEnumerable<DisplayState>? displays, double elapsedSeconds, bool active)
	{
		if (!active || elapsedSeconds <= 0.0)
		{
			return;
		}
		string today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		lock (_gate)
		{
			PanelCareDay panelCareDay = State.Days.FirstOrDefault((PanelCareDay item) => string.Equals(item.Date, today, StringComparison.Ordinal));
			if (panelCareDay == null)
			{
				panelCareDay = new PanelCareDay
				{
					Date = today
				};
				State.Days.Add(panelCareDay);
			}
			panelCareDay.ActiveSeconds += elapsedSeconds;
			PruneDays();
			if (displays == null)
			{
				return;
			}
			foreach (DisplayState item in displays.Where((DisplayState item) => item != null))
			{
				if (!panelCareDay.DisplaySeconds.TryGetValue(item.Id, out var value))
				{
					value = 0.0;
				}
				panelCareDay.DisplaySeconds[item.Id] = value + elapsedSeconds;
			}
		}
	}

	public void RecordStaticSession(double seconds)
	{
		if (seconds < 30.0)
		{
			return;
		}
		lock (_gate)
		{
			if (seconds > State.LongestStaticSeconds)
			{
				State.LongestStaticSeconds = seconds;
			}
		}
	}

	public void RecordRefresh(DateTime when)
	{
		lock (_gate)
		{
			State.LastRefreshDate = when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		}
	}

	public PanelCareSummary GetSummary(PanelCareSettings? panelSettings, StaticCareSettings? staticSettings)
	{
		DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		DateTime date = DateTime.Now.Date;
		double num = 0.0;
		lock (_gate)
		{
			foreach (PanelCareDay day in State.Days)
			{
				if (DateTime.TryParseExact(day.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result) && !((date - result).TotalDays >= 7.0))
				{
					num += Math.Max(0.0, day.ActiveSeconds);
				}
			}
			double num2 = Math.Clamp(num / 3600.0, 0.0, 168.0);
			double num3 = Math.Clamp(State.LongestStaticSeconds / 60.0, 0.0, 1000.0);
			int num4 = ComputeScore(num2, num3, panelSettings, State);
			return new PanelCareSummary
			{
				ActiveHoursThisWeek = Math.Round(num2, 1),
				LongestStaticMinutes = Math.Round(num3, 0),
				CareScore = num4,
				ScoreLabel = ScoreText(num4),
				LastRefreshDate = State.LastRefreshDate
			};
		}
	}

	public void Save()
	{
		PanelCareState state;
		lock (_gate)
		{
			PruneDays();
			state = State;
		}
		_store.Save(state);
	}

	private void PruneDays()
	{
		if (State.Days.Count > 90)
		{
			State.Days = State.Days.OrderByDescending((PanelCareDay item) => item.Date).Take(90).ToList();
		}
	}

	private static int ComputeScore(double hoursThisWeek, double longestStaticMinutes, PanelCareSettings? panelSettings, PanelCareState state)
	{
		double num = 100.0;
		if (hoursThisWeek > 56.0)
		{
			num -= (hoursThisWeek - 56.0) * 0.8;
		}
		if (longestStaticMinutes > 60.0)
		{
			num -= (longestStaticMinutes - 60.0) * 0.5;
		}
		bool flag = false;
		if (!string.IsNullOrWhiteSpace(state.LastRefreshDate) && DateTime.TryParseExact(state.LastRefreshDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
		{
			flag = (DateTime.Now.Date - result.Date).TotalDays <= 8.0;
		}
		if (flag)
		{
			num += 5.0;
		}
		return (int)Math.Clamp(Math.Round(num), 0.0, 100.0);
	}

	private static string ScoreText(int score)
	{
		if (score < 85)
		{
			if (score < 60)
			{
				if (score < 40)
				{
					return "Tired";
				}
				return "Watch";
			}
			return "Moderate";
		}
		return "Healthy";
	}
}
