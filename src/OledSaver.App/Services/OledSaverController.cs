using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using OledSaver.Core.Logging;
using OledSaver.Core.Models;
using OledSaver.Core.Policy;
using OledSaver.Core.Services;
using OledSaver.Core.Storage;
using OledSaver.Windows;

namespace OledSaver.App.Services;

public sealed class OledSaverController : IOledSaverController, IDisposable
{
	private struct LASTINPUTINFO
	{
		public uint cbSize;

		public uint dwTime;
	}

	private struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private struct POINT
	{
		public int X;

		public int Y;
	}

	private sealed class DisplayRuntime
	{
		public DisplayDescriptor Descriptor { get; set; }

		public DisplayState State { get; }

		public ushort[]? OriginalRamp { get; set; }

		public bool GammaWritable { get; set; }

		public bool GammaApplied { get; set; }

		public bool OverlayApplied { get; set; }

		public HardwareBrightnessChannel? Hardware { get; set; }

		public bool HardwareApplied { get; set; }

		public EffectiveMechanism AppliedMechanism { get; set; }

		public int AppliedPercent { get; set; }

		public int PendingPercent { get; set; }

		public DispatcherTimer? HardwareTimer { get; set; }

		public string? RestoreError { get; set; }

		public DisplayRuntime(DisplayDescriptor descriptor, DisplayState state)
		{
			Descriptor = descriptor;
			State = state;
		}
	}

	private readonly SettingsStore _settingsStore;

	private readonly GammaService _gamma;

	private readonly OverlayWindowService _overlays;

	private readonly DisplayEnumerator _enumerator;

	private readonly RecoveryManager _recovery;

	private readonly StartupRegistration _startup;

	private readonly IHotkeyService _hotkeys;

	private readonly DispatcherTimer _hdrTimer;

	private readonly DispatcherTimer _saveTimer;

	private readonly Dictionary<string, DisplayRuntime> _runtime = new Dictionary<string, DisplayRuntime>(StringComparer.OrdinalIgnoreCase);

	private readonly List<DisplayState> _displays = new List<DisplayState>();

	private readonly List<string> _warnings = new List<string>();

	private readonly Dictionary<string, int> _toggleMemory = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

	private AppSettings _settings;

	private bool _userPaused;

	private bool _systemSuspended;

	private bool _timedPauseActive;

	private DateTime? _pauseUntil;

	private readonly HashSet<string> _blackedOut = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private bool _isScreensaverActive;

	private Func<bool>? _startScreensaverAction;

	private Action? _stopScreensaverAction;

	private Func<bool>? _startStaticCareAction;

	private Func<bool>? _startRefreshAction;

	private Action? _stopRefreshAction;

	private Action? _staticRegionAction;

	private Action<bool>? _breakReminderAction;

	private bool _isRefreshActive;

	private readonly PanelCareTracker _panelCareTracker = new PanelCareTracker();

	private string? _staticSessionProcess;

	private string? _staticSessionDisplayId;

	private DateTime _staticSessionStarted;

	private bool _staticSessionReminderSent;

	private int _monitorTick;

	private readonly Dictionary<string, DispatcherTimer> _blackoutTimers = new Dictionary<string, DispatcherTimer>(StringComparer.OrdinalIgnoreCase);

	private bool _idleDimActive;

	private bool _fullscreenPauseActive;

	private bool _capturePauseActive;

	private bool _scheduleActive;

	private bool _shutdown;

	private bool _refreshing;

	private bool _saveErrorReported;

	private CancellationTokenSource? _capabilityCts;

	private readonly DispatcherTimer _monitorTimer;

	private bool _initialized;

	private readonly List<ProcessProfile> _profiles = new List<ProcessProfile>();

	private ProcessProfile? _activeProfile;

	private string? _activeProfileDisplayId;

	private string? _profileProcess;

	public AppSettings Settings => _settings;

	public IReadOnlyList<DisplayState> Displays => _displays;

	public bool IsPaused
	{
		get
		{
			if (!_userPaused)
			{
				return _timedPauseActive;
			}
			return true;
		}
	}

	public bool IsScreensaverActive => _isScreensaverActive;

	public bool IsRefreshActive => _isRefreshActive;

	public bool IsInitialized => _initialized;

	public bool ShouldShowStartupPrompt => !_settings.StartWithWindowsPrompted;

	public bool StartWithWindows => _settings.StartWithWindows;

	public string HotkeyStatus => _hotkeys.Status;

	public HotkeySettings Hotkeys => _settings.Hotkeys;

	public string AppVersion
	{
		get
		{
			Version version = typeof(OledSaverController).Assembly.GetName().Version;
			if ((object)version != null)
			{
				return $"{version.Major}.{version.Minor}.{version.Build}";
			}
			return "0.1.0";
		}
	}

	public string? StartupWarning
	{
		get
		{
			if (_warnings.Count != 0)
			{
				return string.Join(" ", _warnings);
			}
			return null;
		}
	}

	public event EventHandler? StateChanged;

	public event EventHandler? SettingsChanged;

	public event EventHandler<DisplayState>? IdentifyRequested;

	public event EventHandler<string>? UserMessage;

	public event EventHandler<string>? OsdRequested;

	public event EventHandler<DisplayState>? InspectionRequested;

	public event EventHandler<string>? CareReminder;

	public OledSaverController(SettingsStore settingsStore, RecoveryManager recovery, GammaService gamma, OverlayWindowService overlays, DisplayEnumerator enumerator, StartupRegistration startup, IHotkeyService hotkeys)
	{
		//IL_0111: Unknown result type (might be due to invalid IL or missing references)
		//IL_0116: Unknown result type (might be due to invalid IL or missing references)
		//IL_0128: Expected Obj, but got Unknown
		//IL_0141: Unknown result type (might be due to invalid IL or missing references)
		//IL_0146: Unknown result type (might be due to invalid IL or missing references)
		//IL_015c: Expected Obj, but got Unknown
		//IL_0175: Unknown result type (might be due to invalid IL or missing references)
		//IL_017a: Unknown result type (might be due to invalid IL or missing references)
		//IL_018c: Expected Obj, but got Unknown
		_settingsStore = settingsStore;
		_recovery = recovery;
		_gamma = gamma;
		_overlays = overlays;
		_enumerator = enumerator;
		_startup = startup;
		_hotkeys = hotkeys;
		_settings = settingsStore.Load(out string warning);
		_profiles.Clear();
		_profiles.AddRange(_settings.Profiles.Select((ProcessProfile profile) => profile.Clone()));
		if (!string.IsNullOrWhiteSpace(warning))
		{
			_warnings.Add(warning);
		}
		_hdrTimer = new DispatcherTimer((DispatcherPriority)4)
		{
			Interval = TimeSpan.FromSeconds(5L)
		};
		_hdrTimer.Tick += OnHdrTimerTick;
		_saveTimer = new DispatcherTimer((DispatcherPriority)4)
		{
			Interval = TimeSpan.FromMilliseconds(600L)
		};
		_saveTimer.Tick += (object? _, EventArgs _) =>
		{
			_saveTimer.Stop();
			SaveNow();
		};
		_monitorTimer = new DispatcherTimer((DispatcherPriority)4)
		{
			Interval = TimeSpan.FromSeconds(5L)
		};
		_monitorTimer.Tick += (object? _, EventArgs _) =>
		{
			UpdateMonitorState();
		};
		_hotkeys.ActionTriggered += OnHotkeyAction;
	}

	public void Initialize()
	{
		if (_initialized)
		{
			return;
		}
		AppLog.Enabled = _settings.DebugLogging;
		EnumerateAndMerge();
		ProbeGamma();
		ApplyAll(immediate: true);
		ReconcileStartupRegistration();
		if (_settings.Hotkeys.Enabled)
		{
			_hotkeys.TryApply(_settings.Hotkeys, out string error);
			if (!string.IsNullOrWhiteSpace(error))
			{
				_warnings.Add(error);
			}
		}
		SyncSettingsFromStates();
		SaveNow();
		_hdrTimer.Start();
		_monitorTimer.Start();
		UpdateMonitorState();
		_initialized = true;
		StartCapabilityProbe();
		NotifyStateChanged();
	}

	public void SetExtraDim(string displayId, int percent)
	{
		if (!_runtime.TryGetValue(displayId, out DisplayRuntime value))
		{
			return;
		}
		int num = DimmingPolicy.ClampPercent(percent);
		if (value.State.ExtraDimPercent != num)
		{
			value.State.ExtraDimPercent = num;
			UpdateSetting(value);
			SaveSoon();
			if (num > 0 && IsHardwareApplied(value))
			{
				value.PendingPercent = num;
				ScheduleHardware(value);
			}
			else
			{
				CancelHardwareTimer(value);
				ApplyDisplay(value, immediate: false);
			}
			NotifyStateChanged();
		}
	}

