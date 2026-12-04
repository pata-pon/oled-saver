using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;

namespace OledSaver.Ui;

public partial class OsdWindow : Window, IComponentConnector
{
	private DispatcherTimer? _timer;

	public OsdWindow()
	{
		InitializeComponent();
		SourceInitialized += (object? _, EventArgs _) =>
		{
			ApplyClickThrough();
		};
	}

	public void ShowMessage(string text, int durationMs = 1200)
	{
		Message.Text = text;
		durationMs = Math.Clamp(durationMs, 300, 10000);
		if (!IsVisible)
		{
			Show();
		}
		UpdateLayout();
		WindowPlacement.BottomRight(this, 12, 60);
		RestartTimer(durationMs);
	}

	private void RestartTimer(int durationMs)
	{
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Expected Obj, but got Unknown
		if (_timer == null)
		{
			_timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(durationMs)
			};
			_timer.Tick += (object? _, EventArgs _) =>
			{
				_timer.Stop();
				Hide();
			};
		}
		_timer.Interval = TimeSpan.FromMilliseconds(durationMs);
		_timer.Stop();
		_timer.Start();
	}

	private void ApplyClickThrough()
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle != IntPtr.Zero)
		{
			nint windowLongPtr = GetWindowLongPtr(handle, -20);
			SetWindowLongPtr(handle, -20, windowLongPtr | 0x80000A0);
		}
	}

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", ExactSpelling = true)]
	private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", ExactSpelling = true)]
	private static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint value);
}
