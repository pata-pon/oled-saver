using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using OledSaver.Core.Models;
using OledSaver.Core.Services;
using OledSaver.Ui;

namespace OledSaver.App.Services;

internal sealed class StaticCareService
{
	private readonly IOledSaverController _controller;

	private readonly Dictionary<string, DateTime> _nextAllowed = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

	private readonly List<Window> _windows = new List<Window>();

	public StaticCareService(IOledSaverController controller)
	{
		_controller = controller;
	}

	public bool TryStart()
	{
		//IL_019c: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b5: Expected Obj, but got Unknown
		if (_windows.Any())
		{
			return false;
		}
		StaticCareSettings staticCare = _controller.Settings.StaticCare;
		if (!staticCare.Enabled)
		{
			return false;
		}
		List<string> selected = staticCare.DisplayIds;
		List<DisplayState> list = _controller.Displays.Where((DisplayState display) => display.Enabled && (selected.Count == 0 || selected.Contains(display.Id, StringComparer.OrdinalIgnoreCase))).ToList();
		if (list.Count == 0)
		{
			return false;
		}
		string patternId = (string.IsNullOrWhiteSpace(staticCare.Pattern) ? "glyphRain" : staticCare.Pattern);
		double opacity = staticCare.Opacity;
		DateTime utcNow = DateTime.UtcNow;
		foreach (DisplayState item in list)
		{
			if (!_nextAllowed.TryGetValue(item.Id, out var value) || !(utcNow < value))
			{
				ScreensaverWindow screensaverWindow = new ScreensaverWindow(patternId, opacity, 0.35, 0.35);
				screensaverWindow.MoveToDisplay(item.Left, item.Top, item.Width, item.Height, 1.0);
				screensaverWindow.Dismissed += (object? _, EventArgs _) =>
				{
					Stop();
				};
				_windows.Add(screensaverWindow);
				screensaverWindow.Show();
				screensaverWindow.Begin();
				DateTime dateTime = utcNow.AddSeconds(Math.Clamp(staticCare.DurationSeconds, 5, 300));
				DispatcherTimer stopTimer = new DispatcherTimer
				{
					Interval = dateTime - utcNow
				};
				stopTimer.Tick += (object? _, EventArgs _) =>
				{
					stopTimer.Stop();
					Stop();
				};
				_nextAllowed[item.Id] = dateTime.AddMinutes(staticCare.IdleMinutes);
				stopTimer.Start();
			}
		}
		return _windows.Count > 0;
	}

	public void Stop()
	{
		foreach (Window window in _windows)
		{
			if (window.IsVisible)
			{
				window.Close();
			}
		}
		_windows.Clear();
	}
}
