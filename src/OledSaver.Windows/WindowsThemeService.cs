using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace OledSaver.Windows;

/// <summary>
/// Applies the Windows light/dark mode for the current user and notifies
/// running apps. Apps that follow the system theme update immediately;
/// others may need a restart.
/// </summary>
public static class WindowsThemeService
{
	private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

	private const string AppsUseLightTheme = "AppsUseLightTheme";

	private const string SystemUsesLightTheme = "SystemUsesLightTheme";

	private const int WmSettingChange = 0x001A;

	private const int SmtoAbortIfHung = 0x0002;

	private const int BroadcastTimeoutMs = 1000;

	/// <summary>
	/// Reads the current Windows app theme. Returns null when the value is
	/// unavailable, which usually means Windows has not written it yet.
	/// </summary>
	public static bool? ReadIsDark()
	{
		try
		{
			using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
			if (key?.GetValue(AppsUseLightTheme) is int value)
			{
				return value == 0;
			}
		}
		catch
		{
		}

		return null;
	}

	/// <summary>
	/// Writes the Windows theme values that differ and broadcasts
	/// WM_SETTINGCHANGE only when something changed. Returns false when the
	/// registry could not be updated.
	/// </summary>
	public static bool SetDark(bool dark)
	{
		bool changed = false;
		try
		{
			using RegistryKey? key = Registry.CurrentUser.CreateSubKey(PersonalizeKeyPath, writable: true);
			if (key == null)
			{
				return false;
			}

			int value = dark ? 0 : 1;
			changed |= SetValueIfDifferent(key, AppsUseLightTheme, value);
			changed |= SetValueIfDifferent(key, SystemUsesLightTheme, value);
		}
		catch
		{
			return false;
		}

		if (changed)
		{
			BroadcastThemeChange();
		}

		return true;
	}

	private static bool SetValueIfDifferent(RegistryKey key, string name, int value)
	{
		if (key.GetValue(name) is int existing && existing == value)
		{
			return false;
		}

		key.SetValue(name, value, RegistryValueKind.DWord);
		return true;
	}

	private static void BroadcastThemeChange()
	{
		try
		{
			SendMessageTimeout(
				new IntPtr(0xFFFF),
				WmSettingChange,
				IntPtr.Zero,
				"ImmersiveColorSet",
				SmtoAbortIfHung,
				BroadcastTimeoutMs,
				out _);
		}
		catch
		{
		}
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr SendMessageTimeout(
		IntPtr hWnd,
		int msg,
		IntPtr wParam,
		string lParam,
		int flags,
		int timeout,
		out IntPtr result);
}
