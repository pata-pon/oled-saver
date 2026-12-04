using OledSaver.Core.Models;

namespace OledSaver.Windows;

public sealed record DisplayDescriptor(string Id, string Name, string GdiDeviceName, nint HMonitor, int Left, int Top, int Width, int Height, bool IsPrimary, bool IsInternal, bool HdrSupported, bool HdrEnabled, uint OutputTechnology)
{
	public DisplayBounds Bounds => new DisplayBounds(Left, Top, Width, Height);
}
