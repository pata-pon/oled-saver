using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using OledSaver.Core.Models;
using OledSaver.Core.Services;

namespace OledSaver.Ui;

public partial class SettingsWindow : Window
{
	private sealed class ProcessChoice
	{
		public string Name { get; set; } = string.Empty;

		public string Title { get; set; } = string.Empty;

		public string Path { get; set; } = string.Empty;

		public ImageSource? Icon { get; set; }

		public override string ToString()
		{
			if (!string.IsNullOrWhiteSpace(Path))
			{
				return System.IO.Path.GetFileName(Path);
			}
			return Name + ".exe";
		}
	}

	private readonly IOledSaverController _controller;

	private bool _ready;

	private int _suppressCount;

	private bool _scheduleDirty;

	private bool _autoThemeDirty;

	private string _displaySignature = string.Empty;

	private readonly List<DisplayCard> _cards = new List<DisplayCard>();

	private readonly List<ProcessProfile> _profileDraft = new List<ProcessProfile>();

	public SettingsWindow(IOledSaverController controller, SettingsPage initialPage = SettingsPage.General)
	{
		InitializeComponent();
		_controller = controller;
		ThemeManager.Apply(this, _controller.Settings.DarkMode);
		SourceInitialized += (object? _, EventArgs _) =>
		{
			ThemeManager.ApplyWindowChrome(this, ThemeManager.IsDarkMode);
		};
		_controller.StateChanged += OnStateChanged;
		_controller.SettingsChanged += OnSettingsChanged;
		VersionText.Text = _controller.AppVersion;
		AboutVersionText.Text = "OLED Saver " + _controller.AppVersion;
		RefreshGeneral();
		FillAutoThemeFields();
		FillHotkeyFields();
		BuildDisplayCards();
		FillScheduleFields();
		FillPanelCareFields();
		FillScreensaverFields();
		_profileDraft.Clear();
		_profileDraft.AddRange(_controller.Settings.Profiles.Select((ProcessProfile profile) => profile.Clone()));
		FillProfileList();
		LoadProcessList();
		_ready = true;
		ShowPage(initialPage);
	}

	public void ShowPage(SettingsPage page)
	{
		_suppressCount++;
		try
		{
			switch (page)
			{
			case SettingsPage.General:
				NavGeneral.IsChecked = true;
				break;
			case SettingsPage.Displays:
				NavDisplays.IsChecked = true;
				break;
			case SettingsPage.Hotkeys:
				NavHotkeys.IsChecked = true;
				break;
			case SettingsPage.About:
				NavAbout.IsChecked = true;
				break;
			case SettingsPage.PanelCare:
				NavPanelCare.IsChecked = true;
				break;
			case SettingsPage.Screensaver:
				NavScreensaver.IsChecked = true;
				break;
			case SettingsPage.Scheduling:
			case SettingsPage.Profiles:
				break;
			}
		}
		finally
		{
			_suppressCount--;
		}
		ShowSelectedPage(page);
	}

