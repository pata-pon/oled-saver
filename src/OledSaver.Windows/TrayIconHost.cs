using System;
using System.Runtime.InteropServices;

namespace OledSaver.Windows;

public enum TrayBalloonKind
{
	None = 0,
	Info = 1,
	Warning = 2,
	Error = 3
}

public sealed class TrayIconHost : IDisposable
{
	private const uint WM_APP_TRAY = 0x8000 + 1;
	private const string WindowClassName = "OledSaver.TrayIconHost";

	private readonly NativeMethods.WndProcDelegate _wndProc;
	private readonly uint _taskbarCreatedMessage;
	private nint _hwnd;
	private ushort _classAtom;
	private bool _iconAdded;
	private bool _disposed;
	private string _tooltip = "OLED Saver";
	private long _lastLeftClickTicks;

	public event Action? LeftClick;
	public event Action? DoubleClick;
	public event Action<int, int>? ContextMenuRequested;
	public event Action? BalloonClicked;

	public nint WindowHandle => _hwnd;

	public TrayIconHost()
	{
		_wndProc = WndProc;
		_taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");

		NativeMethods.WNDCLASSEX wndClass = new NativeMethods.WNDCLASSEX
		{
			cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
			lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
			hInstance = NativeMethods.GetModuleHandle(null),
			lpszClassName = WindowClassName
		};

		_classAtom = NativeMethods.RegisterClassEx(ref wndClass);
		if (_classAtom == 0)
		{
			throw new InvalidOperationException("Failed to register tray icon window class. Win32=" + Marshal.GetLastWin32Error());
		}

		_hwnd = NativeMethods.CreateWindowEx(
			0,
			WindowClassName,
			"OledSaverTrayIconHost",
			0x80000000u, // WS_POPUP
			0,
			0,
			0,
			0,
			0,
			0,
			wndClass.hInstance,
			0);
		if (_hwnd == 0)
		{
			int error = Marshal.GetLastWin32Error();
			NativeMethods.UnregisterClass(WindowClassName, wndClass.hInstance);
			_classAtom = 0;
			throw new InvalidOperationException("Failed to create tray icon window. Win32=" + error);
		}
	}

