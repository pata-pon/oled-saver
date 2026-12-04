namespace OledSaver.Core.Models;

public sealed class HardwareRecovery
{
	public string DisplayId { get; set; } = string.Empty;

	public string GdiDeviceName { get; set; } = string.Empty;

	public uint Baseline { get; set; }

	public uint LastWritten { get; set; }
}
