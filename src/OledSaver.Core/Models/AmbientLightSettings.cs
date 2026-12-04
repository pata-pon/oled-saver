namespace OledSaver.Core.Models;

public sealed class AmbientLightSettings
{
	public bool Enabled { get; set; }

	public double Sensitivity { get; set; } = 1.0;

	public bool IsSupported => false;
}
