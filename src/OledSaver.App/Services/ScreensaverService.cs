using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using OledSaver.Core.Models;
using OledSaver.Core.Services;
using OledSaver.Ui;

namespace OledSaver.App.Services;

internal sealed class ScreensaverService
{
	private readonly IOledSaverController _controller;

	private readonly List<Window> _windows = new List<Window>();

	public ScreensaverService(IOledSaverController controller)
	{
		_controller = controller;
	}

	public bool TryStart()
	{
		if (_windows.Count > 0)
		{
			return true;
		}
		List<DisplayState> list = _controller.Displays.Where((DisplayState item) => item.Enabled).ToList();
		List<string> selected = _controller.Settings.Screensaver.DisplayIds;
		List<DisplayState> list2 = ((selected.Count == 0) ? list : list.Where((DisplayState item) => selected.Contains(item.Id, StringComparer.OrdinalIgnoreCase)).ToList()).Where((DisplayState item) => item.Mode == DisplayMode.Overlay).ToList();
		if (list2.Count == 0)
		{
			return false;
		}
		double opacity = _controller.Settings.Screensaver.Opacity;
		double speed = _controller.Settings.Screensaver.Speed;
		double density = _controller.Settings.Screensaver.Density;
		List<string> patternIds = _controller.Settings.Screensaver.PatternIds;
		if (patternIds.Count == 0)
		{
			patternIds = new ScreensaverSettings().PatternIds;
		}
		Random random = new Random();
		foreach (DisplayState item in list2)
		{
			ScreensaverWindow screensaverWindow = new ScreensaverWindow(patternIds[random.Next(patternIds.Count)], opacity, speed, density);
			screensaverWindow.MoveToDisplay(item.Left, item.Top, item.Width, item.Height, 1.0);
			screensaverWindow.Dismissed += (object? _, EventArgs _) =>
			{
				Stop();
				_controller.StopScreensaver();
			};
			_windows.Add(screensaverWindow);
			screensaverWindow.Show();
			screensaverWindow.Begin();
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
