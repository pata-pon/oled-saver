namespace OledSaver.Core.Models;

public sealed class ScheduleSettings
{
	public bool Enabled { get; set; }

	public string Mode { get; set; } = "fixed";

	public string StartTime { get; set; } = "23:00";

	public string EndTime { get; set; } = "07:00";

	public int TransitionMinutes { get; set; } = 45;

	public int LevelPercent { get; set; } = 80;

	public double Latitude { get; set; } = 40.0;

	public double Longitude { get; set; } = -74.0;

	public bool WarmthEnabled { get; set; }

	public int WarmthK { get; set; } = 3000;
}
