using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using OledSaver.Core.Models;

namespace OledSaver.Windows;

public sealed class OverlayWindowService : IDisposable
{
	private sealed class OverlayWindow : IDisposable
	{
		private readonly nint _hwnd;

		public string DisplayId { get; }

		public OverlayWindow(string displayId, DisplayBounds bounds, byte alpha, nint hInstance)
		{
			DisplayId = displayId;
			_hwnd = NativeMethods.CreateWindowEx(134742184u, "OledSaverDimOverlay", "OLED Saver dimmer", 2147483648u, bounds.Left, bounds.Top, Math.Max(1, bounds.Width), Math.Max(1, bounds.Height), IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);
			if (_hwnd == IntPtr.Zero)
			{
				throw new InvalidOperationException($"CreateWindowEx failed ({Marshal.GetLastWin32Error()}).");
			}
			NativeMethods.SetLayeredWindowAttributes(_hwnd, 0u, alpha, 2u);
			NativeMethods.ShowWindow(_hwnd, 4);
		}

		public void Update(DisplayBounds bounds, byte alpha)
		{
			NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, bounds.Left, bounds.Top, Math.Max(1, bounds.Width), Math.Max(1, bounds.Height), 80u);
			NativeMethods.SetLayeredWindowAttributes(_hwnd, 0u, alpha, 2u);
		}

		public void ReassertTopmost()
		{
			NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, 19u);
		}

		public void Dispose()
		{
			NativeMethods.DestroyWindow(_hwnd);
		}
	}

	private const string ClassName = "OledSaverDimOverlay";

	private static readonly object ClassGate = new object();

	private static bool _classRegistered;

	private static NativeMethods.WndProcDelegate? _wndProc;

	private readonly Dictionary<string, OverlayWindow> _windows = new Dictionary<string, OverlayWindow>(StringComparer.OrdinalIgnoreCase);

	public int ActiveCount => _windows.Count;

	public bool ShowOrUpdate(string displayId, DisplayBounds bounds, byte alpha, out string? error)
	{
		error = null;
		if (alpha == 0)
		{
			Hide(displayId);
			return true;
		}
		try
		{
			if (_windows.TryGetValue(displayId, out OverlayWindow value))
			{
				value.Update(bounds, alpha);
				return true;
			}
			if (!EnsureClass(out string error2))
			{
				error = error2;
				return false;
			}
			OverlayWindow value2 = new OverlayWindow(displayId, bounds, alpha, NativeMethods.GetModuleHandle(null));
			_windows[displayId] = value2;
			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
	}

	public void Hide(string displayId)
	{
		if (_windows.Remove(displayId, out OverlayWindow value))
		{
			value.Dispose();
		}
	}

	public void HideAll()
	{
		foreach (OverlayWindow value in _windows.Values)
		{
			value.Dispose();
		}
		_windows.Clear();
	}

	public void ReassertTopmost()
	{
		foreach (OverlayWindow value in _windows.Values)
		{
			value.ReassertTopmost();
		}
	}

	public bool Contains(string displayId)
	{
		return _windows.ContainsKey(displayId);
	}

	public void Dispose()
	{
		HideAll();
	}

	private static bool EnsureClass(out string? error)
	{
		error = null;
		lock (ClassGate)
		{
			if (_classRegistered)
			{
				return true;
			}
			_wndProc = OverlayWndProc;
			NativeMethods.WNDCLASSEX lpwcx = new NativeMethods.WNDCLASSEX
			{
				cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
				style = 0u,
				lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
				hInstance = NativeMethods.GetModuleHandle(null),
				hbrBackground = NativeMethods.GetStockObject(4),
				lpszClassName = "OledSaverDimOverlay"
			};
			if (NativeMethods.RegisterClassEx(ref lpwcx) == 0)
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				if (lastWin32Error != 1410)
				{
					error = $"RegisterClassEx failed ({lastWin32Error}).";
					return false;
				}
			}
			_classRegistered = true;
			return true;
		}
	}

	private static nint OverlayWndProc(nint hWnd, uint msg, nint wParam, nint lParam)
	{
		return msg switch
		{
			132u => new IntPtr(-1), 
			33u => new IntPtr(3), 
			_ => NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam), 
		};
	}
}
