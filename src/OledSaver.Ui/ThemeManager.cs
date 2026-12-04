using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OledSaver.Ui;

public static class ThemeManager
{
	private sealed class SnapshotAdorner(UIElement adornedElement, ImageSource snapshot, Point offset) : Adorner(adornedElement)
	{
		protected override void OnRender(DrawingContext drawingContext)
		{
			//IL_001f: Unknown result type (might be due to invalid IL or missing references)
			//IL_002a: Unknown result type (might be due to invalid IL or missing references)
			//IL_002f: Unknown result type (might be due to invalid IL or missing references)
			drawingContext.DrawImage(snapshot, new Rect(new Point(0.0 - offset.X, 0.0 - offset.Y), AdornedElement.RenderSize));
		}
	}

	private static readonly Uri DarkThemeUri = new Uri("pack://application:,,,/OledSaver.Ui;component/ThemeDark.xaml", UriKind.Absolute);

	private const int DwmUseImmersiveDarkMode = 20;

	private const int DwmUseImmersiveDarkModeLegacy = 19;

	private const int DwmBorderColor = 34;

	private const int DwmCaptionColor = 35;

	private const int DwmTextColor = 36;

	private static readonly TimeSpan TransitionDuration = TimeSpan.FromMilliseconds(240L);

	private static readonly List<SnapshotAdorner> ActiveAdorners = new List<SnapshotAdorner>();

	private static DispatcherTimer? _transitionTimer;

	private static bool _transitioning;

	private static bool _transitionTarget;

	public static bool IsDarkMode { get; private set; }

	public static void SetGlobal(bool dark)
	{
		if ((_transitioning ? _transitionTarget : IsDarkMode) != dark)
		{
			if (!SystemParameters.ClientAreaAnimation || Application.Current == null)
			{
				FinishTransition();
				Apply(dark);
			}
			else
			{
				Transition(dark);
			}
		}
	}

	public static void Apply(Window window, bool dark)
	{
		bool dark2;
		if (_transitioning)
		{
			dark2 = _transitionTarget;
		}
		else
		{
			Apply(dark);
			dark2 = dark;
		}
		if (window.IsLoaded)
		{
			ApplyWindowChrome(window, dark2);
			return;
		}
		window.SourceInitialized += (object? _, EventArgs _) =>
		{
			ApplyWindowChrome(window, _transitioning ? _transitionTarget : IsDarkMode);
		};
	}

	public static void Apply(bool dark)
	{
		IsDarkMode = dark;
		Application current = Application.Current;
		if (current != null)
		{
			Collection<ResourceDictionary> mergedDictionaries = current.Resources.MergedDictionaries;
			ResourceDictionary resourceDictionary = mergedDictionaries.FirstOrDefault(IsDarkTheme);
			if (dark && resourceDictionary == null)
			{
				mergedDictionaries.Add(new ResourceDictionary
				{
					Source = DarkThemeUri
				});
			}
			else if (!dark && resourceDictionary != null)
			{
				mergedDictionaries.Remove(resourceDictionary);
			}
			Window[] array = current.Windows.Cast<Window>().ToArray();
			for (int i = 0; i < array.Length; i++)
			{
				ApplyWindowChrome(array[i], dark);
			}
		}
	}

