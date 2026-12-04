using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using OledSaver.Ui.Screensaver;

namespace OledSaver.Ui;

public sealed class ScreensaverWindow : Window
{
	private sealed class ScreensaverSurface : FrameworkElement
	{
		private readonly string _patternId;

		private readonly double _opacity;

		private readonly double _speed;

		private readonly double _density;

		private readonly Stopwatch _stopwatch = new Stopwatch();

		private readonly IReadOnlyList<ScreensaverPattern> _catalog;

		private ScreensaverPattern? _pattern;

		private DateTime _lastFrame;

		private bool _started;

		public ScreensaverSurface(string patternId, double opacity, double speed, double density)
		{
			_patternId = patternId;
			_opacity = Math.Clamp(opacity, 0.1, 1.0);
			_speed = Math.Clamp(speed, 0.25, 4.0);
			_density = Math.Clamp(density, 0.25, 4.0);
			_catalog = PatternCatalog.CreateAll();
			Loaded += (object _, RoutedEventArgs _) =>
			{
				_pattern = ResolvePattern();
				_pattern?.Reset(ActualWidth, ActualHeight, _density);
				InvalidateVisual();
			};
			SizeChanged += (object _, SizeChangedEventArgs _) =>
			{
				_pattern?.Reset(ActualWidth, ActualHeight, _density);
				InvalidateVisual();
			};
		}

		public void UpdateBounds(double width, double height)
		{
			Width = width;
			Height = height;
		}

		public void Start()
		{
			_lastFrame = DateTime.UtcNow;
			CompositionTarget.Rendering += OnRendering;
			_stopwatch.Start();
			_started = true;
		}

		public void Stop()
		{
			if (_started)
			{
				CompositionTarget.Rendering -= OnRendering;
				_stopwatch.Stop();
				_started = false;
			}
		}

		private void OnRendering(object? sender, EventArgs e)
		{
			DateTime utcNow = DateTime.UtcNow;
			double dt = (utcNow - _lastFrame).TotalSeconds * _speed;
			_lastFrame = utcNow;
			_pattern?.Update(dt, ActualWidth, ActualHeight);
			InvalidateVisual();
		}

		protected override void OnRender(DrawingContext drawingContext)
		{
			//IL_0081: Unknown result type (might be due to invalid IL or missing references)
			base.OnRender(drawingContext);
			double actualWidth = ActualWidth;
			double actualHeight = ActualHeight;
			if (actualWidth <= 0.0 || actualHeight <= 0.0)
			{
				return;
			}
			if (_pattern == null)
			{
				_pattern = ResolvePattern();
			}
			if (_pattern != null)
			{
				if (!_started)
				{
					_pattern.Reset(actualWidth, actualHeight, _density);
				}
				drawingContext.DrawRectangle(Brushes.Black, null, new Rect(0.0, 0.0, actualWidth, actualHeight));
				_pattern.Render(drawingContext, actualWidth, actualHeight, _opacity);
			}
		}

		private ScreensaverPattern? ResolvePattern()
		{
			string id = (string.IsNullOrWhiteSpace(_patternId) ? PatternCatalog.DefaultId : _patternId);
			ScreensaverPattern screensaverPattern = _catalog.FirstOrDefault((ScreensaverPattern item) => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
			if (screensaverPattern == null)
			{
				screensaverPattern = _catalog.FirstOrDefault();
			}
			_pattern = screensaverPattern;
			return _pattern;
		}
	}

	private readonly ScreensaverSurface _surface;

	private bool _dismissed;

	public bool IsDismissed => _dismissed;

	public event EventHandler? Dismissed;

	public ScreensaverWindow(string patternId, double opacity, double speed, double density)
	{
		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		Background = Brushes.Black;
		ShowActivated = true;
		Width = 800.0;
		Height = 600.0;
		_surface = new ScreensaverSurface(patternId, opacity, speed, density);
		Content = _surface;
		KeyDown += (object _, KeyEventArgs _) =>
		{
			RequestDismiss();
		};
		PreviewMouseDown += (object _, MouseButtonEventArgs _) =>
		{
			RequestDismiss();
		};
		PreviewMouseMove += (object _, MouseEventArgs _) =>
		{
			RequestDismiss();
		};
		PreviewMouseWheel += (object _, MouseWheelEventArgs _) =>
		{
			RequestDismiss();
		};
	}

	public void Begin()
	{
		_surface.Start();
	}

	public void MoveToDisplay(int left, int top, int width, int height, double dpiScale)
	{
		Left = (double)left / Math.Max(1.0, dpiScale);
		Top = (double)top / Math.Max(1.0, dpiScale);
		Width = (double)width / Math.Max(1.0, dpiScale);
		Height = (double)height / Math.Max(1.0, dpiScale);
		_surface.UpdateBounds(Width, Height);
	}

	private void RequestDismiss()
	{
		if (_dismissed)
		{
			return;
		}
		_dismissed = true;
		_surface.Stop();
		try
		{
			Dismissed?.Invoke(this, EventArgs.Empty);
		}
		finally
		{
			Close();
		}
	}
}
