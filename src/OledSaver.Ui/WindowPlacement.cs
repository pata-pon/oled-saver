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

	public static void BottomRight(Window window, int margin, int extraBottom = 0)
	{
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
}
