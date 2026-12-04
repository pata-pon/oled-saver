using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using OledSaver.Core.Hotkeys;
using OledSaver.Core.Models;
using OledSaver.Core.Services;

namespace OledSaver.App.Services;

public sealed class HotkeyService : IHotkeyService, IDisposable
{
	private const int WmHotkey = 786;

	private const uint ModNoRepeat = 16384u;

	private readonly HwndSource _source;

	private readonly Dictionary<int, HotkeyAction> _registered = new Dictionary<int, HotkeyAction>();

	private HotkeySettings _settings = new HotkeySettings();

	private string _status = "Off";

	private bool _disposed;

	public HotkeySettings Settings => _settings;

	public string Status => _status;

	public event EventHandler? Changed;

	public event EventHandler<HotkeyAction>? ActionTriggered;

	public HotkeyService()
	{
		HwndSourceParameters parameters = new HwndSourceParameters("OledSaverHotkeySink")
		{
			Width = 1,
			Height = 1,
			PositionX = -32000,
			PositionY = -32000,
			WindowStyle = 0,
			ExtendedWindowStyle = 0
		};
		_source = new HwndSource(parameters);
		_source.AddHook(WndProc);
	}

	public bool TryApply(HotkeySettings settings, out string? error)
	{
		if (_disposed)
		{
			error = "The hotkey service is already disposed.";
			return false;
		}
		UnregisterAll();
		_settings = settings.Clone();
		if (!settings.Enabled)
		{
			_status = "Off";
			error = null;
			Changed?.Invoke(this, EventArgs.Empty);
			return true;
		}
		(HotkeyAction, string)[] array = new (HotkeyAction, string)[4]
		{
			(HotkeyAction.DimDown, settings.DimDown),
			(HotkeyAction.DimUp, settings.DimUp),
			(HotkeyAction.Toggle, settings.Toggle),
			(HotkeyAction.Reset, settings.Reset)
		};
		List<string> list = new List<string>();
		HashSet<HotkeyGesture> hashSet = new HashSet<HotkeyGesture>();
		int num = 1;
		(HotkeyAction, string)[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			var (hotkeyAction, text) = array2[i];
			if (!HotkeyGesture.TryParse(text, out var gesture))
			{
				list.Add("Invalid shortcut for " + Label(hotkeyAction) + ": " + text);
			}
			else if (!hashSet.Add(gesture))
			{
				list.Add(Label(hotkeyAction) + " uses the same shortcut as another action.");
			}
			else if (!RegisterHotKey(_source.Handle, num, (uint)(gesture.Modifiers | (HotkeyModifiers)0x4000u), gesture.VirtualKey))
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				list.Add((lastWin32Error == 1409) ? $"{gesture} is already registered by another app." : $"{gesture} could not be registered: {new Win32Exception(lastWin32Error).Message}");
			}
			else
			{
				_registered[num] = hotkeyAction;
				num++;
			}
		}
		int count = _registered.Count;
		if (list.Count == 0)
		{
			_status = $"Enabled - {count} shortcut{((count == 1) ? string.Empty : "s")} active";
			error = null;
		}
		else
		{
			_status = $"{count} of 4 shortcuts active - {string.Join(" ", list)}";
			error = _status;
		}
		Changed?.Invoke(this, EventArgs.Empty);
		return list.Count == 0;
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			UnregisterAll();
			_source.RemoveHook(WndProc);
			_source.Dispose();
		}
	}

	private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		if (msg == 786 && _registered.TryGetValue(((IntPtr)wParam).ToInt32(), out var value))
		{
			handled = true;
			ActionTriggered?.Invoke(this, value);
		}
		return IntPtr.Zero;
	}

	private void UnregisterAll()
	{
		foreach (int key in _registered.Keys)
		{
			UnregisterHotKey(_source.Handle, key);
		}
		_registered.Clear();
	}

	private static string Label(HotkeyAction action)
	{
		return action switch
		{
			HotkeyAction.DimDown => "Dim down", 
			HotkeyAction.DimUp => "Dim up", 
			HotkeyAction.Toggle => "Toggle dimming", 
			HotkeyAction.Reset => "Reset all dimming", 
			_ => action.ToString(), 
		};
	}

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool UnregisterHotKey(nint hWnd, int id);
}
