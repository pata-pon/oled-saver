using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace OledSaver.Ui.Screensaver;

public sealed class GlyphRainPattern : ScreensaverPattern
{
	private sealed class Drop
	{
		public double Column;

		public double Y;

		public double Speed;

		public char Character;
	}

	private readonly List<Drop> _drops = new List<Drop>();

	private FormattedText _text = MakeText("A", 12, 0.9);

	public override string Id => "glyphRain";

	public override string DisplayName => "Glyph rain";

	public override void Reset(double width, double height, double density)
	{
		_drops.Clear();
		int num = Math.Max(8, (int)(width / 6.0));
		for (int i = 0; i < num; i++)
		{
			_drops.Add(new Drop
			{
				Column = i,
				Y = Random.NextDouble() * height,
				Speed = Random.NextDouble() * 0.5 + 0.5,
				Character = (char)Random.Next(33, 127)
			});
		}
	}

	public override void Update(double dt, double width, double height)
	{
		foreach (Drop drop in _drops)
		{
			drop.Y += drop.Speed * dt * 180.0;
			if (drop.Y > height + 12.0)
			{
				drop.Y = -12.0;
				drop.Character = (char)Random.Next(33, 127);
			}
		}
	}

	public override void Render(DrawingContext context, double width, double height, double opacity)
	{
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		foreach (Drop drop in _drops)
		{
			_text = MakeText(drop.Character.ToString(), 12, opacity);
			context.DrawText(_text, new Point(drop.Column * 6.0, drop.Y));
		}
	}

	private static FormattedText MakeText(string text, int size, double opacity)
	{
		return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("pack://application:,,,/Fonts/monogram-extended.ttf#monogram"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, new SolidColorBrush(Color.FromArgb((byte)(255.0 * opacity), 120, byte.MaxValue, 150)), 1.25);
	}
}
