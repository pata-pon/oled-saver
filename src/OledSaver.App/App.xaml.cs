using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using OledSaver.App.Services;
using OledSaver.Core.Logging;
using OledSaver.Core.Models;
using OledSaver.Core.Services;
using OledSaver.Core.Storage;
using OledSaver.Ui;
using OledSaver.Windows;

namespace OledSaver.App;

public partial class App : System.Windows.Application
{
	private const string MutexName = "OledSaver.SingleInstance";

	private const string ShowEventName = "Local\\OledSaver.ShowPanel";

	private static readonly TimeSpan DisplayDebounce = TimeSpan.FromMilliseconds(700L);

	private readonly Mutex? _mutex;

	private readonly bool _createdNew;

	private EventWaitHandle? _showEvent;

	private Thread? _showThread;

	private bool _exiting;

	private SettingsStore? _settingsStore;

	private GammaService? _gamma;

	private OverlayWindowService? _overlays;

	private DisplayEnumerator? _enumerator;

	private RecoveryManager? _recovery;

	private StartupRegistration? _startup;

	private HotkeyService? _hotkeys;

	private IOledSaverController? _controller;

	private TrayVisualState _trayState;

	private TrayIconHost? _tray;

	private ContextMenu? _trayMenu;

	private MenuItem? _pauseMenuItem;

	private nint _trayIconHandle;

	private Window? _trayMenuWindow;

	private DispatcherTimer? _displayChangeTimer;

	private DispatcherTimer? _breakReminderTimer;

	private OsdWindow? _osdWindow;

	private QuickPanelWindow? _quickPanel;

	private SettingsWindow? _settingsWindow;

	private IdentifyWindow? _identifyWindow;

	private ScreensaverService? _screensaverService;

	private StaticCareService? _staticCareService;

	private RefreshService? _refreshService;

	private StaticRegionService? _staticRegionService;

	private InspectionWindow? _inspectionWindow;

	private readonly Dictionary<string, BlackoutWindow> _blackoutWindows = new Dictionary<string, BlackoutWindow>(StringComparer.OrdinalIgnoreCase);

	private bool _handlingFatal;

	private readonly List<string> _startupMessages = new List<string>();

	public App()
	{
		bool createdNew;
		try
		{
			_mutex = new Mutex(initiallyOwned: true, "OledSaver.SingleInstance", out createdNew);
		}
		catch (WaitHandleCannotBeOpenedException)
		{
			createdNew = false;
		}
		_createdNew = createdNew;
		if (!createdNew)
		{
			try
			{
				using EventWaitHandle eventWaitHandle = EventWaitHandle.OpenExisting("Local\\OledSaver.ShowPanel");
				eventWaitHandle.Set();
			}
			catch (WaitHandleCannotBeOpenedException)
			{
			}
			Shutdown(0);
		}
		else
		{
			ShutdownMode = ShutdownMode.OnExplicitShutdown;
			InitializeComponent();
		}
	}