	private static void Transition(bool dark)
	{
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0194: Unknown result type (might be due to invalid IL or missing references)
		//IL_0199: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b6: Expected Obj, but got Unknown
		Application current = Application.Current;
		if (current == null)
		{
			Apply(dark);
			return;
		}
		FinishTransition();
		Window[] array = (from Window window2 in current.Windows
			where window2.IsVisible && window2.ActualWidth > 0.0 && window2.ActualHeight > 0.0
			select window2).ToArray();
		List<(SnapshotAdorner, AdornerLayer)> list = new List<(SnapshotAdorner, AdornerLayer)>();
		Window[] array2 = array;
		foreach (Window window in array2)
		{
			if (!(window.Content is FrameworkElement frameworkElement))
			{
				continue;
			}
			ImageSource imageSource = Capture(frameworkElement, window.Background);
			if (imageSource != null)
			{
				AdornerLayer adornerLayer = AdornerLayer.GetAdornerLayer(frameworkElement) ?? AdornerLayer.GetAdornerLayer(window);
				if (adornerLayer != null)
				{
					SnapshotAdorner snapshotAdorner = new SnapshotAdorner(frameworkElement, imageSource, GetOffset(frameworkElement, adornerLayer));
					adornerLayer.Add(snapshotAdorner);
					ActiveAdorners.Add(snapshotAdorner);
					list.Add((snapshotAdorner, adornerLayer));
				}
			}
		}
		Apply(dark);
		if (list.Count == 0)
		{
			_transitioning = false;
			return;
		}
		_transitioning = true;
		_transitionTarget = dark;
		foreach (var item in list)
		{
			item.Item1.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation
			{
				From = 1.0,
				To = 0.0,
				Duration = new Duration(TransitionDuration),
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseInOut
				}
			});
		}
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TransitionDuration + TimeSpan.FromMilliseconds(20L)
		};
		_transitionTimer = timer;
		timer.Tick += (object? _, EventArgs _) =>
		{
			timer.Stop();
			if (_transitionTimer == timer)
			{
				_transitionTimer = null;
			}
			FinishTransition();
		};
		timer.Start();
	}

	private static ImageSource? Capture(FrameworkElement root, Brush? windowBackground)
	{
		//IL_009f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		if (root.ActualWidth < 1.0 || root.ActualHeight < 1.0)
		{
			return null;
		}
		try
		{
			root.UpdateLayout();
			DpiScale dpi = VisualTreeHelper.GetDpi(root);
			RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(root.ActualWidth * dpi.DpiScaleX)), Math.Max(1, (int)Math.Ceiling(root.ActualHeight * dpi.DpiScaleY)), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
			Rect rectangle = new Rect(0.0, 0.0, root.ActualWidth, root.ActualHeight);
			DrawingVisual drawingVisual = new DrawingVisual();
			using (DrawingContext drawingContext = drawingVisual.RenderOpen())
			{
				drawingContext.DrawRectangle(windowBackground, null, rectangle);
				VisualBrush brush = new VisualBrush(root)
				{
					Stretch = Stretch.Fill,
					ViewboxUnits = BrushMappingMode.Absolute,
					Viewbox = new Rect(new Point(0.0, 0.0), root.RenderSize),
					AlignmentX = AlignmentX.Left,
					AlignmentY = AlignmentY.Top
				};
				drawingContext.DrawRectangle(brush, null, rectangle);
			}
			renderTargetBitmap.Render(drawingVisual);
			((Freezable)renderTargetBitmap).Freeze();
			return renderTargetBitmap;
		}
		catch
		{
			return null;
		}
	}

	private static Point GetOffset(FrameworkElement root, AdornerLayer layer)
	{
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			return root.TranslatePoint(new Point(0.0, 0.0), layer);
		}
		catch
		{
			return new Point(0.0, 0.0);
		}
	}

	private static void FinishTransition()
	{
		DispatcherTimer? transitionTimer = _transitionTimer;
		if (transitionTimer != null)
		{
			transitionTimer.Stop();
		}
		_transitionTimer = null;
		_transitioning = false;
		SnapshotAdorner[] array = ActiveAdorners.ToArray();
		foreach (SnapshotAdorner snapshotAdorner in array)
		{
			snapshotAdorner.BeginAnimation(UIElement.OpacityProperty, null);
			if (snapshotAdorner.Parent is AdornerLayer adornerLayer)
			{
				adornerLayer.Remove(snapshotAdorner);
			}
		}
		ActiveAdorners.Clear();
	}

	public static void ApplyWindowChrome(Window window, bool dark)
	{
		if (window.WindowStyle == WindowStyle.None)
		{
			return;
		}
		nint handle;
		try
		{
			handle = new WindowInteropHelper(window).Handle;
		}
		catch
		{
			return;
		}
		if (handle != IntPtr.Zero)
		{
			int value = (dark ? 1 : 0);
			if (DwmSetWindowAttribute(handle, 20, ref value, 4) != 0)
			{
				DwmSetWindowAttribute(handle, 19, ref value, 4);
			}
			if (dark)
			{
				TrySetColor(handle, 35, 0);
				TrySetColor(handle, 36, 15132390);
				TrySetColor(handle, 34, 3026478);
			}
			else
			{
				TrySetColor(handle, 35, 16316149);
				TrySetColor(handle, 36, 2367259);
				TrySetColor(handle, 34, 15131101);
			}
		}
	}

	private static void TrySetColor(nint handle, int attribute, int color)
	{
		int value = color;
		DwmSetWindowAttribute(handle, attribute, ref value, 4);
	}

	private static bool IsDarkTheme(ResourceDictionary dictionary)
	{
		return dictionary.Source?.OriginalString.Contains("ThemeDark.xaml", StringComparison.Ordinal) ?? false;
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int valueSize);
}