	public void SetIcon(nint hIcon)
	{
		EnsureNotDisposed();
		_lastIcon = hIcon;
		NativeMethods.NOTIFYICONDATAW data = CreateData();
		data.uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP | NativeMethods.NIF_SHOWTIP;
		data.uCallbackMessage = WM_APP_TRAY;
		data.hIcon = hIcon;
		data.szTip = NormalizeTip(_tooltip);

		if (!_iconAdded)
		{
			if (!NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref data))
			{
				// Explorer may not be ready; TaskbarCreated will retry.
				return;
			}
			_iconAdded = true;
			SetVersion();
		}
		else
		{
			NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
		}
	}

	public void SetTooltip(string tooltip)
	{
		EnsureNotDisposed();
		_tooltip = string.IsNullOrWhiteSpace(tooltip) ? "OLED Saver" : tooltip;
		if (!_iconAdded)
		{
			return;
		}

		NativeMethods.NOTIFYICONDATAW data = CreateData();
		data.uFlags = NativeMethods.NIF_TIP | NativeMethods.NIF_SHOWTIP;
		data.szTip = NormalizeTip(_tooltip);
		NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
	}

	public void ShowBalloon(string title, string text, TrayBalloonKind kind)
	{
		EnsureNotDisposed();
		if (!_iconAdded || string.IsNullOrWhiteSpace(text))
		{
			return;
		}

		NativeMethods.NOTIFYICONDATAW data = CreateData();
		data.uFlags = NativeMethods.NIF_INFO;
		data.szInfoTitle = Normalize(title, 63);
		data.szInfo = Normalize(text, 255);
		data.dwInfoFlags = kind switch
		{
			TrayBalloonKind.Info => NativeMethods.NIIF_INFO,
			TrayBalloonKind.Warning => NativeMethods.NIIF_WARNING,
			TrayBalloonKind.Error => NativeMethods.NIIF_ERROR,
			_ => NativeMethods.NIIF_NONE
		};
		NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;

		if (_iconAdded && _hwnd != 0)
		{
			NativeMethods.NOTIFYICONDATAW data = CreateData();
			NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
			_iconAdded = false;
		}

		if (_hwnd != 0)
		{
			NativeMethods.DestroyWindow(_hwnd);
			_hwnd = 0;
		}

		if (_classAtom != 0)
		{
			NativeMethods.UnregisterClass(WindowClassName, NativeMethods.GetModuleHandle(null));
			_classAtom = 0;
		}

		GC.SuppressFinalize(this);
	}

	private nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam)
	{
		if (msg == WM_APP_TRAY)
		{
			HandleTrayMessage(wParam, lParam);
			return 0;
		}

		if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage)
		{
			HandleTaskbarCreated();
			return 0;
		}

		if (msg == NativeMethods.WM_DESTROY)
		{
			return 0;
		}

		return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
	}

	private void HandleTrayMessage(nint wParam, nint lParam)
	{
		uint eventId = (uint)((ulong)lParam.ToInt64() & 0xFFFF);
		int x = GetXParam(wParam);
		int y = GetYParam(wParam);

		switch (eventId)
		{
			case NativeMethods.NIN_SELECT:
			case NativeMethods.WM_LBUTTONUP:
				// Version 4 shells can raise both NIN_SELECT and WM_LBUTTONUP for one
				// physical click; coalesce them so a single click activates once.
				long now = Environment.TickCount64;
				if (now - _lastLeftClickTicks >= 250)
				{
					_lastLeftClickTicks = now;
					LeftClick?.Invoke();
				}
				break;
			case NativeMethods.WM_LBUTTONDBLCLK:
				DoubleClick?.Invoke();
				break;
			case NativeMethods.WM_CONTEXTMENU:
			case NativeMethods.WM_RBUTTONUP:
			case NativeMethods.NIN_KEYSELECT:
				if (x == 0 && y == 0)
				{
					NativeMethods.GetCursorPos(out NativeMethods.POINT point);
					x = point.x;
					y = point.y;
				}
				ContextMenuRequested?.Invoke(x, y);
				break;
			case NativeMethods.NIN_BALLOONUSERCLICK:
				BalloonClicked?.Invoke();
				break;
		}
	}

	private void HandleTaskbarCreated()
	{
		if (_disposed || _hwnd == 0)
		{
			return;
		}

		_iconAdded = false;
		// Re-add with the last known icon/tooltip; caller is responsible for keeping the icon handle valid.
		// The icon handle is not stored here to avoid ownership confusion. App should call SetIcon again on state change,
		// but we cannot re-add without an icon. Store last hIcon.
		if (_lastIcon != 0)
		{
			SetIcon(_lastIcon);
		}
	}

	private nint _lastIcon;

	private void SetVersion()
	{
		NativeMethods.NOTIFYICONDATAW data = CreateData();
		data.uVersion = NativeMethods.NOTIFYICON_VERSION_4;
		NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_SETVERSION, ref data);
	}

	private NativeMethods.NOTIFYICONDATAW CreateData()
	{
		return new NativeMethods.NOTIFYICONDATAW
		{
			cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATAW>(),
			hWnd = _hwnd,
			uID = 1,
			szTip = string.Empty,
			szInfo = string.Empty,
			szInfoTitle = string.Empty
		};
	}

	private void EnsureNotDisposed()
	{
		if (_disposed)
		{
			throw new ObjectDisposedException(nameof(TrayIconHost));
		}
	}

	private static string NormalizeTip(string value)
	{
		return Normalize(value, 127);
	}

	private static string Normalize(string? value, int maxChars)
	{
		if (string.IsNullOrEmpty(value))
		{
			return string.Empty;
		}

		return value.Length <= maxChars ? value : value.Substring(0, maxChars);
	}

	private static int GetXParam(nint value)
	{
		long v = value.ToInt64();
		return unchecked((short)(v & 0xFFFF));
	}

	private static int GetYParam(nint value)
	{
		long v = value.ToInt64();
		return unchecked((short)((v >> 16) & 0xFFFF));
	}
}
