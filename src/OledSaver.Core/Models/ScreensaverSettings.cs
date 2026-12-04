using System.Collections.Generic;

namespace OledSaver.Core.Models;

public sealed class ScreensaverSettings
{
	public bool Enabled { get; set; }

	public int IdleMinutes { get; set; } = 10;

	public double Opacity { get; set; } = 1.0;

	public double Speed { get; set; } = 1.0;

	public double Density { get; set; } = 1.0;

	public List<string> PatternIds { get; set; } = new List<string> { "glyphRain", "mascot", "fireflies", "aquarium" };

	public List<string> DisplayIds { get; set; } = new List<string>();
}
