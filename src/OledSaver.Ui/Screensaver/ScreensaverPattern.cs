using System;
using System.Windows.Media;

namespace OledSaver.Ui.Screensaver;

public abstract class ScreensaverPattern
{
	protected readonly Random Random = new Random();

	public abstract string Id { get; }

	public abstract string DisplayName { get; }

	public abstract void Reset(double width, double height, double density);

	public abstract void Update(double dt, double width, double height);

	public abstract void Render(DrawingContext drawingContext, double width, double height, double opacity);
}
