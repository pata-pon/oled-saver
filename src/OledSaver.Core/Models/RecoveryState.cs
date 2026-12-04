using System.Collections.Generic;

namespace OledSaver.Core.Models;

public sealed class RecoveryState
{
	public const int CurrentSchemaVersion = 1;

	public int SchemaVersion { get; set; } = 1;

	public List<GammaRecovery> Gamma { get; set; } = new List<GammaRecovery>();

	public List<HardwareRecovery> Hardware { get; set; } = new List<HardwareRecovery>();

	public bool IsEmpty
	{
		get
		{
			if (Gamma.Count == 0)
			{
				return Hardware.Count == 0;
			}
			return false;
		}
	}
}
