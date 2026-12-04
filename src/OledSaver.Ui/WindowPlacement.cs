using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace OledSaver.Ui;

public static class WindowPlacement
{
	private struct POINT
	{
		public int x;

		public int y;
	}

	private const uint HWND_TOPMOST = uint.MaxValue;

	private const uint SWP_NOMOVE = 2u;

	private const uint SWP_NOSIZE = 1u;

	private const uint SWP_NOACTIVATE = 16u;

	private const uint SWP_SHOWWINDOW = 64u;

	public static void BottomRight(Window window, int margin, int extraBottom = 0)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		Rect workArea = SystemParameters.WorkArea;
		window.Left = workArea.Right - window.ActualWidth - (double)margin;
		workArea = SystemParameters.WorkArea;
		window.Top = workArea.Bottom - window.ActualHeight - (double)extraBottom - (double)margin;
	}

	public static void Bounds(Window window, int left, int top, int width, int height)
	{
		if (width > 0 && height > 0)
		{
			double num = MonitorScale(left + width / 2, top + height / 2);
			window.Left = (double)left / num;
			window.Top = (double)top / num;
			window.Width = (double)width / num;
			window.Height = (double)height / num;
		}
	}

	private static double MonitorScale(int x, int y)
	{
		nint num = MonitorFromPoint(new POINT
		{
			x = x,
			y = y
		}, 2);
		if (num == IntPtr.Zero)
		{
			return 1.0;
		}
		if (GetDpiForMonitor(num, 0, out var dpiX, out var _) == 0 && dpiX != 0)
		{
			return (double)dpiX / 96.0;
		}
		return 1.0;
	}

	[DllImport("user32.dll")]
	private static extern nint MonitorFromPoint(POINT pt, int flags);

	[DllImport("shcore.dll")]
	private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool SetWindowPos(nint hwnd, nint insertedAfter, int x, int y, int cx, int cy, uint flags);
}