	private void ShowSelectedPage(SettingsPage page)
	{
		GeneralPage.Visibility = ((page != SettingsPage.General) ? Visibility.Collapsed : Visibility.Visible);
		DisplaysPage.Visibility = ((page != SettingsPage.Displays) ? Visibility.Collapsed : Visibility.Visible);
		HotkeysPage.Visibility = ((page != SettingsPage.Hotkeys) ? Visibility.Collapsed : Visibility.Visible);
		SchedulePage.Visibility = ((page != SettingsPage.Scheduling) ? Visibility.Collapsed : Visibility.Visible);
		ProfilesPage.Visibility = ((page != SettingsPage.Profiles) ? Visibility.Collapsed : Visibility.Visible);
		PanelCarePage.Visibility = ((page != SettingsPage.PanelCare) ? Visibility.Collapsed : Visibility.Visible);
		ScreensaverPage.Visibility = ((page != SettingsPage.Screensaver) ? Visibility.Collapsed : Visibility.Visible);
		AboutPage.Visibility = ((page != SettingsPage.About) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void Nav_Checked(object sender, RoutedEventArgs e)
	{
		if (_ready && _suppressCount <= 0 && sender is RadioButton { Tag: string tag })
		{
			SettingsPage settingsPage = Enum.Parse<SettingsPage>(tag);
			ShowSelectedPage(settingsPage);
			if (settingsPage == SettingsPage.Displays)
			{
				BuildDisplayCards();
			}
		}
	}

	private void RefreshAll()
	{
		SyncTheme();
		_suppressCount++;
		try
		{
			WindowsCheck.IsChecked = _controller.StartWithWindows;
			PauseButton.Content = (_controller.IsPaused ? "Resume dimming" : "Pause dimming");
			DebugLogCheck.IsChecked = _controller.Settings.DebugLogging;
			HotkeyStatusText.Text = _controller.HotkeyStatus;
		}
		finally
		{
			_suppressCount--;
		}
		BuildDisplayCardsIfNeeded();
	}

	private void BuildDisplayCardsIfNeeded()
	{
		if (string.Equals(string.Join(",", _controller.Displays.Select((DisplayState item) => item.Id)), _displaySignature, StringComparison.Ordinal))
		{
			foreach (DisplayCard card in _cards)
			{
				card.Refresh();
			}
			return;
		}
		BuildDisplayCards();
	}

	private void BuildDisplayCards()
	{
		DetachCards();
		_cards.Clear();
		CardsPanel.Children.Clear();
		foreach (DisplayState display in _controller.Displays)
		{
			DisplayCard displayCard = new DisplayCard(display, _controller, showDetails: true);
			_cards.Add(displayCard);
			CardsPanel.Children.Add(displayCard);
		}
		_displaySignature = string.Join(",", _controller.Displays.Select((DisplayState item) => item.Id));
	}

	private void DetachCards()
	{
		foreach (DisplayCard card in _cards)
		{
			card.Detach();
		}
	}

	private void RefreshGeneral()
	{
		VersionText.Text = _controller.AppVersion;
		AboutVersionText.Text = "OLED Saver " + _controller.AppVersion;
		SyncTheme();
		PauseButton.Content = (_controller.IsPaused ? "Resume dimming" : "Pause dimming");
		WindowsCheck.IsChecked = _controller.StartWithWindows;
		DebugLogCheck.IsChecked = _controller.Settings.DebugLogging;
		BreakRemindersCheck.IsChecked = _controller.Settings.BreakRemindersEnabled;
		IdleDimCheck.IsChecked = _controller.Settings.IdleDim.Enabled;
		ScheduleCheck.IsChecked = _controller.Settings.Schedule.Enabled;
		FullscreenPauseCheck.IsChecked = _controller.Settings.FullscreenDimPauseEnabled;
		CapturePauseCheck.IsChecked = _controller.Settings.CaptureAwarePause.Enabled;
		AmbientLightCheck.IsChecked = _controller.Settings.AmbientLight.Enabled;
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
		AutomationProperties.SetName(ThemeButton, darkMode ? "Switch to light theme" : "Switch to dark theme");
	}

	private void Theme_Click(object sender, RoutedEventArgs e)
	{
		bool flag = !_controller.Settings.DarkMode;
		_controller.SetDarkMode(flag);
		ThemeManager.SetGlobal(flag);
		SyncTheme();
	}

	private void FillHotkeyFields()
	{
		HotkeySettings hotkeys = _controller.Hotkeys;
		HotkeysEnabledCheck.IsChecked = hotkeys.Enabled;
		DimDownBox.Text = hotkeys.DimDown;
		DimUpBox.Text = hotkeys.DimUp;
		ToggleBox.Text = hotkeys.Toggle;
		ResetBox.Text = hotkeys.Reset;
		HotkeyStatusText.Text = _controller.HotkeyStatus;
	}

	private void OnStateChanged(object? sender, EventArgs e)
	{
		if (IsLoaded)
		{
			Dispatcher.BeginInvoke((Action)(() =>
			{
				RefreshGeneral();
				HotkeyStatusText.Text = _controller.HotkeyStatus;
				BuildDisplayCardsIfNeeded();
				RefreshScreensaverEligibility();
				if (!_scheduleDirty)
				{
					RefreshScheduleStatus(_controller.Settings.Schedule);
				}
				if (!_autoThemeDirty)
				{
					RefreshAutoThemeStatus(_controller.Settings.AutoTheme);
				}
			}), Array.Empty<object>());
		}
	}

	private void OnSettingsChanged(object? sender, EventArgs e)
	{
		if (IsLoaded)
		{
			Dispatcher.BeginInvoke((Action)(() =>
			{
				FillHotkeyFields();
				FillPanelCareFields();
				RefreshAll();
				RefreshScreensaverEligibility();
				if (!_scheduleDirty)
				{
					FillScheduleFields();
				}
				if (!_autoThemeDirty)
				{
					FillAutoThemeFields();
				}
			}), Array.Empty<object>());
		}
	}

	private void WindowsCheck_Changed(object sender, RoutedEventArgs e)
	{
		if (_suppressCount <= 0)
		{
			bool valueOrDefault = WindowsCheck.IsChecked == true;
			if (!_controller.SetStartWithWindows(valueOrDefault, out string error))
			{
				_suppressCount++;
				WindowsCheck.IsChecked = !valueOrDefault;
				_suppressCount--;
				MessageBox.Show(error ?? "The startup setting could not be changed.", "OLED Saver", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
		}
	}

	private void Pause_Click(object sender, RoutedEventArgs e)
	{
		_controller.SetPaused(!_controller.IsPaused);
		RefreshGeneral();
	}

	private void Reset_Click(object sender, RoutedEventArgs e)
	{
		_controller.ResetAllDimming();
	}

	private void DebugLog_Changed(object sender, RoutedEventArgs e)
	{
		if (_suppressCount <= 0)
		{
			_controller.SetDebugLogging(DebugLogCheck.IsChecked == true);
		}
	}

	private void BreakReminders_Changed(object sender, RoutedEventArgs e)
	{
		if (_suppressCount <= 0)
		{
			_controller.SetBreakRemindersEnabled(BreakRemindersCheck.IsChecked == true);
		}
	}

	private void Comfort_Changed(object sender, RoutedEventArgs e)
	{
		if (_suppressCount <= 0)
		{
			_controller.SetComfortSettings(IdleDimCheck.IsChecked == true, ScheduleCheck.IsChecked == true, FullscreenPauseCheck.IsChecked == true, CapturePauseCheck.IsChecked == true, AmbientLightCheck.IsChecked == true);
		}
	}

	private void FillPanelCareFields()
	{
		_suppressCount++;
		try
		{
			PanelCareSettings panelCare = _controller.Settings.PanelCare;
			StaticCareSettings staticCare = _controller.Settings.StaticCare;
			CareSessionReminderCheck.IsChecked = panelCare.StaticSessionReminderEnabled;
			CareReminderMinutesBox.Text = panelCare.StaticSessionReminderMinutes.ToString();
			StaticCareEnableCheck.IsChecked = staticCare.Enabled;
			StaticCareRegionEnableCheck.IsChecked = staticCare.RegionEnabled;
			StaticCareIdleMinutesBox.Text = staticCare.IdleMinutes.ToString();
			StaticCareDurationBox.Text = staticCare.DurationSeconds.ToString();
			RefreshEnabledCheck.IsChecked = panelCare.RefreshEnabled;
			RefreshTimeBox.Text = panelCare.RefreshTime;
			RefreshDurationBox.Text = panelCare.RefreshDurationSeconds.ToString();
			RefreshCareSummary();
		}
		finally
		{
			_suppressCount--;
		}
	}

	private void RefreshCareSummary()
	{
		PanelCareSummary careSummary = _controller.GetCareSummary();
		CareOnHoursText.Text = $"Estimated on-hours this week: {careSummary.ActiveHoursThisWeek} h";
		CareLongestStaticText.Text = $"Longest static session: {careSummary.LongestStaticMinutes:0} min";
		CareScoreText.Text = $"Care score: {careSummary.CareScore}/100 ({careSummary.ScoreLabel})";
		RefreshLastRunText.Text = "Last refresh run: " + (careSummary.LastRefreshDate ?? "never");
	}

	private void PanelCare_Changed(object sender, RoutedEventArgs e)
	{
		if (_suppressCount <= 0)
		{
			_controller.SetPanelCareSettings(new PanelCareSettings
			{
				StaticSessionReminderEnabled = (CareSessionReminderCheck.IsChecked == true),
				StaticSessionReminderMinutes = ParseInt(CareReminderMinutesBox.Text, 20, 10, 360),
				RefreshEnabled = (RefreshEnabledCheck.IsChecked == true),
				RefreshTime = RefreshTimeBox.Text,
				RefreshDurationSeconds = ParseInt(RefreshDurationBox.Text, 60, 10, 600),
				RefreshPattern = _controller.Settings.PanelCare.RefreshPattern
			});
			RefreshCareSummary();
		}
	}

	private void StaticCare_Changed(object sender, RoutedEventArgs e)
	{
		if (_suppressCount <= 0)
		{
			_controller.SetStaticCareSettings(new StaticCareSettings
			{
				Enabled = (StaticCareEnableCheck.IsChecked == true),
				RegionEnabled = (StaticCareRegionEnableCheck.IsChecked == true),
				IdleMinutes = ParseInt(StaticCareIdleMinutesBox.Text, 10, 1, 240),
				DurationSeconds = ParseInt(StaticCareDurationBox.Text, 20, 5, 300),
				Opacity = _controller.Settings.StaticCare.Opacity,
				Pattern = _controller.Settings.StaticCare.Pattern,
				DisplayIds = _controller.Settings.StaticCare.DisplayIds
			});
		}
	}

	private static int ParseInt(string? text, int fallback, int min, int max)
	{
		if (!int.TryParse(text, out var result))
		{
			result = fallback;
		}
		return Math.Clamp(result, min, max);
	}

	private void RefreshCareSummary_Click(object sender, RoutedEventArgs e)
	{
		RefreshCareSummary();
	}

	private void StartRefresh_Click(object sender, RoutedEventArgs e)
	{
		_controller.StartRefresh();
	}

	private void ApplyHotkeys_Click(object sender, RoutedEventArgs e)
	{
		HotkeySettings settings = new HotkeySettings
		{
			Enabled = (HotkeysEnabledCheck.IsChecked == true),
			DimDown = DimDownBox.Text.Trim(),
			DimUp = DimUpBox.Text.Trim(),
			Toggle = ToggleBox.Text.Trim(),
			Reset = ResetBox.Text.Trim()
		};
		bool flag = _controller.ApplyHotkeys(settings, out string error);
		HotkeyStatusText.Text = (flag ? _controller.HotkeyStatus : (error ?? _controller.HotkeyStatus));
	}

	private void RestoreDefaults_Click(object sender, RoutedEventArgs e)
	{
		HotkeySettings hotkeySettings = new HotkeySettings
		{
			Enabled = (HotkeysEnabledCheck.IsChecked == true)
		};
		HotkeysEnabledCheck.IsChecked = hotkeySettings.Enabled;
		DimDownBox.Text = hotkeySettings.DimDown;
		DimUpBox.Text = hotkeySettings.DimUp;
		ToggleBox.Text = hotkeySettings.Toggle;
		ResetBox.Text = hotkeySettings.Reset;
		ApplyHotkeys_Click(sender, e);
	}

	private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			Clipboard.SetText(_controller.CreateDiagnosticsReport());
			DiagnosticsStatusText.Text = "Copied to the clipboard.";
		}
		catch (Exception ex)
		{
			DiagnosticsStatusText.Text = "Copy failed: " + ex.Message;
		}
	}

	private void SaveDiagnostics_Click(object sender, RoutedEventArgs e)
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
			FileName = "oled-saver-diagnostics.txt",
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
		};
		if (saveFileDialog.ShowDialog(this) != true)
		{
			return;
		}
		try
		{
			File.WriteAllText(saveFileDialog.FileName, _controller.CreateDiagnosticsReport());
			DiagnosticsStatusText.Text = "Saved to " + saveFileDialog.FileName + ".";
		}
		catch (Exception ex)
		{
			DiagnosticsStatusText.Text = "Save failed: " + ex.Message;
		}
	}

