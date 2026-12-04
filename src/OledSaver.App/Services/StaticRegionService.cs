using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using OledSaver.Core.Models;
using OledSaver.Core.Services;
using OledSaver.Ui;

namespace OledSaver.App.Services;

internal sealed class StaticRegionService
{
	private sealed class RegionState
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;

		public string Process = string.Empty;

		public DateTime StableSince;

		public DateTime LastCare = DateTime.MinValue;
	}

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

	private readonly IOledSaverController _controller;

	private readonly List<CareOverlayWindow> _active = new List<CareOverlayWindow>();

	private readonly Dictionary<string, RegionState> _states = new Dictionary<string, RegionState>(StringComparer.OrdinalIgnoreCase);

	public StaticRegionService(IOledSaverController controller)
	{
		_controller = controller;
	}

	public void Tick()
	{
		StaticCareSettings staticCareSettings = _controller.Settings.StaticCare ?? new StaticCareSettings();
		if (!staticCareSettings.Enabled || !staticCareSettings.RegionEnabled || _controller.IsPaused || _controller.IsScreensaverActive || _controller.IsRefreshActive || (int)ReadIdleSeconds() >= 120)
		{
			return;
		}
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == IntPtr.Zero || !GetWindowRect(foregroundWindow, out var lpRect))
		{
			return;
		}
		GetWindowThreadProcessId(foregroundWindow, out var lpdwProcessId);
		if (lpdwProcessId == 0)
		{
			return;
		}
		string text = "app";
		try
		{
			using Process process = Process.GetProcessById((int)lpdwProcessId);
			text = process.ProcessName;
		}
		catch
		{
			return;
		}
		int centerX = lpRect.Left + (lpRect.Right - lpRect.Left) / 2;
		int centerY = lpRect.Top + (lpRect.Bottom - lpRect.Top) / 2;
		DisplayState displayState = _controller.Displays.FirstOrDefault((DisplayState item) => item.Bounds.Contains(centerX, centerY));
		if (displayState == null)
		{
			return;
		}
		RegionState regionState = (_states.TryGetValue(displayState.Id, out RegionState value) ? value : null);
		if (regionState == null || !string.Equals(regionState.Process, text, StringComparison.OrdinalIgnoreCase) || Math.Abs(regionState.Left - lpRect.Left) > 16 || Math.Abs(regionState.Top - lpRect.Top) > 16 || Math.Abs(regionState.Right - lpRect.Right) > 16 || Math.Abs(regionState.Bottom - lpRect.Bottom) > 16)
		{
			regionState = new RegionState
			{
				Left = lpRect.Left,
				Top = lpRect.Top,
				Right = lpRect.Right,
				Bottom = lpRect.Bottom,
				Process = text,
				StableSince = DateTime.UtcNow,
				LastCare = (regionState?.LastCare ?? DateTime.MinValue)
			};
			_states[displayState.Id] = regionState;
			return;
		}
		DateTime utcNow = DateTime.UtcNow;
		if ((utcNow - regionState.StableSince).TotalMinutes < (double)staticCareSettings.RegionIdleMinutes || (utcNow - regionState.LastCare).TotalMinutes < (double)staticCareSettings.RegionCooldownMinutes)
		{
			return;
		}
		int num = Math.Max(displayState.Bounds.Left, lpRect.Left);
		int num2 = Math.Max(displayState.Bounds.Top, lpRect.Top);
		int num3 = Math.Min(displayState.Bounds.Right, lpRect.Right);
		int num4 = Math.Min(displayState.Bounds.Bottom, lpRect.Bottom);
		int num5 = Math.Max(1, num3 - num);
		int num6 = Math.Max(1, num4 - num2);
		if (num5 >= 80 && num6 >= 80)
		{
			double opacity = Math.Clamp(staticCareSettings.RegionOpacity, 0.01, 0.3);
			CareOverlayWindow overlay = new CareOverlayWindow(num, num2, num5, num6, opacity, staticCareSettings.RegionDurationSeconds);
			_active.Add(overlay);
			overlay.Closed += (object? _, EventArgs _) =>
			{
				_active.Remove(overlay);
			};
			overlay.Show();
			regionState.LastCare = utcNow;
		}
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

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint hwnd, out RECT lpRect);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hwnd, out uint lpdwProcessId);

	[DllImport("user32.dll")]
	private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
}
