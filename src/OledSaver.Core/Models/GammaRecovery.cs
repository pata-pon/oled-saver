using System;

namespace OledSaver.Core.Models;

public sealed class GammaRecovery
{
	public string DisplayId { get; set; } = string.Empty;

	public string GdiDeviceName { get; set; } = string.Empty;

	public ushort[] Ramp { get; set; } = Array.Empty<ushort>();
}
