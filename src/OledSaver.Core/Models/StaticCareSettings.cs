using System.Collections.Generic;

namespace OledSaver.Core.Models;

public sealed class StaticCareSettings
{
	public bool Enabled { get; set; }

	public int IdleMinutes { get; set; } = 10;

	public int DurationSeconds { get; set; } = 20;

	public double Opacity { get; set; } = 0.08;

	public string Pattern { get; set; } = "glyphRain";

	public List<string> DisplayIds { get; set; } = new List<string>();

	public bool RegionEnabled { get; set; }

	public int RegionIdleMinutes { get; set; } = 15;

	public int RegionDurationSeconds { get; set; } = 8;

	public int RegionCooldownMinutes { get; set; } = 30;

	public double RegionOpacity { get; set; } = 0.04;
}
