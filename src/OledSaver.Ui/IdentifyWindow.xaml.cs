using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using OledSaver.Core.Models;

namespace OledSaver.Ui;

public partial class IdentifyWindow : Window, IComponentConnector
{
	private DispatcherTimer? _timer;

	public IdentifyWindow(string displayName)
	{
		InitializeComponent();
		TitleText.Text = displayName;
		Width = 240.0;
		Height = 72.0;
		SourceInitialized += (object? _, EventArgs _) =>
		{
			ApplyClickThrough();
		};
	}

	public static void ShowFor(DisplayState state)
	{
		IdentifyWindow identifyWindow = new IdentifyWindow(state.Name);
		identifyWindow.Show();
		UpdateLayoutIfNeeded(identifyWindow);
		WindowPlacement.Bounds(identifyWindow, state.Left, state.Top, state.Width, state.Height);
		identifyWindow.StartTimer();
	}

	private static void UpdateLayoutIfNeeded(IdentifyWindow window)
	{
		window.UpdateLayout();
	}

	private void StartTimer()
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Expected Obj, but got Unknown
		_timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(1200L)
		};
		_timer.Tick += (object? _, EventArgs _) =>
		{
			_timer.Stop();
			Close();
		};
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
