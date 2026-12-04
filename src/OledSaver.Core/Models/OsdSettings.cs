namespace OledSaver.Core.Models;

public sealed class OsdSettings
{
	public bool Enabled { get; set; } = true;

	public int DurationMs { get; set; } = 1200;
}
