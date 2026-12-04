using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using OledSaver.Core.Models;
using OledSaver.Core.Services;
using OledSaver.Ui;

namespace OledSaver.App.Services;

internal sealed class RefreshService
{
	private readonly IOledSaverController _controller;

	private readonly List<Window> _windows = new List<Window>();

	private DispatcherTimer? _timer;

	public RefreshService(IOledSaverController controller)
	{
		_controller = controller;
	}

	public bool TryStart()
	{
		//IL_01e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fe: Expected Obj, but got Unknown
		if (_windows.Count > 0)
		{
			return true;
		}
		PanelCareSettings panelCare = _controller.Settings.PanelCare;
		StaticCareSettings staticCare = _controller.Settings.StaticCare;
		string patternId = (string.IsNullOrWhiteSpace(panelCare.RefreshPattern) ? "glyphRain" : panelCare.RefreshPattern);
		double opacity = Math.Clamp((staticCare.Opacity > 0.0) ? (staticCare.Opacity * 2.0) : 0.12, 0.05, 0.3);
		List<string> selected = staticCare.DisplayIds;
		List<DisplayState> list = _controller.Displays.Where((DisplayState display) => display.Enabled).ToList();
		if (selected.Count > 0)
		{
			list = list.Where((DisplayState display) => selected.Contains(display.Id, StringComparer.OrdinalIgnoreCase)).ToList();
		}
		if (list.Count == 0)
		{
			return false;
		}
		foreach (DisplayState item in list)
		{
			ScreensaverWindow screensaverWindow = new ScreensaverWindow(patternId, opacity, 0.4, 1.0);
			screensaverWindow.MoveToDisplay(item.Left, item.Top, item.Width, item.Height, 1.0);
			screensaverWindow.Dismissed += (object? _, EventArgs _) =>
			{
				if (_controller.IsRefreshActive)
				{
					Stop();
					_controller.StopRefresh();
				}
			};
			_windows.Add(screensaverWindow);
			screensaverWindow.Show();
			screensaverWindow.Begin();
		}
		int num = Math.Clamp(panelCare.RefreshDurationSeconds, 5, 600);
		_timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(num)
		};
		_timer.Tick += (object? _, EventArgs _) =>
		{
			_timer.Stop();
			if (_controller.IsRefreshActive)
			{
				Stop();
				_controller.StopRefresh();
			}
		};
		_timer.Start();
		return _windows.Count > 0;
	}

	public void Stop()
	{
		DispatcherTimer? timer = _timer;
		if (timer != null)
		{
			timer.Stop();
		}
		_timer = null;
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