	private void FillScheduleFields()
	{
		_suppressCount++;
		try
		{
			_scheduleDirty = false;
			ScheduleEnabledCheck.IsChecked = _controller.Settings.Schedule.Enabled;
			ScheduleModeBox.SelectedIndex = (string.Equals(_controller.Settings.Schedule.Mode, "sunset", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
			ScheduleStartBox.Text = _controller.Settings.Schedule.StartTime;
			ScheduleEndBox.Text = _controller.Settings.Schedule.EndTime;
			ScheduleTransitionBox.Text = _controller.Settings.Schedule.TransitionMinutes.ToString();
			ScheduleLevelBox.Text = _controller.Settings.Schedule.LevelPercent.ToString();
			ScheduleLatitudeBox.Text = _controller.Settings.Schedule.Latitude.ToString("0.##");
			ScheduleLongitudeBox.Text = _controller.Settings.Schedule.Longitude.ToString("0.##");
			ScheduleWarmthCheck.IsChecked = _controller.Settings.Schedule.WarmthEnabled;
			ScheduleWarmthKBox.Text = _controller.Settings.Schedule.WarmthK.ToString();
		}
		finally
		{
			_suppressCount--;
		}
		RefreshScheduleStatus(_controller.Settings.Schedule);
	}

	private ScheduleSettings ReadScheduleDraft()
	{
		if (!int.TryParse(ScheduleTransitionBox.Text, out int transition))
		{
			transition = 45;
		}
		if (!int.TryParse(ScheduleLevelBox.Text, out int level))
		{
			level = 80;
		}
		if (!double.TryParse(ScheduleLatitudeBox.Text, out double latitude))
		{
			latitude = 40.0;
		}
		if (!double.TryParse(ScheduleLongitudeBox.Text, out double longitude))
		{
			longitude = -74.0;
		}

		return new ScheduleSettings
		{
			Enabled = ScheduleEnabledCheck.IsChecked == true,
			Mode = ((ScheduleModeBox.SelectedItem as ComboBoxItem)?.Tag as string) ?? "fixed",
			StartTime = ScheduleStartBox.Text.Trim(),
			EndTime = ScheduleEndBox.Text.Trim(),
			TransitionMinutes = Math.Clamp(transition, 0, 180),
			LevelPercent = Math.Clamp(level, 0, 100),
			Latitude = latitude,
			Longitude = longitude,
			WarmthEnabled = ScheduleWarmthCheck.IsChecked == true,
			WarmthK = int.TryParse(ScheduleWarmthKBox.Text, out int warmthK) ? warmthK : 3000
		};
	}

	private void ScheduleDraft_Changed(object sender, RoutedEventArgs e)
	{
		if (_ready && _suppressCount <= 0)
		{
			_scheduleDirty = true;
			RefreshScheduleStatus(ReadScheduleDraft());
		}
	}

	private void RefreshScheduleStatus(ScheduleSettings schedule)
	{
		SchedulePreview preview = SchedulePlanner.Describe(schedule, DateTime.Now);
		if (!string.Equals(ScheduleStatusText.Text, preview.Summary, StringComparison.Ordinal))
		{
			ScheduleStatusText.Text = preview.Summary;
			AutomationProperties.SetName(ScheduleStatusText, "Schedule status: " + preview.Summary);
		}
	}

	private void FillAutoThemeFields()
	{
		_suppressCount++;
		try
		{
			_autoThemeDirty = false;
			AutoThemeSettings auto = _controller.Settings.AutoTheme;
			AutoThemeEnabledCheck.IsChecked = auto.Enabled;
			AutoThemeWindowsCheck.IsChecked = auto.ApplyToWindows;
			AutoThemeModeBox.SelectedIndex = (string.Equals(auto.Mode, "sunset", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
			AutoThemeDarkStartBox.Text = auto.DarkStart;
			AutoThemeLightStartBox.Text = auto.LightStart;
			AutoThemeLatitudeBox.Text = auto.Latitude.ToString("0.##");
			AutoThemeLongitudeBox.Text = auto.Longitude.ToString("0.##");
			SetAutoThemeSolarVisibility();
		}
		finally
		{
			_suppressCount--;
		}
		RefreshAutoThemeStatus(_controller.Settings.AutoTheme);
	}

	private AutoThemeSettings ReadAutoThemeDraft()
	{
		if (!double.TryParse(AutoThemeLatitudeBox.Text, out double latitude))
		{
			latitude = 40.0;
		}
		if (!double.TryParse(AutoThemeLongitudeBox.Text, out double longitude))
		{
			longitude = -74.0;
		}

		return new AutoThemeSettings
		{
			Enabled = AutoThemeEnabledCheck.IsChecked == true,
			ApplyToWindows = AutoThemeWindowsCheck.IsChecked == true,
			Mode = ((AutoThemeModeBox.SelectedItem as ComboBoxItem)?.Tag as string) ?? "fixed",
			DarkStart = AutoThemeDarkStartBox.Text.Trim(),
			LightStart = AutoThemeLightStartBox.Text.Trim(),
			Latitude = latitude,
			Longitude = longitude
		};
	}

	private void AutoTheme_Changed(object sender, RoutedEventArgs e)
	{
		SetAutoThemeSolarVisibility();
		if (_ready && _suppressCount <= 0)
		{
			_autoThemeDirty = true;
			RefreshAutoThemeStatus(ReadAutoThemeDraft());
		}
	}

	private void RefreshAutoThemeStatus(AutoThemeSettings settings)
	{
		if (AutoThemeStatusText == null)
		{
			return;
		}

		AutoThemePreview preview = AutoThemePlanner.Describe(settings, DateTime.Now);
		if (!string.Equals(AutoThemeStatusText.Text, preview.Summary, StringComparison.Ordinal))
		{
			AutoThemeStatusText.Text = preview.Summary;
			AutomationProperties.SetName(AutoThemeStatusText, "Automatic theme status: " + preview.Summary);
		}
		if (AutoThemeWindowsCheck != null)
		{
			AutoThemeWindowsCheck.IsEnabled = settings.Enabled;
		}
	}

	private void SetAutoThemeSolarVisibility()
	{
		if (AutoThemeFixedPanel == null || AutoThemeSolarPanel == null)
		{
			return;
		}

		bool solar = string.Equals((AutoThemeModeBox.SelectedItem as ComboBoxItem)?.Tag as string, "sunset", StringComparison.OrdinalIgnoreCase);
		AutoThemeFixedPanel.Visibility = (solar ? Visibility.Collapsed : Visibility.Visible);
		AutoThemeSolarPanel.Visibility = (solar ? Visibility.Visible : Visibility.Collapsed);
	}

	private void ApplyAutoTheme_Click(object sender, RoutedEventArgs e)
	{
		_controller.SetAutoThemeSettings(ReadAutoThemeDraft());
		FillAutoThemeFields();
	}

	private void FillScreensaverFields()
	{
		_suppressCount++;
		try
		{
			ScreensaverSettings screensaver = _controller.Settings.Screensaver;
			ScreensaverEnabledCheck.IsChecked = screensaver.Enabled;
			ScreensaverIdleBox.Text = screensaver.IdleMinutes.ToString();
			ScreensaverOpacitySlider.Value = screensaver.Opacity;
			ScreensaverSpeedSlider.Value = screensaver.Speed;
			ScreensaverDensitySlider.Value = screensaver.Density;
			ScreensaverDisplayListBox.Items.Clear();
			foreach (DisplayState display in _controller.Displays)
			{
				ScreensaverDisplayListBox.Items.Add(display);
			}
			ScreensaverDisplayListBox.SelectedItems.Clear();
			if (screensaver.DisplayIds != null)
			{
				foreach (string id in screensaver.DisplayIds)
				{
					DisplayState displayState = _controller.Displays.FirstOrDefault((DisplayState d) => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
					if (displayState != null)
					{
						ScreensaverDisplayListBox.SelectedItems.Add(displayState);
					}
				}
			}
			ScreensaverPatternListBox.Items.Clear();
			foreach (string patternId in ScreensaverPatterns.All)
			{
				ScreensaverPatternListBox.Items.Add(patternId);
			}
			ScreensaverPatternListBox.SelectedItems.Clear();
			foreach (string patternId in screensaver.PatternIds)
			{
				if (ScreensaverPatternListBox.Items.Contains(patternId))
				{
					ScreensaverPatternListBox.SelectedItems.Add(patternId);
				}
			}
		}
		finally
		{
			_suppressCount--;
		}
		RefreshScreensaverEligibility();
	}

	private void RefreshScreensaverEligibility()
	{
		if (ScreensaverEligibilityText == null)
		{
			return;
		}

		List<DisplayState> candidates;
		List<string> selected = _controller.Settings.Screensaver.DisplayIds;
		if (selected == null || selected.Count == 0)
		{
			candidates = _controller.Displays.ToList();
		}
		else
		{
			candidates = _controller.Displays
				.Where((DisplayState display) => selected.Contains(display.Id, StringComparer.OrdinalIgnoreCase))
				.ToList();
		}

		int eligible = candidates.Count((DisplayState display) => display.Enabled && display.Mode == DisplayMode.Overlay);
		string text;
		if (_controller.Displays.Count == 0)
		{
			text = "No displays detected.";
		}
		else if (eligible > 0)
		{
			text = eligible.ToString() + (eligible == 1 ? " eligible Overlay display ready." : " eligible Overlay displays ready.")
				+ " Displays in Hardware or Gamma mode are skipped.";
		}
		else if (selected != null && selected.Count > 0)
		{
			text = "None of the selected displays are in Overlay mode. Change a display's dimming mode to Overlay to use the screensaver.";
		}
		else
		{
			text = "No eligible displays. Change a display's dimming mode to Overlay to use the screensaver.";
		}

		if (!string.Equals(ScreensaverEligibilityText.Text, text, StringComparison.Ordinal))
		{
			ScreensaverEligibilityText.Text = text;
			AutomationProperties.SetName(ScreensaverEligibilityText, "Screensaver eligibility: " + text);
		}
	}

	private void Screensaver_Changed(object sender, RoutedEventArgs e)
	{
		if (!_ready || _suppressCount > 0)
		{
			return;
		}
		_suppressCount++;
		try
		{
			ScreensaverSettings screensaver = _controller.Settings.Screensaver;
			screensaver.Enabled = ScreensaverEnabledCheck.IsChecked == true;
			screensaver.IdleMinutes = ParseInt(ScreensaverIdleBox.Text, 10, 1, 240);
			screensaver.Opacity = ScreensaverOpacitySlider.Value;
			screensaver.Speed = ScreensaverSpeedSlider.Value;
			screensaver.Density = ScreensaverDensitySlider.Value;
			_controller.SetScreensaverSettings(screensaver);
		}
		finally
		{
			_suppressCount--;
		}
	}

	private void ScreensaverDisplay_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_ready || _suppressCount > 0)
		{
			return;
		}
		_suppressCount++;
		try
		{
			List<string> displayIds = (from d in ScreensaverDisplayListBox.SelectedItems.OfType<DisplayState>()
				select d.Id).ToList();
			ScreensaverSettings screensaver = _controller.Settings.Screensaver;
			screensaver.DisplayIds = displayIds;
			_controller.SetScreensaverSettings(screensaver);
		}
		finally
		{
			_suppressCount--;
		}
	}

	private void ScreensaverPattern_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_ready || _suppressCount > 0)
		{
			return;
		}
		_suppressCount++;
		try
		{
			List<string> list = ScreensaverPatternListBox.SelectedItems.Cast<string>().ToList();
			if (list.Count != 0)
			{
				ScreensaverSettings screensaver = _controller.Settings.Screensaver;
				screensaver.PatternIds = list;
				_controller.SetScreensaverSettings(screensaver);
			}
		}
		finally
		{
			_suppressCount--;
		}
	}

	private void FillProfileList()
	{
		ProfileListBox.Items.Clear();
		foreach (ProcessProfile item in _profileDraft)
		{
			ProfileListBox.Items.Add(item.ProcessName + " - " + item.Action.ToString() + ((item.Action == ProcessProfileAction.ForceLevel) ? $" {item.LevelPercent}%" : string.Empty));
		}
	}

	private void ApplySchedule_Click(object sender, RoutedEventArgs e)
	{
		_controller.SetScheduleSettings(ReadScheduleDraft());
		FillScheduleFields();
	}

	private void AddProfile_Click(object sender, RoutedEventArgs e)
	{
		string name = ProfileNameBox.Text.Trim();
		if (!string.IsNullOrWhiteSpace(name))
		{
			ProcessProfileAction action = ((ProfileActionBox.SelectedIndex >= 0) ? ((ProcessProfileAction)ProfileActionBox.SelectedIndex) : ProcessProfileAction.Default);
			if (!int.TryParse(ProfileLevelBox.Text, out var result))
			{
				result = 50;
			}
			ProcessProfile processProfile = _profileDraft.FirstOrDefault((ProcessProfile profile) => string.Equals(profile.ProcessName, name, StringComparison.OrdinalIgnoreCase));
			if (processProfile == null)
			{
				_profileDraft.Add(new ProcessProfile
				{
					ProcessName = name,
					Action = action,
					LevelPercent = Math.Clamp(result, 0, 100),
					ApplyToAllDisplays = (ProfileApplyToAllDisplaysCheck.IsChecked == true)
				});
			}
			else
			{
				processProfile.ProcessName = name;
				processProfile.Action = action;
				processProfile.LevelPercent = Math.Clamp(result, 0, 100);
				processProfile.ApplyToAllDisplays = ProfileApplyToAllDisplaysCheck.IsChecked == true;
			}
			_controller.SetProfiles(_profileDraft);
			FillProfileList();
			ProfileNameBox.Clear();
		}
	}

	private void DeleteProfile_Click(object sender, RoutedEventArgs e)
	{
		if (ProfileListBox.SelectedIndex >= 0)
		{
			int selectedIndex = ProfileListBox.SelectedIndex;
			if (selectedIndex < _profileDraft.Count)
			{
				_profileDraft.RemoveAt(selectedIndex);
			}
			_controller.SetProfiles(_profileDraft);
			FillProfileList();
		}
	}

	private void LoadProcessList(string? filter = null)
	{
		ProcessChoice processChoice = RunningProcessListBox.SelectedItem as ProcessChoice;
		RunningProcessListBox.Items.Clear();
		List<ProcessChoice> list = new List<ProcessChoice>();
		Process[] processes = Process.GetProcesses();
		foreach (Process process in processes)
		{
			try
			{
				if (process.HasExited)
				{
					continue;
				}
			}
			catch
			{
				continue;
			}
			string processName;
			try
			{
				processName = process.ProcessName;
			}
			catch
			{
				continue;
			}
			string text = processName;
			string text2 = string.Empty;
			try
			{
				text2 = process.MainModule?.FileName ?? string.Empty;
				if (!string.IsNullOrWhiteSpace(text2))
				{
					text = Path.GetFileName(text2);
				}
			}
			catch
			{
			}
			string text3 = string.Empty;
			try
			{
				text3 = process.MainWindowTitle ?? string.Empty;
			}
			catch
			{
			}
			string text4 = (string.IsNullOrWhiteSpace(text2) ? text : (text + " (" + text3 + ")"));
			if (string.IsNullOrWhiteSpace(filter) || text4.Contains(filter, StringComparison.OrdinalIgnoreCase) || processName.Contains(filter, StringComparison.OrdinalIgnoreCase))
			{
				list.Add(new ProcessChoice
				{
					Name = processName,
					Title = (string.IsNullOrWhiteSpace(text3) ? text : text3),
					Path = text2,
					Icon = TryGetProcessIcon(text2)
				});
			}
		}
		foreach (ProcessChoice item in from item in list
			orderby item.Name, item.Title
			select item)
		{
			RunningProcessListBox.Items.Add(item);
		}
		foreach (ProcessChoice item2 in RunningProcessListBox.Items.OfType<ProcessChoice>())
		{
			if (processChoice != null && string.Equals(item2.Name, processChoice.Name, StringComparison.OrdinalIgnoreCase))
			{
				RunningProcessListBox.SelectedItem = item2;
				break;
			}
		}
	}

	private static ImageSource? TryGetProcessIcon(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return null;
		}
		try
		{
			if (!File.Exists(path))
			{
				return null;
			}
			using Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
			if (icon == null)
			{
				return null;
			}
			BitmapSource bitmapSource = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, new Int32Rect(0, 0, icon.Width, icon.Height), BitmapSizeOptions.FromEmptyOptions());
			if (bitmapSource.CanFreeze)
			{
				bitmapSource.Freeze();
			}
			return bitmapSource;
		}
		catch
		{
			return null;
		}
	}

	private void RefreshProcesses_Click(object sender, RoutedEventArgs e)
	{
		LoadProcessList(ProfileFilterBox.Text);
	}

	private void ProfileFilter_Changed(object sender, TextChangedEventArgs e)
	{
		LoadProcessList(ProfileFilterBox.Text);
	}

	private void RunningProcess_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (RunningProcessListBox.SelectedItem is ProcessChoice processChoice)
		{
			ProfileNameBox.Text = processChoice.Name;
		}
	}

	private void CaptureForegroundProcess_Click(object sender, RoutedEventArgs e)
	{
		nint foregroundWindow = GetForegroundWindow();
		uint lpdwProcessId = 0u;
		if (foregroundWindow != IntPtr.Zero)
		{
			GetWindowThreadProcessId(foregroundWindow, out lpdwProcessId);
		}
		string text = string.Empty;
		if (lpdwProcessId != 0)
		{
			try
			{
				using Process process = Process.GetProcessById((int)lpdwProcessId);
				text = process.ProcessName;
			}
			catch
			{
			}
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			try
			{
				using Process process2 = Process.GetCurrentProcess();
				text = process2.ProcessName;
			}
			catch
			{
			}
		}
		if (!string.IsNullOrWhiteSpace(text))
		{
			ProfileNameBox.Text = text;
		}
	}

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hwnd, out uint lpdwProcessId);

	protected override void OnClosed(EventArgs e)
	{
		try
		{
			IOledSaverController controller = _controller;
			if (controller != null)
			{
				controller.StateChanged -= OnStateChanged;
			}
		}
		catch
		{
		}
		try
		{
			IOledSaverController controller2 = _controller;
			if (controller2 != null)
			{
				controller2.SettingsChanged -= OnSettingsChanged;
			}
		}
		catch
		{
		}
		try
		{
			DetachCards();
		}
		catch
		{
		}
		base.OnClosed(e);
	}
}