	public void SetMode(string displayId, DisplayMode mode)
	{
		if (_runtime.TryGetValue(displayId, out DisplayRuntime value) && value.State.Mode != mode)
		{
			value.State.Mode = mode;
			UpdateSetting(value);
			CancelHardwareTimer(value);
			ApplyDisplay(value, immediate: true);
			SaveSoon();
			NotifyStateChanged();
		}
	}

	public void SetDisplayEnabled(string displayId, bool enabled)
	{
		if (_runtime.TryGetValue(displayId, out DisplayRuntime value) && value.State.Enabled != enabled)
		{
			value.State.Enabled = enabled;
			UpdateSetting(value);
			CancelHardwareTimer(value);
			ApplyDisplay(value, immediate: true);
			SaveSoon();
			NotifyStateChanged();
		}
	}

	public void SetDebugLogging(bool enabled)
	{
		_settings.DebugLogging = enabled;
		AppLog.Enabled = enabled;
		SaveNow();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	public void ConfigureBreakReminderAction(Action<bool>? action)
	{
		_breakReminderAction = action;
	}

	public void SetBreakRemindersEnabled(bool enabled)
	{
		_settings.BreakRemindersEnabled = enabled;
		SaveNow();
		_breakReminderAction?.Invoke(enabled);
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	public void SetDarkMode(bool enabled)
	{
		_settings.DarkMode = enabled;
		_settings.Theme = (enabled ? "dark" : "default");
		SaveNow();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	public void SetStaticCareSettings(StaticCareSettings settings)
	{
		_settings.StaticCare = new StaticCareSettings
		{
			Enabled = settings.Enabled,
			IdleMinutes = Math.Clamp(settings.IdleMinutes, 1, 240),
			DurationSeconds = Math.Clamp(settings.DurationSeconds, 5, 300),
			Opacity = Math.Clamp(settings.Opacity, 0.01, 0.3),
			Pattern = ScreensaverPatterns.Normalize(settings.Pattern),
			DisplayIds = ((settings.DisplayIds == null) ? new List<string>() : new List<string>(settings.DisplayIds)),
			RegionEnabled = settings.RegionEnabled,
			RegionIdleMinutes = Math.Clamp(settings.RegionIdleMinutes, 1, 240),
			RegionDurationSeconds = Math.Clamp(settings.RegionDurationSeconds, 5, 300),
			RegionCooldownMinutes = Math.Clamp(settings.RegionCooldownMinutes, 1, 240),
			RegionOpacity = Math.Clamp(settings.RegionOpacity, 0.01, 0.3)
		};
		SaveNow();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	public void SetPanelCareSettings(PanelCareSettings settings)
	{
		_settings.PanelCare = new PanelCareSettings
		{
			StaticSessionReminderEnabled = settings.StaticSessionReminderEnabled,
			StaticSessionReminderMinutes = Math.Clamp(settings.StaticSessionReminderMinutes, 10, 360),
			RefreshEnabled = settings.RefreshEnabled,
			RefreshTime = (string.IsNullOrWhiteSpace(settings.RefreshTime) ? "21:00" : settings.RefreshTime),
			RefreshDurationSeconds = Math.Clamp(settings.RefreshDurationSeconds, 10, 600),
			RefreshPattern = ScreensaverPatterns.Normalize(settings.RefreshPattern)
		};
		SaveNow();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	public void SetScreensaverSettings(ScreensaverSettings settings)
	{
		_settings.Screensaver = new ScreensaverSettings
		{
			Enabled = settings.Enabled,
			IdleMinutes = Math.Clamp(settings.IdleMinutes, 1, 240),
			Opacity = Math.Clamp(settings.Opacity, 0.1, 1.0),
			Speed = Math.Clamp(settings.Speed, 0.25, 4.0),
			Density = Math.Clamp(settings.Density, 0.25, 4.0),
			PatternIds = ScreensaverPatterns.NormalizeList(settings.PatternIds),
			DisplayIds = ((settings.DisplayIds == null) ? new List<string>() : new List<string>(settings.DisplayIds))
		};
		SaveNow();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	public void SetProfiles(List<ProcessProfile> profiles)
	{
		_settings.Profiles.Clear();
		_settings.Profiles.AddRange(profiles.Select((ProcessProfile profile) => profile.Clone()));
		_profiles.Clear();
		_profiles.AddRange(profiles.Select((ProcessProfile profile) => profile.Clone()));
		ApplyAll(immediate: true);
		SaveNow();
		NotifyStateChanged();
	}

	public void SetScheduleSettings(ScheduleSettings schedule)
	{
		_settings.Schedule = new ScheduleSettings
		{
			Enabled = schedule.Enabled,
			Mode = schedule.Mode,
			StartTime = schedule.StartTime,
			EndTime = schedule.EndTime,
			TransitionMinutes = schedule.TransitionMinutes,
			LevelPercent = schedule.LevelPercent,
			Latitude = schedule.Latitude,
			Longitude = schedule.Longitude
		};
		ApplyAll(immediate: true);
		SaveNow();
		NotifyStateChanged();
	}

	public void SetComfortSettings(bool idleDim, bool schedule, bool fullscreenPause, bool captureAwarePause, bool ambientLight)
	{
		_settings.IdleDim.Enabled = idleDim;
		_settings.Schedule.Enabled = schedule;
		_settings.FullscreenDimPauseEnabled = fullscreenPause;
		_settings.CaptureAwarePause.Enabled = captureAwarePause;
		_settings.AmbientLight.Enabled = ambientLight;
		SaveNow();
		UpdateMonitorState();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	public void SetAllExtraDim(int percent)
	{
		int num = DimmingPolicy.ClampPercent(percent);
		foreach (DisplayRuntime value in _runtime.Values)
		{
			if (value.State.Mode != DisplayMode.Off)
			{
				value.State.ExtraDimPercent = num;
				UpdateSetting(value);
				if (num > 0 && IsHardwareApplied(value))
				{
					value.PendingPercent = num;
					ScheduleHardware(value);
				}
				else
				{
					CancelHardwareTimer(value);
					ApplyDisplay(value, immediate: false);
				}
			}
		}
		SaveSoon();
		NotifyStateChanged();
	}

	public void SetPaused(bool paused)
	{
		_timedPauseActive = false;
		_pauseUntil = null;
		if (_userPaused != paused)
		{
			_userPaused = paused;
			_toggleMemory.Clear();
			ApplyAll(immediate: true);
			NotifyStateChanged();
		}
	}

	public void PauseFor(TimeSpan duration)
	{
		_userPaused = false;
		_timedPauseActive = true;
		_pauseUntil = DateTime.UtcNow.Add(duration);
		ApplyAll(immediate: true);
		NotifyStateChanged();
	}

	public void Blackout(string displayId)
	{
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Unknown result type (might be due to invalid IL or missing references)
		//IL_0089: Expected Obj, but got Unknown
		if (!_runtime.TryGetValue(displayId, out DisplayRuntime value))
		{
			return;
		}
		value.State.IsBlackedOut = true;
		ApplyDisplay(value, immediate: true);
		int num = Math.Clamp(_settings.BlackoutMinutes, 0, 120);
		if (num > 0)
		{
			if (_blackoutTimers.TryGetValue(displayId, out DispatcherTimer value2))
			{
				value2.Stop();
			}
			DispatcherTimer timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMinutes(num)
			};
			timer.Tick += (object? _, EventArgs _) =>
			{
				timer.Stop();
				CancelBlackout(displayId);
			};
			_blackoutTimers[displayId] = timer;
			timer.Start();
		}
		NotifyStateChanged();
	}

	public void InspectDisplay(string displayId)
	{
		if (_runtime.TryGetValue(displayId, out DisplayRuntime value))
		{
			InspectionRequested?.Invoke(this, value.State);
		}
	}

	public void CancelBlackout(string displayId)
	{
		if (_runtime.TryGetValue(displayId, out DisplayRuntime value))
		{
			value.State.IsBlackedOut = false;
			if (_blackoutTimers.TryGetValue(displayId, out DispatcherTimer value2))
			{
				value2.Stop();
				_blackoutTimers.Remove(displayId);
			}
			ApplyDisplay(value, immediate: true);
			NotifyStateChanged();
		}
	}

	public void ConfigureScreensaverActions(Func<bool>? startAction, Action? stopAction)
	{
		_startScreensaverAction = startAction;
		_stopScreensaverAction = stopAction;
	}

	public void ConfigureStaticCareActions(Func<bool>? startAction)
	{
		_startStaticCareAction = startAction;
	}

	public void ConfigureRefreshActions(Func<bool>? startAction, Action? stopAction)
	{
		_startRefreshAction = startAction;
		_stopRefreshAction = stopAction;
	}

	public void ConfigureStaticRegionAction(Action? action)
	{
		_staticRegionAction = action;
	}

	public void StartScreensaver()
	{
		if (!_isScreensaverActive && _startScreensaverAction != null)
		{
			if (_startScreensaverAction())
			{
				_isScreensaverActive = true;
				ApplyAll(immediate: true);
				NotifyStateChanged();
			}
			else
			{
				UserMessage?.Invoke(this, "No eligible displays are available for the screensaver.");
			}
		}
	}

	public void StopScreensaver()
	{
		if (_isScreensaverActive)
		{
			_stopScreensaverAction?.Invoke();
			_isScreensaverActive = false;
			ApplyAll(immediate: true);
			NotifyStateChanged();
		}
	}

	public void StartRefresh()
	{
		if (!_isRefreshActive)
		{
			_isRefreshActive = true;
			ApplyAll(immediate: true);
			if (_startRefreshAction == null || !_startRefreshAction())
			{
				_isRefreshActive = false;
				ApplyAll(immediate: true);
			}
			else
			{
				_panelCareTracker.RecordRefresh(DateTime.Now);
				NotifyStateChanged();
			}
		}
	}

	public void StopRefresh()
	{
		if (_isRefreshActive)
		{
			_isRefreshActive = false;
			_stopRefreshAction?.Invoke();
			ApplyAll(immediate: true);
			NotifyStateChanged();
		}
	}

	public PanelCareSummary GetCareSummary()
	{
		return _panelCareTracker.GetSummary(_settings.PanelCare, _settings.StaticCare);
	}

	public void ResetAllDimming()
	{
		_toggleMemory.Clear();
		foreach (DisplayRuntime value in _runtime.Values)
		{
			if (value.State.ExtraDimPercent != 0)
			{
				value.State.ExtraDimPercent = 0;
				UpdateSetting(value);
				CancelHardwareTimer(value);
				ApplyDisplay(value, immediate: true);
			}
		}
		SaveSoon();
		NotifyStateChanged();
	}

	public void Identify(string displayId)
	{
		if (_runtime.TryGetValue(displayId, out DisplayRuntime value))
		{
			IdentifyRequested?.Invoke(this, value.State);
		}
	}

	public bool SetStartWithWindows(bool enabled, out string? error)
	{
		if (!_startup.TrySet(enabled, out error))
		{
			return false;
		}
		_settings.StartWithWindows = enabled;
		_settings.StartWithWindowsPrompted = true;
		SaveNow();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
		NotifyStateChanged();
		return true;
	}

	public void CompleteStartWithWindowsPrompt(bool enable)
	{
		_settings.StartWithWindowsPrompted = true;
		if (enable)
		{
			SetStartWithWindows(enabled: true, out string error);
			if (!string.IsNullOrWhiteSpace(error))
			{
				UserMessage?.Invoke(this, error);
			}
		}
		else
		{
			SaveNow();
		}
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	public void RefreshDisplays()
	{
		if (_shutdown || _refreshing)
		{
			return;
		}
		_refreshing = true;
		try
		{
			EnumerateAndMerge();
			ApplyAll(immediate: true);
			SyncSettingsFromStates();
			SaveNow();
			StartCapabilityProbe();
			NotifyStateChanged();
		}
		catch (Exception ex)
		{
			AppLog.Error("Display refresh failed", ex);
			UserMessage?.Invoke(this, "Could not refresh displays: " + ex.Message);
		}
		finally
		{
			_refreshing = false;
		}
	}

	public void SuspendForSystem(string reason)
	{
		if (!_systemSuspended)
		{
			if (_isScreensaverActive)
			{
				StopScreensaver();
			}
			AppLog.Info("Suspending dimming: " + reason);
			_systemSuspended = true;
			ApplyAll(immediate: true);
			NotifyStateChanged();
		}
	}

	public void ResumeFromSystem()
	{
		if (_systemSuspended)
		{
			AppLog.Info("Resuming dimming.");
			_systemSuspended = false;
			RefreshDisplays();
		}
	}

	public bool ApplyHotkeys(HotkeySettings settings, out string? error)
	{
		bool result = _hotkeys.TryApply(settings, out error);
		_settings.Hotkeys = settings.Clone();
		SaveNow();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
		NotifyStateChanged();
		return result;
	}

	public void PanicRestore()
	{
		_hdrTimer.Stop();
		_saveTimer.Stop();
		_monitorTimer.Stop();
		_capabilityCts?.Cancel();
		if (_isScreensaverActive)
		{
			_stopScreensaverAction?.Invoke();
			_isScreensaverActive = false;
		}
		foreach (DispatcherTimer value in _blackoutTimers.Values)
		{
			value.Stop();
		}
		_blackoutTimers.Clear();
		foreach (DisplayRuntime value2 in _runtime.Values)
		{
			CancelHardwareTimer(value2);
			RestoreMechanism(value2);
		}
		_overlays.HideAll();
		_recovery.Save();
	}

	public bool TryShutdown(out string? error)
	{
		error = null;
		if (_shutdown)
		{
			return true;
		}
		_hdrTimer.Stop();
		_saveTimer.Stop();
		_monitorTimer.Stop();
		_capabilityCts?.Cancel();
		foreach (DispatcherTimer value in _blackoutTimers.Values)
		{
			value.Stop();
		}
		List<string> list = new List<string>();
		foreach (DisplayRuntime value2 in _runtime.Values)
		{
			CancelHardwareTimer(value2);
			if (!RestoreMechanism(value2))
			{
				list.Add(value2.State.Name + ": " + (value2.RestoreError ?? "the original state could not be restored"));
			}
		}
		_overlays.HideAll();
		if (!_recovery.Save())
		{
			list.Add("The recovery file could not be updated.");
		}
		if (list.Count > 0)
		{
			_hdrTimer.Start();
			error = string.Join(Environment.NewLine, list);
			return false;
		}
		_settings.Hotkeys = _settings.Hotkeys.Clone();
		SyncSettingsFromStates();
		SaveNow();
		_hotkeys.Dispose();
		_shutdown = true;
		return true;
	}

	public string CreateDiagnosticsReport()
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("OLED Saver diagnostics");
		stringBuilder.AppendLine("Version: " + AppVersion);
		stringBuilder.AppendLine("OS: " + Environment.OSVersion);
		stringBuilder.AppendLine("Paused: " + _userPaused);
		stringBuilder.AppendLine("System suspended: " + _systemSuspended);
		stringBuilder.AppendLine("Start with Windows: " + _settings.StartWithWindows);
		stringBuilder.AppendLine("Hotkeys: " + _hotkeys.Status);
		stringBuilder.AppendLine("Recovery pending: " + _recovery.HasPendingState);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Displays:");
		foreach (DisplayRuntime item in _runtime.Values.OrderBy((DisplayRuntime item) => item.State.Left))
		{
			DisplayState state = item.State;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(11, 5, stringBuilder2);
			handler.AppendLiteral("- ");
			handler.AppendFormatted(state.Name);
			handler.AppendLiteral(" (");
			handler.AppendFormatted(state.Width);
			handler.AppendLiteral("x");
			handler.AppendFormatted(state.Height);
			handler.AppendLiteral(" at ");
			handler.AppendFormatted(state.Left);
			handler.AppendLiteral(",");
			handler.AppendFormatted(state.Top);
			handler.AppendLiteral(")");
			stringBuilder3.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(6, 1, stringBuilder2);
			handler.AppendLiteral("  id: ");
			handler.AppendFormatted(state.Id);
			stringBuilder4.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(46, 4, stringBuilder2);
			handler.AppendLiteral("  primary=");
			handler.AppendFormatted(state.IsPrimary);
			handler.AppendLiteral(" internal=");
			handler.AppendFormatted(state.IsInternal);
			handler.AppendLiteral(" hdrSupported=");
			handler.AppendFormatted(state.HdrSupported);
			handler.AppendLiteral(" hdrEnabled=");
			handler.AppendFormatted(state.HdrEnabled);
			stringBuilder5.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(59, 6, stringBuilder2);
			handler.AppendLiteral("  mode=");
			handler.AppendFormatted(state.Mode);
			handler.AppendLiteral(" extraDim=");
			handler.AppendFormatted(state.ExtraDimPercent);
			handler.AppendLiteral("% effective=");
			handler.AppendFormatted(state.Effective);
			handler.AppendLiteral(" ");
			handler.AppendLiteral("status=\"");
			handler.AppendFormatted(state.Status);
			handler.AppendLiteral("\" gammaWritable=");
			handler.AppendFormatted(item.GammaWritable);
			handler.AppendLiteral(" ddc=");
			handler.AppendFormatted(state.DdcAvailable);
			stringBuilder6.AppendLine(ref handler);
			if (!string.IsNullOrWhiteSpace(state.Notice))
			{
				stringBuilder.AppendLine("  notice: " + state.Notice);
			}
			if (!string.IsNullOrWhiteSpace(state.Error))
			{
				stringBuilder.AppendLine("  error: " + state.Error);
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Settings JSON:");
		stringBuilder.AppendLine(JsonSerializer.Serialize(_settings, SettingsStore.JsonOptions));
		return stringBuilder.ToString();
	}

	public void Dispose()
	{
		FinalizeStaticSession();
		_panelCareTracker.Save();
		PanicRestore();
		_hotkeys.Dispose();
		_overlays.Dispose();
	}

	private void EnumerateAndMerge()
	{
		IReadOnlyList<DisplayDescriptor> readOnlyList;
		try
		{
			readOnlyList = _enumerator.Enumerate();
		}
		catch (Exception exception)
		{
			AppLog.Error("Display enumeration failed", exception);
			throw;
		}
		HashSet<string> present = readOnlyList.Select((DisplayDescriptor item) => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
		foreach (DisplayRuntime item in _runtime.Values.Where((DisplayRuntime item) => !present.Contains(item.Descriptor.Id)).ToList())
		{
			CancelHardwareTimer(item);
			if (!RestoreMechanism(item))
			{
				UserMessage?.Invoke(this, "The display " + item.State.Name + " was removed and its state could not be fully restored.");
			}
			_overlays.Hide(item.State.Id);
			item.Hardware?.Dispose();
			item.Hardware = null;
			_runtime.Remove(item.State.Id);
			_displays.Remove(item.State);
		}
		foreach (DisplayDescriptor item2 in readOnlyList)
		{
			DisplaySettings orCreateSetting = GetOrCreateSetting(item2);
			if (_runtime.TryGetValue(item2.Id, out DisplayRuntime value))
			{
				value.Descriptor = item2;
				DisplayState state = value.State;
				state.Name = item2.Name;
				state.IsPrimary = item2.IsPrimary;
				state.Left = item2.Left;
				state.Top = item2.Top;
				state.Width = item2.Width;
				state.Height = item2.Height;
				state.IsInternal = item2.IsInternal;
				state.HdrSupported = item2.HdrSupported;
				state.HdrEnabled = item2.HdrEnabled;
			}
			else
			{
				DisplayState displayState = new DisplayState
				{
					Id = item2.Id,
					Name = item2.Name,
					IsPrimary = item2.IsPrimary,
					Left = item2.Left,
					Top = item2.Top,
					Width = item2.Width,
					Height = item2.Height,
					IsInternal = item2.IsInternal,
					HdrSupported = item2.HdrSupported,
					HdrEnabled = item2.HdrEnabled,
					Enabled = orCreateSetting.Enabled,
					Mode = orCreateSetting.Mode,
					ExtraDimPercent = orCreateSetting.ExtraDimPercent
				};
				DisplayRuntime value2 = new DisplayRuntime(item2, displayState);
				_runtime[item2.Id] = value2;
				_displays.Add(displayState);
			}
		}
		_displays.Sort((DisplayState a, DisplayState b) =>
		{
			int num = a.Left.CompareTo(b.Left);
			return (num == 0) ? a.Top.CompareTo(b.Top) : num;
		});
	}

	private DisplaySettings GetOrCreateSetting(DisplayDescriptor descriptor)
	{
		DisplaySettings displaySettings = _settings.Displays.FirstOrDefault((DisplaySettings item) => string.Equals(item.Id, descriptor.Id, StringComparison.OrdinalIgnoreCase));
		if (displaySettings != null)
		{
			displaySettings.Name = descriptor.Name;
			return displaySettings;
		}
		displaySettings = new DisplaySettings
		{
			Id = descriptor.Id,
			Name = descriptor.Name
		};
		_settings.Displays.Add(displaySettings);
		return displaySettings;
	}

	private void UpdateSetting(DisplayRuntime rt)
	{
		DisplaySettings orCreateSetting = GetOrCreateSetting(rt.Descriptor);
		orCreateSetting.Enabled = rt.State.Enabled;
		orCreateSetting.Mode = rt.State.Mode;
		orCreateSetting.ExtraDimPercent = rt.State.ExtraDimPercent;
	}

	private void SyncSettingsFromStates()
	{
		foreach (DisplayRuntime value in _runtime.Values)
		{
			UpdateSetting(value);
		}
	}

	private void ProbeGamma()
	{
		foreach (DisplayRuntime value in _runtime.Values)
		{
			bool flag = _gamma.TryProbe(value.Descriptor.GdiDeviceName, out ushort[] originalRamp, out bool writable, out string error);
			if (originalRamp.Length == 768)
			{
				value.OriginalRamp = originalRamp;
			}
			value.GammaWritable = flag & writable;
			if (!value.GammaWritable)
			{
				AppLog.Info("Gamma is not writable on " + value.State.Name + ": " + (error ?? "write probe failed"));
			}
		}
	}

	private void StartCapabilityProbe()
	{
		_capabilityCts?.Cancel();
		_capabilityCts = new CancellationTokenSource();
		CancellationToken token = _capabilityCts.Token;
		List<(string Id, nint HMonitor)> targets = (from item in _runtime.Values
			where !item.State.DdcAvailable.HasValue
			select (Id: item.State.Id, HMonitor: item.Descriptor.HMonitor)).ToList();
		if (targets.Count == 0)
		{
			return;
		}
		Task.Run(() =>
		{
			foreach (var item in targets)
			{
				var (id, hMonitor) = item;
				if (token.IsCancellationRequested)
				{
					break;
				}
				bool available = DdcChannel.TryOpen(hMonitor, out DdcChannel channel, out string _);
				channel?.Dispose();
				if (token.IsCancellationRequested)
				{
					break;
				}
				Application current = Application.Current;
				if (current != null)
				{
					((DispatcherObject)current).Dispatcher.BeginInvoke((Delegate)(Action)(() =>
					{
						if (_runtime.TryGetValue(id, out DisplayRuntime value) && !value.State.DdcAvailable.HasValue)
						{
							value.State.DdcAvailable = available;
						}
					}), Array.Empty<object>());
				}
			}
		}, token);
	}

	private bool IsTimedPauseActive(out DateTime? until)
	{
		until = _pauseUntil;
		return _timedPauseActive;
	}

	private void UpdateMonitorState()
	{
		if (_shutdown)
		{
			return;
		}
		bool flag = false;
		UpdateProcessProfile();
		UpdateStaticSession();
		_panelCareTracker.AddActiveSeconds(_displays, 5.0, !_systemSuspended && ReadIdleSeconds() < 300);
		_monitorTick++;
		if (_timedPauseActive && _pauseUntil.HasValue && DateTime.UtcNow >= _pauseUntil.Value)
		{
			_timedPauseActive = false;
			_pauseUntil = null;
			flag = true;
		}
		if (_settings.IdleDim.Enabled)
		{
			bool flag2 = ReadIdleSeconds() >= (long)_settings.IdleDim.IdleMinutes * 60L;
			if (flag2 != _idleDimActive)
			{
				_idleDimActive = flag2;
				flag = true;
			}
		}
		else if (_idleDimActive)
		{
			_idleDimActive = false;
			flag = true;
		}
		if (_settings.FullscreenDimPauseEnabled)
		{
			bool flag3 = IsForegroundFullscreenOrMaximized();
			if (flag3 != _fullscreenPauseActive)
			{
				_fullscreenPauseActive = flag3;
				flag = true;
			}
		}
		else if (_fullscreenPauseActive)
		{
			_fullscreenPauseActive = false;
			flag = true;
		}
		CaptureAwarePauseSettings captureAwarePause = _settings.CaptureAwarePause;
		if (captureAwarePause != null && captureAwarePause.Enabled)
		{
			bool flag4 = IsCaptureRelatedForegroundProcess();
			if (flag4 != _capturePauseActive)
			{
				_capturePauseActive = flag4;
				flag = true;
			}
		}
		else if (_capturePauseActive)
		{
			_capturePauseActive = false;
			flag = true;
		}
		bool flag5 = _settings.Schedule.Enabled && IsScheduleActive();
		if (flag5 != _scheduleActive)
		{
			_scheduleActive = flag5;
			flag = true;
		}
		if (!_isScreensaverActive && _settings.Screensaver.Enabled && _startScreensaverAction != null && ReadIdleSeconds() >= (long)_settings.Screensaver.IdleMinutes * 60L && _runtime.Values.Any((DisplayRuntime rt) => rt.State.Enabled && rt.State.Mode == DisplayMode.Overlay && (!_settings.Screensaver.DisplayIds.Any() || _settings.Screensaver.DisplayIds.Contains(rt.State.Id, StringComparer.OrdinalIgnoreCase))))
		{
			StartScreensaver();
		}
		if (!_isScreensaverActive && _settings.StaticCare.Enabled && _startStaticCareAction != null && ReadIdleSeconds() >= (long)_settings.StaticCare.IdleMinutes * 60L)
		{
			_startStaticCareAction();
		}
		if (_settings.StaticCare.RegionEnabled && !_isScreensaverActive && !_isRefreshActive && !_systemSuspended && ReadIdleSeconds() < 120)
		{
			_staticRegionAction?.Invoke();
		}
		if (_settings.PanelCare.RefreshEnabled && !_isRefreshActive && !_isScreensaverActive && !_systemSuspended && TimeSpan.TryParseExact(_settings.PanelCare.RefreshTime, "hh\\:mm", null, out var result) && DateTime.Now.TimeOfDay >= result && !string.Equals(_panelCareTracker.State.LastRefreshDate, DateTime.Now.ToString("yyyy-MM-dd"), StringComparison.Ordinal) && ReadIdleSeconds() >= 60)
		{
			StartRefresh();
		}
		if (_monitorTick % 12 == 0)
		{
			_panelCareTracker.Save();
		}
		if (flag)
		{
			ApplyAll(immediate: true);
		}
	}

	private int GetEffectiveExtraDimPercent(DisplayState state)
	{
		if (state.IsBlackedOut || _isScreensaverActive || _isRefreshActive)
		{
			return 0;
		}
		ProcessProfile? activeProfile = _activeProfile;
		if (activeProfile != null && activeProfile.Action == ProcessProfileAction.ForceLevel)
		{
			return Math.Clamp(_activeProfile.LevelPercent, 0, 100);
		}
		int num = Math.Max(0, state.ExtraDimPercent);
		if (_scheduleActive && _settings.Schedule.Enabled)
		{
			num = Math.Max(num, Math.Clamp(_settings.Schedule.LevelPercent, 0, 100));
		}
		if (_settings.IdleDim.Enabled && _idleDimActive)
		{
			num = Math.Max(num, Math.Clamp(_settings.IdleDim.ExtraDimPercent, 0, 100));
		}
		return Math.Clamp(num, 0, 100);
	}

	private int GetScheduleTargetLevel()
	{
		ScheduleSettings schedule = _settings.Schedule;
		if (!schedule.Enabled)
		{
			return 0;
		}
		DateTime now = DateTime.Now;
		double num = Math.Clamp(schedule.LevelPercent, 0.0, 100.0);
		double num2 = Math.Max(1, schedule.TransitionMinutes);
		if (string.Equals(schedule.Mode, "sunset", StringComparison.OrdinalIgnoreCase))
		{
			var (dateTime, dateTime2) = CalculateSunriseSunset(now.Date, schedule.Latitude, schedule.Longitude);
			if (dateTime >= dateTime2)
			{
				return 0;
			}
			if (now >= dateTime2 || now <= dateTime)
			{
				double value = ((now >= dateTime2) ? (now - dateTime2).TotalMinutes : (now - dateTime).TotalMinutes);
				return (int)Math.Round(Math.Clamp(num, 0.0, 100.0) * Math.Clamp(Math.Abs(value), 0.0, num2) / num2);
			}
			return (int)Math.Round(num);
		}
		TimeSpan? timeSpan = ParseTime(schedule.StartTime);
		TimeSpan? timeSpan2 = ParseTime(schedule.EndTime);
		if (!timeSpan.HasValue || !timeSpan2.HasValue)
		{
			return 0;
		}
		TimeSpan timeOfDay = now.TimeOfDay;
		if (!((!(timeSpan <= timeSpan2)) ? (timeOfDay >= timeSpan.Value || timeOfDay <= timeSpan2.Value) : (timeOfDay >= timeSpan.Value && timeOfDay <= timeSpan2.Value)))
		{
			return 0;
		}
		double num3 = (timeOfDay - timeSpan.Value).TotalMinutes;
		TimeSpan? timeSpan3 = timeSpan;
		TimeSpan? timeSpan4 = timeSpan2;
		if ((timeSpan3.HasValue & timeSpan4.HasValue) && timeSpan3.GetValueOrDefault() <= timeSpan4.GetValueOrDefault() && num3 < 0.0)
		{
			num3 += 1440.0;
		}
		double num4 = (timeSpan2.Value - timeOfDay).TotalMinutes;
		timeSpan4 = timeSpan;
		timeSpan3 = timeSpan2;
		if ((timeSpan4.HasValue & timeSpan3.HasValue) && timeSpan4.GetValueOrDefault() <= timeSpan3.GetValueOrDefault() && num4 < 0.0)
		{
			num4 += 1440.0;
		}
		double num5 = 1.0;
		if (num3 < num2)
		{
			num5 = Math.Clamp(num3, 0.0, num2) / num2;
		}
		else if (num4 < num2)
		{
			num5 = Math.Clamp(num4, 0.0, num2) / num2;
		}
		return (int)Math.Round(num * num5);
	}

	private static (DateTime sunrise, DateTime sunset) CalculateSunriseSunset(DateTime date, double latitude, double longitude)
	{
		int dayOfYear = date.DayOfYear;
		double num = Math.PI / 180.0;
		double num2 = Math.PI * 2.0 / 365.0 * ((double)(dayOfYear - 1) + 0.5);
		double num3 = (0.006918 - 0.399912 * Math.Cos(num2) + 0.070257 * Math.Sin(num2) - 0.006758 * Math.Cos(2.0 * num2) + 0.000907 * Math.Sin(2.0 * num2) - 0.002697 * Math.Cos(3.0 * num2) + 0.00148 * Math.Sin(3.0 * num2)) * num;
		double value = 720.0 - 4.0 * longitude - 180.0 / Math.PI * Math.Acos(Math.Clamp((0.0 - Math.Sin(90.833 * num) - Math.Sin(latitude * num) * Math.Sin(num3)) / (Math.Cos(latitude * num) * Math.Cos(num3)), -1.0, 1.0)) * 4.0;
		double value2 = 720.0 - 4.0 * longitude + 180.0 / Math.PI * Math.Acos(Math.Clamp((0.0 - Math.Sin(90.833 * num) - Math.Sin(latitude * num) * Math.Sin(num3)) / (Math.Cos(latitude * num) * Math.Cos(num3)), -1.0, 1.0)) * 4.0;
		try
		{
			return (sunrise: DateTime.SpecifyKind(date.Date, DateTimeKind.Utc).AddMinutes(value).ToLocalTime(), sunset: DateTime.SpecifyKind(date.Date, DateTimeKind.Utc).AddMinutes(value2).ToLocalTime());
		}
		catch
		{
			return (sunrise: date.AddHours(6.0), sunset: date.AddHours(18.0));
		}
	}

	private bool IsScheduleActive()
	{
		if (!_settings.Schedule.Enabled)
		{
			return false;
		}
		TimeSpan? timeSpan = ParseTime(_settings.Schedule.StartTime);
		TimeSpan? timeSpan2 = ParseTime(_settings.Schedule.EndTime);
		if (!timeSpan.HasValue || !timeSpan2.HasValue)
		{
			return false;
		}
		TimeSpan timeOfDay = DateTime.Now.TimeOfDay;
		if (timeSpan <= timeSpan2)
		{
			if (timeOfDay >= timeSpan.Value)
			{
				return timeOfDay <= timeSpan2.Value;
			}
			return false;
		}
		if (!(timeOfDay >= timeSpan.Value))
		{
			return timeOfDay <= timeSpan2.Value;
		}
		return true;
	}

	private static TimeSpan? ParseTime(string? value)
	{
		if (TimeSpan.TryParseExact(value, "hh\\:mm", null, out var result))
		{
			return result;
		}
		return null;
	}

	private static long ReadIdleSeconds()
	{
		LASTINPUTINFO plii = new LASTINPUTINFO
		{
			cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>()
		};
		if (!GetLastInputInfo(ref plii))
		{
			return 0L;
		}
		return (Environment.TickCount64 - plii.dwTime) / 1000;
	}

	private static bool IsForegroundFullscreenOrMaximized()
	{
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == IntPtr.Zero || !GetWindowRect(foregroundWindow, out var lpRect))
		{
			return false;
		}
		int num = lpRect.Right - lpRect.Left;
		int num2 = lpRect.Bottom - lpRect.Top;
		if (num <= 0 || num2 <= 0)
		{
			return false;
		}
		foreach (DisplayDescriptor item in new DisplayEnumerator().Enumerate())
		{
			if (lpRect.Left == item.Left && lpRect.Top == item.Top && num == item.Width && num2 == item.Height)
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsCaptureRelatedForegroundProcess()
	{
		try
		{
			nint foregroundWindow = GetForegroundWindow();
			if (foregroundWindow == IntPtr.Zero)
			{
				return false;
			}
			GetWindowThreadProcessId(foregroundWindow, out var lpdwProcessId);
			if (lpdwProcessId == 0)
			{
				return false;
			}
			using Process process = Process.GetProcessById((int)lpdwProcessId);
			string name = process.ProcessName.ToLowerInvariant();
			if (new string[12]
			{
				"obs", "obs64", "camtasia", "snippingtool", "SnipAndSketch", "zoom", "teams", "discord", "screensketch", "screenrec",
				"bandicam", "fraps"
			}.Any((string item) => name.Equals(item, StringComparison.OrdinalIgnoreCase)))
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	[DllImport("user32.dll")]
	private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetWindowRect(nint hwnd, out RECT lpRect);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint GetWindowThreadProcessId(nint hwnd, out uint lpdwProcessId);

	private string? GetDisplayIdForWindow(nint hwnd)
	{
		if (!GetWindowRect(hwnd, out var lpRect))
		{
			return null;
		}
		int x = lpRect.Left + (lpRect.Right - lpRect.Left) / 2;
		int y = lpRect.Top + (lpRect.Bottom - lpRect.Top) / 2;
		foreach (DisplayRuntime value in _runtime.Values)
		{
			if (value.Descriptor.Bounds.Contains(x, y))
			{
				return value.State.Id;
			}
		}
		return null;
	}

	private void UpdateProcessProfile()
	{
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == IntPtr.Zero)
		{
			return;
		}
		GetWindowThreadProcessId(foregroundWindow, out var lpdwProcessId);
		if (lpdwProcessId == 0)
		{
			return;
		}
		try
		{
			using Process process = Process.GetProcessById((int)lpdwProcessId);
			string name = process.ProcessName;
			string displayIdForWindow = GetDisplayIdForWindow(foregroundWindow);
			bool flag = !string.Equals(_profileProcess, name, StringComparison.OrdinalIgnoreCase);
			bool flag2 = !string.Equals(_activeProfileDisplayId, displayIdForWindow, StringComparison.OrdinalIgnoreCase);
			if (flag | flag2)
			{
				_profileProcess = name;
				_activeProfileDisplayId = displayIdForWindow;
				_activeProfile = _profiles.FirstOrDefault((ProcessProfile profile) => string.Equals(profile.ProcessName, name, StringComparison.OrdinalIgnoreCase));
				if (_activeProfile != null)
				{
					SaveSoon();
					ApplyAll(immediate: true);
				}
				else if (_profileProcess != null)
				{
					ApplyAll(immediate: true);
				}
				NotifyStateChanged();
			}
		}
		catch
		{
		}
	}

	private void UpdateStaticSession()
	{
		if (_systemSuspended)
		{
			FinalizeStaticSession();
			return;
		}
		int num = (int)ReadIdleSeconds();
		nint foregroundWindow = GetForegroundWindow();
		string text = "desktop";
		string displayId = null;
		if (foregroundWindow != IntPtr.Zero)
		{
			GetWindowThreadProcessId(foregroundWindow, out var lpdwProcessId);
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
			displayId = GetDisplayIdForWindow(foregroundWindow);
		}
		bool flag = num < 120;
		DateTime utcNow = DateTime.UtcNow;
		if (!flag)
		{
			FinalizeStaticSession();
			_staticSessionProcess = null;
			_staticSessionDisplayId = null;
			_staticSessionReminderSent = false;
		}
		else if (_staticSessionProcess == null || !string.Equals(_staticSessionProcess, text, StringComparison.OrdinalIgnoreCase) || !string.Equals(_staticSessionDisplayId, displayId, StringComparison.OrdinalIgnoreCase))
		{
			FinalizeStaticSession();
			_staticSessionProcess = text;
			_staticSessionDisplayId = displayId;
			_staticSessionStarted = utcNow;
			_staticSessionReminderSent = false;
		}
		else
		{
			if (_staticSessionReminderSent)
			{
				return;
			}
			double totalSeconds = (utcNow - _staticSessionStarted).TotalSeconds;
			int num2 = _settings.PanelCare.StaticSessionReminderMinutes * 60;
			if (_settings.PanelCare.StaticSessionReminderEnabled && !(totalSeconds < (double)num2) && !IsForegroundFullscreenOrMaximized())
			{
				DisplayState displayState = _displays.FirstOrDefault((DisplayState item) => string.Equals(item.Id, displayId, StringComparison.OrdinalIgnoreCase));
				string e = ((displayState == null) ? $"{text} has been on screen for about {_settings.PanelCare.StaticSessionReminderMinutes} minutes. Consider a short break or blackout." : $"{text} has occupied {displayState.Name} for about {_settings.PanelCare.StaticSessionReminderMinutes} minutes. Consider a short break or blackout.");
				_staticSessionReminderSent = true;
				CareReminder?.Invoke(this, e);
			}
		}
	}

	private void FinalizeStaticSession()
	{
		if (_staticSessionProcess != null)
		{
			double totalSeconds = (DateTime.UtcNow - _staticSessionStarted).TotalSeconds;
			if (totalSeconds >= 30.0)
			{
				_panelCareTracker.RecordStaticSession(totalSeconds);
			}
			_staticSessionProcess = null;
		}
	}

	private void ApplyAll(bool immediate)
	{
		foreach (DisplayRuntime value in _runtime.Values)
		{
			ApplyDisplay(value, immediate);
		}
		NotifyStateChanged();
	}

	private void ApplyDisplay(DisplayRuntime rt, bool immediate)
	{
		DisplayState state = rt.State;
		state.Notice = null;
		int num;
		if (!_userPaused && !_systemSuspended && !_timedPauseActive && !_fullscreenPauseActive && !_capturePauseActive)
		{
			ProcessProfile? activeProfile = _activeProfile;
			num = ((activeProfile != null && activeProfile.Action == ProcessProfileAction.Suspend && (_activeProfile.ApplyToAllDisplays || string.Equals(_activeProfileDisplayId, state.Id, StringComparison.OrdinalIgnoreCase))) ? 1 : 0);
		}
		else
		{
			num = 1;
		}
		bool flag = (byte)num != 0;
		ProcessProfile? activeProfile2 = _activeProfile;
		state.IsBlackedOut = activeProfile2 != null && activeProfile2.Action == ProcessProfileAction.Blackout && (_activeProfile.ApplyToAllDisplays || string.Equals(_activeProfileDisplayId, state.Id, StringComparison.OrdinalIgnoreCase));
		state.IsPaused = flag;
		if (_isScreensaverActive)
		{
			RestoreMechanism(rt);
			state.Notice = null;
			state.Effective = EffectiveMechanism.None;
			state.Status = "Screensaver active";
			state.Error = null;
			return;
		}
		if (state.IsBlackedOut)
		{
			RestoreMechanism(rt);
			state.Notice = null;
			state.Effective = EffectiveMechanism.Blackout;
			state.Status = "Blacked out";
			state.Error = null;
			return;
		}
		if (flag)
		{
			bool flag2 = RestoreMechanism(rt);
			state.Notice = null;
			if (flag2)
			{
				state.Effective = EffectiveMechanism.Paused;
				string status;
				if (!_userPaused)
				{
					if (!_timedPauseActive)
					{
						if (!_fullscreenPauseActive)
						{
							if (!_capturePauseActive)
							{
								ProcessProfile? activeProfile3 = _activeProfile;
								status = ((activeProfile3 != null && activeProfile3.Action == ProcessProfileAction.Suspend) ? "Paused - profile" : "Suspended");
							}
							else
							{
								status = "Suspended - capture";
							}
						}
						else
						{
							status = "Suspended - fullscreen";
						}
					}
					else
					{
						status = "Paused - timed";
					}
				}
				else
				{
					status = "Paused";
				}
				state.Status = status;
				state.Error = null;
			}
			else
			{
				state.Effective = EffectiveMechanism.Error;
				state.Status = "Could not restore";
				state.Error = rt.RestoreError;
			}
			return;
		}
		if (!state.Enabled || state.Mode == DisplayMode.Off)
		{
			bool flag3 = RestoreMechanism(rt);
			state.Notice = null;
			state.Effective = ((!flag3) ? EffectiveMechanism.Error : EffectiveMechanism.None);
			state.Status = ((!state.Enabled) ? "Disabled" : "Off");
			state.Error = (flag3 ? null : rt.RestoreError);
			return;
		}
		int effectiveExtraDimPercent = GetEffectiveExtraDimPercent(state);
		if (effectiveExtraDimPercent <= 0)
		{
			bool flag4 = RestoreMechanism(rt);
			state.Notice = null;
			state.Effective = ((!flag4) ? EffectiveMechanism.Error : EffectiveMechanism.None);
			state.Status = "0% - display untouched";
			state.Error = (flag4 ? null : rt.RestoreError);
			return;
		}
		if (state.HdrEnabled)
		{
			bool flag5 = RestoreMechanism(rt);
			state.Notice = null;
			state.Effective = EffectiveMechanism.HdrSuspended;
			state.Status = "HDR active - dimming suspended";
			state.Error = (flag5 ? null : rt.RestoreError);
			return;
		}
		DisplayMode displayMode;
		if (state.Mode != DisplayMode.Auto)
		{
			displayMode = state.Mode;
		}
		else
		{
			displayMode = (rt.GammaWritable ? DisplayMode.Gamma : DisplayMode.Overlay);
		}
		string text = null;
		bool flag6 = false;
		if (displayMode == DisplayMode.Hardware)
		{
			if (TryApplyHardware(rt, effectiveExtraDimPercent, immediate, out string error))
			{
				Finish(rt, EffectiveMechanism.Hardware, effectiveExtraDimPercent, text);
				return;
			}
			text = Append(text, "Hardware unavailable - using Gamma. " + error);
			displayMode = DisplayMode.Gamma;
		}
		if (displayMode == DisplayMode.Gamma)
		{
			flag6 = true;
			if (TryApplyGamma(rt, effectiveExtraDimPercent, out string error2))
			{
				Finish(rt, EffectiveMechanism.Gamma, effectiveExtraDimPercent, text);
				return;
			}
			text = Append(text, "Gamma unavailable - using Overlay. " + error2);
			displayMode = DisplayMode.Overlay;
		}
		if (displayMode != DisplayMode.Overlay)
		{
			return;
		}
		if (TryApplyOverlay(rt, effectiveExtraDimPercent, out string error3))
		{
			Finish(rt, EffectiveMechanism.Overlay, effectiveExtraDimPercent, text);
			return;
		}
		text = Append(text, "Overlay unavailable - using Gamma. " + error3);
		if (!flag6 && TryApplyGamma(rt, effectiveExtraDimPercent, out string _))
		{
			Finish(rt, EffectiveMechanism.Gamma, effectiveExtraDimPercent, text);
			return;
		}
		RestoreMechanism(rt);
		state.Effective = EffectiveMechanism.Error;
		state.Status = "Dimming unavailable";
		state.Error = text;
		state.Notice = null;
	}

	private void Finish(DisplayRuntime rt, EffectiveMechanism mechanism, int percent, string? notice)
	{
		DisplayState state = rt.State;
		state.Effective = mechanism;
		if (!string.IsNullOrWhiteSpace(notice))
		{
			state.Notice = notice.Trim();
		}
		else if (mechanism == EffectiveMechanism.Gamma && percent >= 95)
		{
			state.Notice = "High dimming can crush shadow detail.";
		}
		else
		{
			state.Notice = null;
		}
		state.Error = null;
		DisplayState displayState = state;
		displayState.Status = mechanism switch
		{
			EffectiveMechanism.Gamma => $"{percent}% via Gamma", 
			EffectiveMechanism.Overlay => $"{percent}% via Overlay", 
			EffectiveMechanism.Hardware => $"{percent}% via {rt.Hardware?.Kind ?? "Hardware"}", 
			_ => DimmingPolicy.Describe(mechanism), 
		};
	}

	private bool IsHardwareApplied(DisplayRuntime rt)
	{
		if (rt.State.Mode == DisplayMode.Hardware && rt.HardwareApplied && rt.Hardware != null && !rt.State.HdrEnabled && rt.State.Enabled && !_userPaused)
		{
			return !_systemSuspended;
		}
		return false;
	}

	private bool PrepareMechanism(DisplayRuntime rt, EffectiveMechanism target)
	{
		if (rt.AppliedMechanism == target)
		{
			return true;
		}
		if (rt.AppliedMechanism == EffectiveMechanism.None && rt.Hardware == null && !rt.HardwareApplied && !rt.GammaApplied && !rt.OverlayApplied)
		{
			return true;
		}
		return RestoreMechanism(rt);
	}

	private bool TryApplyGamma(DisplayRuntime rt, int percent, out string? error)
	{
		error = null;
		if (!PrepareMechanism(rt, EffectiveMechanism.Gamma))
		{
			error = rt.RestoreError ?? "The previous dimming mechanism could not be restored.";
			return false;
		}
		if (rt.OriginalRamp == null)
		{
			if (!_gamma.TryRead(rt.Descriptor.GdiDeviceName, out ushort[] ramp, out string error2))
			{
				rt.GammaWritable = false;
				error = error2;
				return false;
			}
			rt.OriginalRamp = ramp;
		}
		if (!rt.GammaApplied)
		{
			_recovery.RegisterGamma(rt.State.Id, rt.Descriptor.GdiDeviceName, rt.OriginalRamp);
			if (!_recovery.Save())
			{
				error = "The recovery file could not be written, so gamma dimming was not applied.";
				return false;
			}
		}
		int colorTemperatureK = 6500;
		if (_settings.Schedule.Enabled && _settings.Schedule.WarmthEnabled && GetScheduleTargetLevel() > 0)
		{
			colorTemperatureK = _settings.Schedule.WarmthK;
		}
		if (!_gamma.TryApply(rt.Descriptor.GdiDeviceName, rt.OriginalRamp, percent, colorTemperatureK, out string error3))
		{
			rt.GammaWritable = false;
			error = error3;
			if (_gamma.TryRestore(rt.Descriptor.GdiDeviceName, rt.OriginalRamp, out string _))
			{
				rt.GammaApplied = false;
				rt.AppliedMechanism = EffectiveMechanism.None;
				rt.AppliedPercent = 0;
				_recovery.RemoveGamma(rt.State.Id);
				_recovery.Save();
			}
			else
			{
				rt.GammaApplied = true;
			}
			return false;
		}
		rt.GammaWritable = true;
		rt.GammaApplied = true;
		rt.AppliedMechanism = EffectiveMechanism.Gamma;
		rt.AppliedPercent = percent;
		return true;
	}

	private bool TryApplyOverlay(DisplayRuntime rt, int percent, out string? error)
	{
		error = null;
		if (!PrepareMechanism(rt, EffectiveMechanism.Overlay))
		{
			error = rt.RestoreError ?? "The previous dimming mechanism could not be restored.";
			return false;
		}
		byte alpha = DimmingPolicy.OverlayAlpha(percent);
		if (!_overlays.ShowOrUpdate(rt.State.Id, rt.State.Bounds, alpha, out string error2))
		{
			error = error2;
			return false;
		}
		rt.OverlayApplied = true;
		rt.AppliedMechanism = EffectiveMechanism.Overlay;
		rt.AppliedPercent = percent;
		return true;
	}

	private bool TryApplyHardware(DisplayRuntime rt, int percent, bool immediate, out string? error)
	{
		error = null;
		if (!PrepareMechanism(rt, EffectiveMechanism.Hardware))
		{
			error = rt.RestoreError ?? "The previous dimming mechanism could not be restored.";
			return false;
		}
		if (rt.Hardware == null)
		{
			if (!HardwareBrightnessChannel.TryOpen(rt.Descriptor, out HardwareBrightnessChannel channel, out string error2))
			{
				error = error2;
				return false;
			}
			rt.Hardware = channel;
			if (channel != null && channel.Kind == "DDC/CI")
			{
				DisplayState state = rt.State;
				bool? ddcAvailable = state.DdcAvailable;
				bool valueOrDefault = ddcAvailable == true;
				if (!ddcAvailable.HasValue)
				{
					valueOrDefault = true;
					bool? ddcAvailable2 = valueOrDefault;
					state.DdcAvailable = ddcAvailable2;
				}
			}
		}
		HardwareBrightnessChannel hardware = rt.Hardware;
		if (hardware == null)
		{
			error = "Hardware brightness is not available for this display.";
			return false;
		}
		uint num = DimmingPolicy.HardwareTarget(hardware.Baseline, hardware.Minimum, hardware.Maximum, percent);
		if (!immediate && rt.HardwareApplied)
		{
			rt.PendingPercent = percent;
			ScheduleHardware(rt);
			return true;
		}
		if (rt.HardwareApplied && num == hardware.LastWritten)
		{
			return true;
		}
		_recovery.RegisterHardware(rt.State.Id, rt.Descriptor.GdiDeviceName, hardware.Baseline, num);
		if (!_recovery.Save())
		{
			error = "The recovery file could not be written, so hardware dimming was not applied.";
			AbandonHardware(rt, hardware);
			return false;
		}
		if (!hardware.TrySet(num, out string error3))
		{
			AbandonHardware(rt, hardware);
			error = error3;
			return false;
		}
		rt.HardwareApplied = true;
		rt.AppliedMechanism = EffectiveMechanism.Hardware;
		rt.AppliedPercent = percent;
		return true;
	}

	private void AbandonHardware(DisplayRuntime rt, HardwareBrightnessChannel hardware)
	{
		if (hardware.TryRestore(out string restoreError))
		{
			_recovery.RemoveHardware(rt.State.Id);
			hardware.Dispose();
			rt.Hardware = null;
			rt.HardwareApplied = false;
			rt.AppliedMechanism = EffectiveMechanism.None;
			rt.AppliedPercent = 0;
			rt.RestoreError = null;
		}
		else
		{
			rt.Hardware = hardware;
			rt.HardwareApplied = true;
			rt.RestoreError = string.IsNullOrWhiteSpace(restoreError) ? "The display brightness could not be restored." : restoreError;
		}
		_recovery.Save();
	}

	private bool RestoreMechanism(DisplayRuntime rt)
	{
		CancelHardwareTimer(rt);
		bool flag = true;
		if (rt.OverlayApplied)
		{
			_overlays.Hide(rt.State.Id);
			rt.OverlayApplied = false;
		}
		if (rt.GammaApplied)
		{
			string error;
			if (rt.OriginalRamp == null)
			{
				flag = false;
				rt.RestoreError = "The original gamma ramp is missing.";
			}
			else if (_gamma.TryRestore(rt.Descriptor.GdiDeviceName, rt.OriginalRamp, out error))
			{
				rt.GammaApplied = false;
				_recovery.RemoveGamma(rt.State.Id);
			}
			else
			{
				flag = false;
				rt.RestoreError = "Gamma restore failed: " + error;
			}
		}
		if (rt.Hardware != null)
		{
			if (rt.HardwareApplied)
			{
				if (rt.Hardware.TryRestore(out string message))
				{
					rt.HardwareApplied = false;
					if (!string.IsNullOrWhiteSpace(message))
					{
						AppLog.Info(rt.State.Name + ": " + message);
					}
				}
				else
				{
					flag = false;
					rt.RestoreError = message;
				}
			}
			if (!rt.HardwareApplied)
			{
				rt.Hardware.Dispose();
				rt.Hardware = null;
				_recovery.RemoveHardware(rt.State.Id);
			}
		}
		else
		{
			_recovery.RemoveHardware(rt.State.Id);
		}
		if (flag)
		{
			rt.RestoreError = null;
			rt.AppliedMechanism = EffectiveMechanism.None;
			rt.AppliedPercent = 0;
		}
		if (!_recovery.Save())
		{
			flag = false;
			rt.RestoreError = "The recovery file could not be updated.";
		}
		return flag;
	}

	private void ScheduleHardware(DisplayRuntime rt)
	{
		if (rt.HardwareTimer == null)
		{
			DispatcherTimer val = (rt.HardwareTimer = CreateHardwareTimer(rt));
		}
		rt.HardwareTimer.Stop();
		rt.HardwareTimer.Start();
	}

	private DispatcherTimer CreateHardwareTimer(DisplayRuntime rt)
	{
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Expected Obj, but got Unknown
		DispatcherTimer timer = new DispatcherTimer((DispatcherPriority)4)
		{
			Interval = TimeSpan.FromMilliseconds(220L)
		};
		timer.Tick += (object? _, EventArgs _) =>
		{
			timer.Stop();
			if (_runtime.ContainsKey(rt.State.Id))
			{
				ApplyDisplay(rt, immediate: true);
				NotifyStateChanged();
			}
		};
		return timer;
	}

	private static void CancelHardwareTimer(DisplayRuntime rt)
	{
		DispatcherTimer? hardwareTimer = rt.HardwareTimer;
		if (hardwareTimer != null)
		{
			hardwareTimer.Stop();
		}
	}

	private void ConfirmPendingHardware(DisplayRuntime rt)
	{
		if (rt.HardwareTimer != null)
		{
			rt.HardwareTimer.Stop();
		}
		ApplyDisplay(rt, immediate: true);
	}

	private void OnHotkeyAction(object? sender, HotkeyAction action)
	{
		if (_initialized && !_shutdown)
		{
			switch (action)
			{
			case HotkeyAction.DimDown:
				AdjustUnderCursor(-5);
				break;
			case HotkeyAction.DimUp:
				AdjustUnderCursor(5);
				break;
			case HotkeyAction.Toggle:
				ToggleDimming();
				break;
			case HotkeyAction.Reset:
				ResetAllDimming();
				OsdRequested?.Invoke(this, "All dimming reset");
				break;
			}
		}
	}

	private void AdjustUnderCursor(int delta)
	{
		DisplayState displayState = null;
		if (TryGetCursorPosition(out var x, out var y))
		{
			displayState = _displays.FirstOrDefault((DisplayState state) => state.Bounds.Contains(x, y));
		}
		if (displayState == null)
		{
			displayState = _displays.FirstOrDefault((DisplayState state) => state.IsPrimary) ?? _displays.FirstOrDefault();
		}
		if (displayState != null)
		{
			int num = DimmingPolicy.ClampPercent(displayState.ExtraDimPercent + delta);
			SetExtraDim(displayState.Id, num);
			string value = (displayState.HdrEnabled ? " (HDR suspended)" : string.Empty);
			OsdRequested?.Invoke(this, $"{displayState.Name}{Environment.NewLine}{num}% - {DimmingPolicy.Describe(displayState.Effective)}{value}");
		}
	}

	private void ToggleDimming()
	{
		if (_userPaused)
		{
			SetPaused(paused: false);
			OsdRequested?.Invoke(this, "Dimming resumed");
			return;
		}
		if (_displays.Any((DisplayState state) => state.ExtraDimPercent > 0))
		{
			_toggleMemory.Clear();
			foreach (DisplayState display in _displays)
			{
				if (display.ExtraDimPercent > 0)
				{
					_toggleMemory[display.Id] = display.ExtraDimPercent;
				}
				SetExtraDim(display.Id, 0);
			}
			OsdRequested?.Invoke(this, "Dimming off");
			return;
		}
		if (_toggleMemory.Count == 0)
		{
			SetAllExtraDim(50);
			OsdRequested?.Invoke(this, "Dimming on at 50%");
			return;
		}
		foreach (var (displayId, percent) in _toggleMemory)
		{
			SetExtraDim(displayId, percent);
		}
		_toggleMemory.Clear();
		OsdRequested?.Invoke(this, "Dimming restored");
	}

	private void OnHdrTimerTick(object? sender, EventArgs e)
	{
		if (_shutdown)
		{
			return;
		}
		try
		{
			IReadOnlyDictionary<string, (bool, bool)> readOnlyDictionary = _enumerator.QueryHdr();
			bool flag = false;
			foreach (DisplayRuntime value2 in _runtime.Values)
			{
				if (readOnlyDictionary.TryGetValue(value2.Descriptor.GdiDeviceName, out var value) && (value2.State.HdrSupported != value.Item1 || value2.State.HdrEnabled != value.Item2))
				{
					value2.Descriptor = value2.Descriptor with
					{
						HdrSupported = value.Item1,
						HdrEnabled = value.Item2
					};
					value2.State.HdrSupported = value.Item1;
					value2.State.HdrEnabled = value.Item2;
					flag = true;
				}
			}
			if (flag)
			{
				AppLog.Info("HDR state changed; reapplying dimming.");
				ApplyAll(immediate: true);
			}
			_overlays.ReassertTopmost();
		}
		catch (Exception exception)
		{
			AppLog.Error("HDR polling failed", exception);
		}
	}

	private void ReconcileStartupRegistration()
	{
		if (_settings.StartWithWindows)
		{
			if (!_startup.PointsAtCurrentExecutable() && !_startup.TrySet(enabled: true, out string error))
			{
				_settings.StartWithWindows = false;
				_warnings.Add(error ?? "The startup entry could not be created.");
			}
		}
		else if (_startup.IsEnabled())
		{
			_startup.TrySet(enabled: false, out string _);
		}
	}

	private void SaveSoon()
	{
		_saveTimer.Stop();
		_saveTimer.Start();
		SettingsChanged?.Invoke(this, EventArgs.Empty);
	}

	private void SaveNow()
	{
		SyncSettingsFromStates();
		try
		{
			_settingsStore.Save(_settings);
			_saveErrorReported = false;
		}
		catch (Exception ex)
		{
			AppLog.Error("Could not save settings", ex);
			if (!_saveErrorReported)
			{
				_saveErrorReported = true;
				UserMessage?.Invoke(this, "Settings could not be saved: " + ex.Message);
			}
		}
	}

	private void NotifyStateChanged()
	{
		StateChanged?.Invoke(this, EventArgs.Empty);
	}

	private static string? Append(string? current, string? addition)
	{
		if (string.IsNullOrWhiteSpace(addition))
		{
			return current;
		}
		if (!string.IsNullOrWhiteSpace(current))
		{
			return current + " " + addition;
		}
		return addition;
	}

	private static bool TryGetCursorPosition(out int x, out int y)
	{
		if (GetCursorPos(out var point))
		{
			x = point.X;
			y = point.Y;
			return true;
		}
		x = 0;
		y = 0;
		return false;
	}

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetCursorPos(out POINT point);
}
