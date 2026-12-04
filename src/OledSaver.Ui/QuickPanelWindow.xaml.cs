using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using OledSaver.Core.Models;
using OledSaver.Core.Services;

namespace OledSaver.Ui;

public partial class QuickPanelWindow : Window, IComponentConnector
{
	private readonly IOledSaverController _controller;

	private readonly Action _openSettings;

	private bool _suppressWindows;

	private string _displaySignature = string.Empty;

	private readonly List<DisplayCard> _cards = new List<DisplayCard>();

	public QuickPanelWindow(IOledSaverController controller, Action openSettings)
	{
		InitializeComponent();
		_controller = controller;
		_openSettings = openSettings;
		ThemeManager.Apply(this, _controller.Settings.DarkMode);
		SyncTheme();
		_controller.StateChanged += OnStateChanged;
		_controller.SettingsChanged += OnSettingsChanged;
		Closing += QuickPanelWindow_Closing;
		SizeChanged += (object _, SizeChangedEventArgs _) =>
		{
			WindowPlacement.BottomRight(this, 12);
		};
		RefreshAll();
	}

	public void ShowNearTray()
	{
		RefreshAll();
		Show();
		UpdateLayout();
		WindowPlacement.BottomRight(this, 62);
		Activate();
	}

	private void RefreshAll()
	{
		SyncTheme();
		_suppressWindows = true;
		try
		{
			StartupBanner.Visibility = ((!_controller.ShouldShowStartupPrompt) ? Visibility.Collapsed : Visibility.Visible);
			PauseButton.Content = (_controller.IsPaused ? "Resume" : "Pause");
			WindowsCheck.IsChecked = _controller.StartWithWindows;
		}
		finally
		{
			_suppressWindows = false;
		}
		string text = string.Join(",", _controller.Displays.Select((DisplayState item) => item.Id));
		if (!string.Equals(text, _displaySignature, StringComparison.Ordinal))
		{
			DetachCards();
			CardsPanel.Children.Clear();
			_cards.Clear();
			_displaySignature = text;
			foreach (DisplayState display in _controller.Displays)
			{
				DisplayCard displayCard = new DisplayCard(display, _controller, showDetails: false);
				_cards.Add(displayCard);
				CardsPanel.Children.Add(displayCard);
			}
		}
		else
		{
			foreach (DisplayCard card in _cards)
			{
				card.Refresh();
			}
		}
		EmptyText.Visibility = ((_controller.Displays.Count != 0) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void DetachCards()
	{
		foreach (DisplayCard card in _cards)
		{
			card.Detach();
		}
	}

	private void OnStateChanged(object? sender, EventArgs e)
	{
		if (IsLoaded)
		{
			RefreshAll();
		}
	}

	private void OnSettingsChanged(object? sender, EventArgs e)
	{
		if (IsLoaded)
		{
			RefreshAll();
		}
	}

	private void QuickPanelWindow_Closing(object? sender, CancelEventArgs e)
	{
		e.Cancel = true;
		WindowState = WindowState.Normal;
		Hide();
	}

	private void Window_KeyDown(object sender, KeyEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Invalid comparison between Unknown and I4
		if ((int)e.Key == 13)
		{
			Hide();
		}
	}

	private void Pause_Click(object sender, RoutedEventArgs e)
	{
		_controller.SetPaused(!_controller.IsPaused);
	}

	private void Settings_Click(object sender, RoutedEventArgs e)
	{
		_openSettings();
	}

	private void SyncTheme()
	{
		bool darkMode = _controller.Settings.DarkMode;
		if (ThemeManager.IsDarkMode != darkMode)
		{
			ThemeManager.SetGlobal(darkMode);
		}
		ThemeButton.Content = (darkMode ? "☾" : "☼");
		ThemeButton.ToolTip = (darkMode ? "Switch to light theme" : "Switch to dark theme");
	}

	private void Theme_Click(object sender, RoutedEventArgs e)
	{
		bool flag = !_controller.Settings.DarkMode;
		_controller.SetDarkMode(flag);
		ThemeManager.SetGlobal(flag);
		SyncTheme();
	}

	private void Info_Click(object sender, RoutedEventArgs e)
	{
		new InfoWindow("OLED Saver guide", "Extra dimming, mode, blackout, care features, screensaver, and panel inspection are all per display." + Environment.NewLine + "Click i next to a display for display-specific notes." + Environment.NewLine + "Theme fades between light and dark and is saved.").Show();
	}

	private void Preset_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { Tag: var tag } && int.TryParse(tag?.ToString(), out var result))
		{
			_controller.SetAllExtraDim(result);
		}
	}

	private void Reset_Click(object sender, RoutedEventArgs e)
	{
		_controller.ResetAllDimming();
	}

	private void Screensaver_Click(object sender, RoutedEventArgs e)
	{
		_controller.StartScreensaver();
		Hide();
	}

	private void WindowsCheck_Changed(object sender, RoutedEventArgs e)
	{
		if (!_suppressWindows)
		{
			bool valueOrDefault = WindowsCheck.IsChecked == true;
			if (!_controller.SetStartWithWindows(valueOrDefault, out string error))
			{
				_suppressWindows = true;
				WindowsCheck.IsChecked = !valueOrDefault;
				_suppressWindows = false;
				MessageBox.Show(error ?? "The startup setting could not be changed.", "OLED Saver", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
		}
	}

	private void Yes_Click(object sender, RoutedEventArgs e)
	{
		_controller.CompleteStartWithWindowsPrompt(enable: true);
		RefreshAll();
	}

	private void NotNow_Click(object sender, RoutedEventArgs e)
	{
		_controller.CompleteStartWithWindowsPrompt(enable: false);
		RefreshAll();
	}

	protected override void OnClosed(EventArgs e)
	{
		base.OnClosed(e);
		_controller.StateChanged -= OnStateChanged;
		_controller.SettingsChanged -= OnSettingsChanged;
		DetachCards();
	}
}
