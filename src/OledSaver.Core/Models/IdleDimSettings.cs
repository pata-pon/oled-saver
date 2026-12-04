namespace OledSaver.Core.Models;

public sealed class IdleDimSettings
{
	public bool Enabled { get; set; }

	public int IdleMinutes { get; set; } = 10;

	public int ExtraDimPercent { get; set; } = 80;
}
