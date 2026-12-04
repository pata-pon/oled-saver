using System;
using System.Windows;
using System.Windows.Media;

namespace OledSaver.Ui.Screensaver;

public sealed class BouncingMascotPattern : ScreensaverPattern
{
	private Rect _rect;

	private Vector _velocity;

	public override string Id => "mascot";

	public override string DisplayName => "Bouncing pixel mascot";

	public override void Reset(double width, double height, double density)
	{
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		_rect = new Rect(width / 2.0 - 16.0, height / 2.0 - 16.0, 32.0, 32.0);
		_velocity = new Vector(120.0, 90.0);
	}

	public override void Update(double dt, double width, double height)
	{
		double num = _rect.X + _velocity.X * dt;
		double num2 = _rect.Y + _velocity.Y * dt;
		if (num < 0.0 || num + _rect.Width > width)
		{
			ref Vector velocity = ref _velocity;
			velocity.X *= -1.0;
		}
		if (num2 < 0.0 || num2 + _rect.Height > height)
		{
			ref Vector velocity2 = ref _velocity;
			velocity2.Y *= -1.0;
		}
		_rect.X = Math.Clamp(num, 0.0, width - _rect.Width);
		_rect.Y = Math.Clamp(num2, 0.0, height - _rect.Height);
	}

	public override void Render(DrawingContext context, double width, double height, double opacity)
	{
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		context.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(255.0 * opacity), byte.MaxValue, 220, 70)), null, _rect);
	}
}
