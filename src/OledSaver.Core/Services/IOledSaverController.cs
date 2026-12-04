using System;
using System.Collections.Generic;
using OledSaver.Core.Models;

namespace OledSaver.Core.Services;

public interface IOledSaverController : IDisposable
{
	AppSettings Settings { get; }

	IReadOnlyList<DisplayState> Displays { get; }

	bool IsPaused { get; }

	bool IsInitialized { get; }

	bool ShouldShowStartupPrompt { get; }

	bool IsScreensaverActive { get; }

	bool IsRefreshActive { get; }

	bool StartWithWindows { get; }

	string HotkeyStatus { get; }

	HotkeySettings Hotkeys { get; }

	string AppVersion { get; }

	string? StartupWarning { get; }

	event EventHandler? StateChanged;

	event EventHandler? SettingsChanged;

	event EventHandler<DisplayState>? IdentifyRequested;

	event EventHandler<string>? UserMessage;

	event EventHandler<string>? OsdRequested;

	event EventHandler<DisplayState>? InspectionRequested;

	event EventHandler<string>? CareReminder;

	void Initialize();

	PanelCareSummary GetCareSummary();

	void SetExtraDim(string displayId, int percent);

	void SetStaticCareSettings(StaticCareSettings settings);

	void SetPanelCareSettings(PanelCareSettings settings);

	void SetScreensaverSettings(ScreensaverSettings settings);

	void SetMode(string displayId, DisplayMode mode);

	void SetDisplayEnabled(string displayId, bool enabled);

	void SetDebugLogging(bool enabled);

	void SetDarkMode(bool enabled);

	void SetAutoThemeSettings(AutoThemeSettings settings);

	void SetBreakRemindersEnabled(bool enabled);

	void ConfigureBreakReminderAction(Action<bool>? action);

	void SetProfiles(List<ProcessProfile> profiles);

	void SetScheduleSettings(ScheduleSettings schedule);

	void SetComfortSettings(bool idleDim, bool schedule, bool fullscreenPause, bool captureAwarePause, bool ambientLight);

	void SetAllExtraDim(int percent);

	void SetPaused(bool paused);

	void ResetAllDimming();

	void Identify(string displayId);

	void PauseFor(TimeSpan duration);

	void Blackout(string displayId);

	void CancelBlackout(string displayId);

	void InspectDisplay(string displayId);

	void StartScreensaver();

	void StopScreensaver();

	void StartRefresh();

	void StopRefresh();

	void ConfigureScreensaverActions(Func<bool>? startAction, Action? stopAction);

	void ConfigureRefreshActions(Func<bool>? startAction, Action? stopAction);

	void ConfigureStaticRegionAction(Action? action);

	bool SetStartWithWindows(bool enabled, out string? error);

	void CompleteStartWithWindowsPrompt(bool enable);

	void RefreshDisplays();

	void SuspendForSystem(string reason);

	void ResumeFromSystem();

	bool ApplyHotkeys(HotkeySettings settings, out string? error);

	void PanicRestore();

	bool TryShutdown(out string? error);

	string CreateDiagnosticsReport();
}
