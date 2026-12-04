using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace OledSaver.Ui.Screensaver;

public sealed class PixelAquariumPattern : ScreensaverPattern
{
	private sealed class Bubble
	{
		public double X;

		public double Y;

		public double Speed;
	}

	private readonly List<Bubble> _bubbles = new List<Bubble>();

	public override string Id => "aquarium";

	public override string DisplayName => "Pixel aquarium";

	public override void Reset(double width, double height, double density)
	{
		_bubbles.Clear();
		for (int i = 0; i < Math.Max(8, (int)(28.0 * density)); i++)
		{
			_bubbles.Add(new Bubble
			{
				X = Random.NextDouble() * width,
				Y = Random.NextDouble() * height,
				Speed = Random.NextDouble() + 0.5
			});
		}
	}

	public override void Update(double dt, double width, double height)
	{
		foreach (Bubble bubble in _bubbles)
		{
			bubble.Y -= bubble.Speed * dt * 90.0;
			bubble.X += Math.Sin(bubble.Y * 0.02) * 0.4;
			if (bubble.Y < -10.0)
			{
				bubble.Y = height + 10.0;
				bubble.X = Random.NextDouble() * width;
			}
		}
	}

	public override void Render(DrawingContext context, double width, double height, double opacity)
	{
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		foreach (Bubble bubble in _bubbles)
		{
			context.DrawEllipse(Brushes.Transparent, new Pen(new SolidColorBrush(Color.FromArgb((byte)(160.0 * opacity), 160, 220, byte.MaxValue)), 1.5), new Point(bubble.X, bubble.Y), 4.0, 4.0);
		}
	}
}