	protected override void OnStartup(StartupEventArgs e)
	{
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Expected Obj, but got Unknown
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d6: Expected Obj, but got Unknown
		base.OnStartup(e);
		if (!_createdNew)
		{
			return;
		}
		AppLog.Initialize(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OledSaver", "logs", "app.log"));
		CrashLog.Initialize(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OledSaver", "logs"));
		DispatcherUnhandledException += (object _, DispatcherUnhandledExceptionEventArgs e2) =>
		{
			if (!_handlingFatal)
			{
				_handlingFatal = true;
				e2.Handled = true;
				WriteCrashReport(e2.Exception, "UI thread handler");
				LogUnhandled(e2.Exception);
				RestartAfterFailure();
			}
		};
		AppDomain.CurrentDomain.UnhandledException += (object _, UnhandledExceptionEventArgs e2) =>
		{
			if (e2.ExceptionObject is Exception exception)
			{
				WriteCrashReport(exception, "AppDomain unhandled");
				LogUnhandled(exception);
			}
		};
		TaskScheduler.UnobservedTaskException += (object? _, UnobservedTaskExceptionEventArgs e2) =>
		{
			WriteCrashReport(e2.Exception, "Task exception", fatal: false);
			LogUnhandled(e2.Exception);
		};
		try
		{
			_settingsStore = new SettingsStore();
			AppLog.Enabled = _settingsStore.Load(out string warning).DebugLogging;
			if (!string.IsNullOrWhiteSpace(warning))
			{
				_startupMessages.Add(warning);
			}
			_displayChangeTimer = new DispatcherTimer
			{
				Interval = DisplayDebounce
			};
			_displayChangeTimer.Tick += (object? _, EventArgs _) =>
			{
				_displayChangeTimer.Stop();
				CrashLog.Breadcrumb("Display settings changed; refreshing displays");
				_controller?.RefreshDisplays();
			};
			_gamma = new GammaService();
			_enumerator = new DisplayEnumerator();
			_recovery = new RecoveryManager(_gamma, _enumerator);
			_overlays = new OverlayWindowService();
			_startup = new StartupRegistration();
			foreach (string item in _recovery.RestorePending())
			{
				_startupMessages.Add(item);
			}
			try
			{
				SetProcessDpiAwarenessContext(new IntPtr(-4));
			}
			catch
			{
			}
			_hotkeys = new HotkeyService();
			_controller = new OledSaverController(_settingsStore, _recovery, _gamma, _overlays, _enumerator, _startup, _hotkeys);
			_screensaverService = new ScreensaverService(_controller);
			_staticCareService = new StaticCareService(_controller);
			_refreshService = new RefreshService(_controller);
			_staticRegionService = new StaticRegionService(_controller);
			(_controller as OledSaverController)?.ConfigureStaticCareActions(_staticCareService.TryStart);
			_controller.ConfigureScreensaverActions(_screensaverService.TryStart, _screensaverService.Stop);
			(_controller as OledSaverController)?.ConfigureRefreshActions(_refreshService.TryStart, _refreshService.Stop);
			(_controller as OledSaverController)?.ConfigureStaticRegionAction(_staticRegionService.Tick);
			_controller.ConfigureBreakReminderAction((bool enabled) =>
			{
				//IL_000c: Unknown result type (might be due to invalid IL or missing references)
				//IL_0011: Unknown result type (might be due to invalid IL or missing references)
				//IL_003d: Expected Obj, but got Unknown
				if (enabled)
				{
					if (_breakReminderTimer == null)
					{
						_breakReminderTimer = new DispatcherTimer
						{
							Interval = TimeSpan.FromMinutes(Math.Clamp(_controller.Settings.BreakReminderMinutes, 5, 180))
						};
						_breakReminderTimer.Tick += (object? _, EventArgs _) =>
						{
							IOledSaverController? controller = _controller;
							if (controller != null && controller.Settings.BreakRemindersEnabled)
							{
								ShowTrayBalloon("Look about 20 feet away for 20 seconds.", TrayBalloonKind.Info);
							}
						};
					}
					_breakReminderTimer.Start();
				}
				else
				{
					DispatcherTimer? breakReminderTimer = _breakReminderTimer;
					if (breakReminderTimer != null)
					{
						breakReminderTimer.Stop();
					}
				}
			});
			if (_controller.Settings.BreakRemindersEnabled)
			{
				_controller.SetBreakRemindersEnabled(enabled: true);
			}
			_controller.StateChanged += ControllerStateChanged;
			_controller.SettingsChanged += (object? _, EventArgs _) =>
			{
			};
			_controller.IdentifyRequested += (object? _, DisplayState state) =>
			{
				ShowIdentify(state);
			};
			_controller.InspectionRequested += (object? _, DisplayState state) =>
			{
				ShowInspection(state);
			};
			_controller.UserMessage += (object? _, string message) =>
			{
				ShowTrayBalloon(message, TrayBalloonKind.Warning);
			};
			_controller.OsdRequested += (object? _, string text) =>
			{
				ShowOsd(text);
			};
			_controller.CareReminder += (object? _, string message) =>
			{
				CrashLog.Breadcrumb("Care reminder: " + message);
				ShowTrayBalloon(message, TrayBalloonKind.Info);
			};
			_controller.Initialize();
			CrashLog.Breadcrumb("Controller initialized (" + Enumerable.Count(_controller.Displays) + " display(s))");
			ThemeManager.Apply(_controller.Settings.DarkMode);
			if (!string.IsNullOrWhiteSpace(_controller.StartupWarning))
			{
				_startupMessages.Add(_controller.StartupWarning);
			}
			CreateTray();
			StartShowThread();
			SystemEvents.SessionSwitch += OnSessionSwitch;
			SystemEvents.PowerModeChanged += OnPowerModeChanged;
			SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
			SystemEvents.SessionEnding += OnSessionEnding;
			UpdateTrayState(null, EventArgs.Empty);
			foreach (string startupMessage in _startupMessages)
			{
				ShowTrayBalloon(startupMessage, TrayBalloonKind.Info);
			}
			((DispatcherObject)this).Dispatcher.BeginInvoke((DispatcherPriority)2, (Delegate)(Action)(() =>
			{
				ShowQuickPanel();
			}));
			CrashLog.Breadcrumb("Startup complete");
		}
		catch (Exception ex)
		{
			LogUnhandled(ex);
			System.Windows.MessageBox.Show("OLED Saver could not start:\n" + ex.Message, "OLED Saver", MessageBoxButton.OK, MessageBoxImage.Hand);
			Shutdown(1);
		}
	}

	private void RestartAfterFailure()
	{
		_controller?.PanicRestore();
		System.Windows.MessageBox.Show("OLED Saver hit an unexpected error. Dimming has been restored and the app will close.", "OLED Saver", MessageBoxButton.OK, MessageBoxImage.Hand);
		Shutdown(1);
	}

	private void LogUnhandled(Exception exception)
	{
		try
		{
			AppLog.Error("Unhandled exception", exception);
		}
		catch
		{
		}
	}

	private void WriteCrashReport(Exception exception, string source, bool fatal = true)
	{
		try
		{
			CrashLog.Write(exception, source, DiagnosticsSnapshot(), fatal);
		}
		catch
		{
		}
	}

	private string? DiagnosticsSnapshot()
	{
		try
		{
			return _controller?.CreateDiagnosticsReport();
		}
		catch
		{
			return null;
		}
	}

	private void StartShowThread()
	{
		_showEvent = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, "Local\\OledSaver.ShowPanel");
		_showThread = new Thread(() =>
		{
			while (true)
			{
				try
				{
					if (!_showEvent.WaitOne())
					{
						break;
					}
				}
				catch (ObjectDisposedException)
				{
					break;
				}
				try
				{
					((DispatcherObject)this).Dispatcher.BeginInvoke((DispatcherPriority)9, (Delegate)new Action(ShowQuickPanel));
				}
				catch
				{
					break;
				}
			}
		})
		{
			IsBackground = true
		};
		_showThread.Start();
	}

	private void CreateTray()
	{
		_trayMenuWindow = new Window
		{
			Width = 0,
			Height = 0,
			WindowStyle = WindowStyle.None,
			ShowInTaskbar = false,
			ShowActivated = false,
			AllowsTransparency = true,
			Background = System.Windows.Media.Brushes.Transparent,
			Left = -10000,
			Top = -10000
		};
		_trayMenuWindow.Show();

		_trayMenu = new ContextMenu();
		MenuItem openItem = new MenuItem { Header = "Open panel" };
		openItem.Click += (_, _) => ShowQuickPanel();
		MenuItem screensaverItem = new MenuItem { Header = "Start screensaver" };
		screensaverItem.Click += (_, _) =>
		{
			CrashLog.Breadcrumb("Screensaver start requested");
			_controller?.StartScreensaver();
		};
		_pauseMenuItem = new MenuItem { Header = "Pause dimming" };
		_pauseMenuItem.Click += (_, _) =>
		{
			if (_controller != null)
			{
				_controller.SetPaused(!_controller.IsPaused);
			}
		};
		MenuItem resetItem = new MenuItem { Header = "Reset all dimming" };
		resetItem.Click += (_, _) =>
		{
			CrashLog.Breadcrumb("Reset all dimming requested");
			_controller?.ResetAllDimming();
		};
		MenuItem settingsItem = new MenuItem { Header = "Settings..." };
		settingsItem.Click += (_, _) => OpenSettings(SettingsPage.General);
		MenuItem aboutItem = new MenuItem { Header = "About" };
		aboutItem.Click += (_, _) => OpenSettings(SettingsPage.About);
		MenuItem exitItem = new MenuItem { Header = "Exit" };
		exitItem.Click += (_, _) => RequestExit();

		_trayMenu.Items.Add(openItem);
		_trayMenu.Items.Add(new Separator());
		_trayMenu.Items.Add(screensaverItem);
		_trayMenu.Items.Add(new Separator());
		_trayMenu.Items.Add(_pauseMenuItem);
		_trayMenu.Items.Add(resetItem);
		_trayMenu.Items.Add(new Separator());
		_trayMenu.Items.Add(settingsItem);
		_trayMenu.Items.Add(aboutItem);
		_trayMenu.Items.Add(new Separator());
		_trayMenu.Items.Add(exitItem);

		_tray = new TrayIconHost();
		_trayIconHandle = TrayIconFactory.Create(TrayVisualState.Active);
		_tray.SetIcon(_trayIconHandle);
		_tray.SetTooltip("OLED Saver");
		_tray.LeftClick += () => ((DispatcherObject)this).Dispatcher.BeginInvoke((Action)ShowQuickPanel);
		_tray.DoubleClick += () => ((DispatcherObject)this).Dispatcher.BeginInvoke((Action)ShowQuickPanel);
		_tray.ContextMenuRequested += (x, y) => ((DispatcherObject)this).Dispatcher.BeginInvoke((Action)(() => ShowTrayMenu(x, y)));
		_tray.BalloonClicked += () => ((DispatcherObject)this).Dispatcher.BeginInvoke((Action)ShowQuickPanel);
	}

	private void ShowTrayMenu(int x, int y)
	{
		if (_trayMenu == null)
		{
			return;
		}
		SetForegroundWindow(_tray?.WindowHandle ?? 0);
		_trayMenu.PlacementTarget = _trayMenuWindow;
		_trayMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
		_trayMenu.IsOpen = true;
	}

	private void ControllerStateChanged(object? sender, EventArgs e)
	{
		((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)(() =>
		{
			UpdateTrayState(null, EventArgs.Empty);
			UpdateBlackoutWindows();
		}), Array.Empty<object>());
	}

	private void UpdateBlackoutWindows()
	{
		if (_controller == null)
		{
			return;
		}
		HashSet<string> currentIds = new HashSet<string>();
		foreach (DisplayState display in _controller.Displays)
		{
			currentIds.Add(display.Id);
			BlackoutWindow value2;
			if (display.IsBlackedOut)
			{
				if (!_blackoutWindows.TryGetValue(display.Id, out BlackoutWindow value))
				{
					value = new BlackoutWindow(display.Name, _controller.Settings.BlackoutMinutes * 60);
					_blackoutWindows[display.Id] = value;
					WindowPlacement.Bounds(value, display.Left, display.Top, display.Width, display.Height);
					value.Show();
				}
				WindowPlacement.Bounds(value, display.Left, display.Top, display.Width, display.Height);
			}
			else if (_blackoutWindows.TryGetValue(display.Id, out value2))
			{
				value2.Close();
				_blackoutWindows.Remove(display.Id);
			}
		}
		foreach (string staleId in _blackoutWindows.Keys.Where((string id) => !currentIds.Contains(id)).ToList())
		{
			_blackoutWindows[staleId].Close();
			_blackoutWindows.Remove(staleId);
		}
	}

	private void UpdateTrayState(object? sender, EventArgs? e = null)
	{
		if (_tray != null && _controller != null)
		{
			bool flag = _controller.Displays.Any((DisplayState state) => state.HasError);
			bool isPaused = _controller.IsPaused;
			bool flag2 = _controller.Displays.Any((DisplayState state) => state.IsActiveDimming);
			bool flag3 = _controller.Displays.Any((DisplayState state) => state.HdrEnabled);
			ref TrayVisualState trayState = ref _trayState;
			TrayVisualState trayVisualState;
			if (flag)
			{
				trayVisualState = TrayVisualState.Error;
			}
			else
			{
				trayVisualState = (isPaused ? TrayVisualState.Paused : (flag2 ? TrayVisualState.Dimmed : (flag3 ? TrayVisualState.Hdr : TrayVisualState.Active)));
			}
			trayState = trayVisualState;
			nint newIcon = TrayIconFactory.Create(_trayState);
			nint oldIcon = _trayIconHandle;
			_trayIconHandle = newIcon;
			_tray.SetIcon(newIcon);
			if (oldIcon != 0)
			{
				TrayIconFactory.Destroy(oldIcon);
			}
			string text;
			if (_controller.IsPaused)
			{
				text = "OLED Saver - paused";
			}
			else if (flag)
			{
				text = "OLED Saver - check displays";
			}
			else if (flag2)
			{
				text = "OLED Saver - dimmed";
			}
			else
			{
				text = (flag3 ? "OLED Saver - HDR" : "OLED Saver - active");
			}
			_tray.SetTooltip(text);
			if (_pauseMenuItem != null)
			{
				_pauseMenuItem.Header = (_controller.IsPaused ? "Resume dimming" : "Pause dimming");
			}
			if (_osdWindow == null)
			{
				_osdWindow = new OsdWindow();
			}
		}
	}

	private void ShowQuickPanel()
	{
		if (_controller == null)
		{
			return;
		}
		CrashLog.Breadcrumb("Quick panel shown");
		if (_quickPanel == null)
		{
			_quickPanel = new QuickPanelWindow(_controller, () =>
			{
				OpenSettings(SettingsPage.General);
			});
		}
		_quickPanel.Closed += (object? _, EventArgs _) =>
		{
			CrashLog.Breadcrumb("Quick panel closed");
			_quickPanel = null;
		};
		_quickPanel.ShowNearTray();
		_quickPanel.Activate();
	}

	private void OpenSettings(SettingsPage page)
	{
		CrashLog.Breadcrumb("Settings window opened (" + page.ToString() + ")");
		if (_settingsWindow == null || !_settingsWindow.IsLoaded)
		{
			_settingsWindow = new SettingsWindow(_controller, page);
			_settingsWindow.Closed += (object? _, EventArgs _) =>
			{
				CrashLog.Breadcrumb("Settings window closed");
				_settingsWindow = null;
			};
			_settingsWindow.Show();
			_settingsWindow.Activate();
		}
		else
		{
			_settingsWindow.ShowPage(page);
			_settingsWindow.Show();
			_settingsWindow.Activate();
			_settingsWindow.Activate();
		}
	}

	private void ShowIdentify(DisplayState state)
	{
		((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)(() =>
		{
			try
			{
				_identifyWindow?.Close();
				_identifyWindow = new IdentifyWindow(state.Name);
				_identifyWindow.Closed += (object? _, EventArgs _) =>
				{
					_identifyWindow = null;
				};
				_identifyWindow.Show();
				WindowPlacement.Bounds(_identifyWindow, state.Left, state.Top, state.Width, state.Height);
			}
			catch
			{
			}
		}), Array.Empty<object>());
	}

	private void ShowInspection(DisplayState state)
	{
		((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)(() =>
		{
			try
			{
				_inspectionWindow?.Close();
				_inspectionWindow = new InspectionWindow(state.Name);
				_inspectionWindow.Closed += (object? _, EventArgs _) =>
				{
					_inspectionWindow = null;
				};
				WindowPlacement.Bounds(_inspectionWindow, state.Left, state.Top, state.Width, state.Height);
				_inspectionWindow.Show();
				_inspectionWindow.Begin();
			}
			catch (Exception ex)
			{
				System.Windows.MessageBox.Show(ex.Message, "OLED Saver", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
		}), Array.Empty<object>());
	}

	private void ShowOsd(string text)
	{
		((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)(() =>
		{
			if (_osdWindow == null)
			{
				_osdWindow = new OsdWindow();
			}
			_osdWindow.ShowMessage(text, _controller?.Settings.Osd.DurationMs ?? 1200);
		}), Array.Empty<object>());
	}

	private void ShowTrayBalloon(string message, TrayBalloonKind kind)
	{
		if (string.IsNullOrWhiteSpace(message) || _tray == null)
		{
			return;
		}
		try
		{
			_tray.ShowBalloon("OLED Saver", message, kind);
		}
		catch
		{
		}
	}

	private void RequestExit()
	{
		if (_exiting)
		{
			return;
		}
		CrashLog.Breadcrumb("Exit requested");
		if (_controller != null && !_controller.TryShutdown(out string error))
		{
			if (System.Windows.MessageBox.Show("Dimming could not be fully restored:\n" + error + "\n\nRetry restoring before exit?", "OLED Saver", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) == MessageBoxResult.Yes)
			{
				RequestExit();
			}
			return;
		}
		_exiting = true;
		try
		{
			_tray?.Dispose();
			_tray = null;
			if (_trayIconHandle != 0)
			{
				TrayIconFactory.Destroy(_trayIconHandle);
				_trayIconHandle = 0;
			}
			_trayMenuWindow?.Close();
			_trayMenuWindow = null;
			_quickPanel?.Close();
			_settingsWindow?.Close();
			_identifyWindow?.Close();
			_osdWindow?.Close();
			_screensaverService?.Stop();
			foreach (BlackoutWindow value in _blackoutWindows.Values)
			{
				value.Close();
			}
			_blackoutWindows.Clear();
		}
		finally
		{
			_controller?.Dispose();
			_controller = null;
		}
		Shutdown(0);
	}

	private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
	{
		if (_controller != null)
		{
			switch (e.Reason)
			{
			case SessionSwitchReason.ConsoleDisconnect:
			case SessionSwitchReason.RemoteDisconnect:
			case SessionSwitchReason.SessionLock:
				CrashLog.Breadcrumb("Session locked; suspending dimming");
				_controller.SuspendForSystem("locked");
				break;
			case SessionSwitchReason.ConsoleConnect:
			case SessionSwitchReason.RemoteConnect:
			case SessionSwitchReason.SessionUnlock:
				CrashLog.Breadcrumb("Session unlocked; resuming dimming");
				_controller.ResumeFromSystem();
				break;
			case SessionSwitchReason.SessionLogon:
			case SessionSwitchReason.SessionLogoff:
				break;
			}
		}
	}

	private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
	{
		if (_controller != null)
		{
			if (e.Mode == PowerModes.Suspend)
			{
				CrashLog.Breadcrumb("System suspend; suspending dimming");
				_controller.SuspendForSystem("sleep");
			}
			else if (e.Mode == PowerModes.Resume)
			{
				CrashLog.Breadcrumb("System resume; resuming dimming");
				_controller.ResumeFromSystem();
			}
		}
	}

	private void OnDisplaySettingsChanged(object? sender, EventArgs e)
	{
		if (_displayChangeTimer != null)
		{
			_displayChangeTimer.Stop();
			_displayChangeTimer.Start();
		}
	}

	private void OnSessionEnding(object sender, SessionEndingEventArgs e)
	{
		CrashLog.Breadcrumb("Session ending; restoring dimming");
		_controller?.PanicRestore();
	}

	protected override void OnExit(ExitEventArgs e)
	{
		try
		{
			SystemEvents.SessionSwitch -= OnSessionSwitch;
			SystemEvents.PowerModeChanged -= OnPowerModeChanged;
			SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
			SystemEvents.SessionEnding -= OnSessionEnding;
		}
		catch
		{
		}
		if (!_exiting)
		{
			try
			{
				_controller?.TryShutdown(out string _);
			}
			catch
			{
			}
			try
			{
				_controller?.Dispose();
			}
			catch
			{
			}
		}
		try
		{
			_tray?.Dispose();
		}
		catch
		{
		}
		try
		{
			if (_trayIconHandle != 0)
			{
				TrayIconFactory.Destroy(_trayIconHandle);
				_trayIconHandle = 0;
			}
		}
		catch
		{
		}
		try
		{
			_trayMenuWindow?.Close();
			_trayMenuWindow = null;
		}
		catch
		{
		}
		try
		{
			_showEvent?.Set();
			_showThread?.Join(TimeSpan.FromSeconds(1L));
		}
		catch
		{
		}
		try
		{
			_showEvent?.Dispose();
		}
		catch
		{
		}
		try
		{
			_mutex?.ReleaseMutex();
		}
		catch
		{
		}
		_mutex?.Dispose();
		base.OnExit(e);
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool SetProcessDpiAwarenessContext(nint value);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool SetForegroundWindow(nint hWnd);
}

