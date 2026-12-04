using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace OledSaver.Ui;

public sealed class CareOverlayWindow : Window
{
	private sealed class CareSurface : FrameworkElement
	{
		private sealed class Blob
		{
			public double X;

			public double Y;

			public double Vx;

			public double Vy;

			public double Radius;

			public byte Alpha;

			public byte R;

			public byte G;

			public byte B;
		}

		private readonly double _opacity;

		private readonly Random _random = new Random();

		private readonly List<Blob> _blobs = new List<Blob>();

		private readonly DateTime _started = DateTime.UtcNow;

		public CareSurface(double opacity)
		{
			_opacity = Math.Clamp(opacity, 0.01, 0.3);
			IsHitTestVisible = false;
			RenderOptions.SetBitmapScalingMode((DependencyObject)(object)this, BitmapScalingMode.NearestNeighbor);
			Loaded += (object _, RoutedEventArgs _) =>
			{
				CompositionTarget.Rendering += OnRendering;
			};
			Unloaded += (object _, RoutedEventArgs _) =>
			{
				CompositionTarget.Rendering -= OnRendering;
			};
			SizeChanged += (object _, SizeChangedEventArgs _) =>
			{
				ResetBlobs();
			};
		}

		private void OnRendering(object? sender, EventArgs e)
		{
			foreach (Blob blob in _blobs)
			{
				blob.X += blob.Vx;
				blob.Y += blob.Vy;
				double num = Math.Max(1.0, ActualWidth);
				double num2 = Math.Max(1.0, ActualHeight);
				if (blob.X < 0.0 - blob.Radius || blob.X > num + blob.Radius)
				{
					blob.X = _random.NextDouble() * num;
				}
				if (blob.Y < 0.0 - blob.Radius || blob.Y > num2 + blob.Radius)
				{
					blob.Y = _random.NextDouble() * num2;
				}
			}
			InvalidateVisual();
		}

		private void ResetBlobs()
		{
			_blobs.Clear();
			double num = Math.Max(1.0, ActualWidth);
			double num2 = Math.Max(1.0, ActualHeight);
			int num3 = 20;
			for (int i = 0; i < num3; i++)
			{
				byte b = (byte)_random.Next(0, 40);
				_blobs.Add(new Blob
				{
					X = _random.NextDouble() * num,
					Y = _random.NextDouble() * num2,
					Vx = (_random.NextDouble() - 0.5) * 0.6,
					Vy = (_random.NextDouble() - 0.5) * 0.6,
					Radius = 20.0 + _random.NextDouble() * 60.0,
					Alpha = (byte)Math.Clamp(b + 8, 4, 44),
					R = 26,
					G = 26,
					B = 26
				});
			}
		}

		protected override void OnRender(DrawingContext drawingContext)
		{
			//IL_0071: Unknown result type (might be due to invalid IL or missing references)
			//IL_00df: Unknown result type (might be due to invalid IL or missing references)
			base.OnRender(drawingContext);
			double actualWidth = ActualWidth;
			double actualHeight = ActualHeight;
			if (actualWidth <= 0.0 || actualHeight <= 0.0 || _blobs.Count == 0)
			{
				return;
			}
			SolidColorBrush brush = new SolidColorBrush(Color.FromArgb((byte)(_opacity * 255.0), 0, 0, 0));
			drawingContext.DrawRectangle(brush, null, new Rect(0.0, 0.0, actualWidth, actualHeight));
			foreach (Blob blob in _blobs)
			{
				SolidColorBrush brush2 = new SolidColorBrush(Color.FromArgb((byte)((double)(int)blob.Alpha * _opacity * 2.5), blob.R, blob.G, blob.B));
				drawingContext.DrawEllipse(brush2, null, new Point(blob.X, blob.Y), blob.Radius, blob.Radius);
			}
		}
	}

	private const int GWL_EXSTYLE = -20;

	private const uint WS_EX_TRANSPARENT = 32u;

	private const uint WS_EX_TOOLWINDOW = 128u;

	private const uint WS_EX_NOACTIVATE = 134217728u;

	private readonly CareSurface _surface;

	private readonly DispatcherTimer _closeTimer;

	public CareOverlayWindow(int left, int top, int width, int height, double opacity, int durationSeconds)
	{
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Expected Obj, but got Unknown
		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ShowActivated = false;
		Focusable = false;
		Width = Math.Max(1, width);
		Height = Math.Max(1, height);
		Left = left;
		Top = top;
		_surface = new CareSurface(opacity);
		Content = _surface;
		_closeTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(Math.Clamp(durationSeconds, 3, 60))
		};
		_closeTimer.Tick += (object? _, EventArgs _) =>
		{
			_closeTimer.Stop();
			Close();
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
			_closeTimer.Start();
		};
		SourceInitialized += (object? _, EventArgs _) =>
		{
			MakeClickThrough();
		};
	}

	private void MakeClickThrough()
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle != IntPtr.Zero)
		{
			long num = ((IntPtr)GetWindowLongPtr(handle, -20)).ToInt64();
			num |= 0x80000A0;
			SetWindowLongPtr(handle, -20, new IntPtr(num));
		}
	}

	private static nint GetWindowLongPtr(nint hwnd, int index)
	{
		if (IntPtr.Size != 8)
		{
			return new IntPtr(GetWindowLong32(hwnd, index));
		}
		return GetWindowLongPtr64(hwnd, index);
	}

	private static void SetWindowLongPtr(nint hwnd, int index, nint value)
	{
		if (IntPtr.Size == 8)
		{
			SetWindowLongPtr64(hwnd, index, value);
		}
		else
		{
			SetWindowLong32(hwnd, index, ((IntPtr)value).ToInt32());
		}
	}

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
	private static extern nint GetWindowLongPtr64(nint hwnd, int index);

	[DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
	private static extern int GetWindowLong32(nint hwnd, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
	private static extern nint SetWindowLongPtr64(nint hwnd, int index, nint value);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
	private static extern int SetWindowLong32(nint hwnd, int index, int value);
}
