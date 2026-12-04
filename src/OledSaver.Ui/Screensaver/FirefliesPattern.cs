using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace OledSaver.Ui.Screensaver;

public sealed class FirefliesPattern : ScreensaverPattern
{
	private sealed class Bug
	{
		public Point Position;

		public Vector Velocity;
	}

	private readonly List<Bug> _bugs = new List<Bug>();

	public override string Id => "fireflies";

	public override string DisplayName => "Fireflies";

	public override void Reset(double width, double height, double density)
	{
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		_bugs.Clear();
		for (int i = 0; i < Math.Max(8, (int)(24.0 * density)); i++)
		{
			_bugs.Add(new Bug
			{
				Position = new Point(Random.NextDouble() * width, Random.NextDouble() * height),
				Velocity = new Vector(Random.NextDouble() - 0.5, Random.NextDouble() - 0.5)
			});
		}
	}

	public override void Update(double dt, double width, double height)
	{
		foreach (Bug bug in _bugs)
		{
			ref Point position = ref bug.Position;
			position.X += bug.Velocity.X * dt * 70.0;
			ref Point position2 = ref bug.Position;
			position2.Y += bug.Velocity.Y * dt * 70.0;
			if (bug.Position.X < 0.0 || bug.Position.X > width)
			{
				ref Vector velocity = ref bug.Velocity;
				velocity.X *= -1.0;
				bug.Position.X = Math.Clamp(bug.Position.X, 0.0, width);
			}
			if (bug.Position.Y < 0.0 || bug.Position.Y > height)
			{
				ref Vector velocity2 = ref bug.Velocity;
				velocity2.Y *= -1.0;
				bug.Position.Y = Math.Clamp(bug.Position.Y, 0.0, height);
			}
		}
	}

	public override void Render(DrawingContext context, double width, double height, double opacity)
	{
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		Pen pen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(110.0 * opacity), byte.MaxValue, 250, 160)), 12.0);
		PenLineCap startLineCap = (pen.EndLineCap = PenLineCap.Round);
		pen.StartLineCap = startLineCap;
		foreach (Bug bug in _bugs)
		{
			context.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(220.0 * opacity), byte.MaxValue, 250, 160)), pen, bug.Position, 2.0, 2.0);
		}
	}
}
