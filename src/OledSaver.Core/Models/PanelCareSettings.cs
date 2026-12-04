namespace OledSaver.Core.Models;

public sealed class PanelCareSettings
{
	public bool StaticSessionReminderEnabled { get; set; } = true;

	public int StaticSessionReminderMinutes { get; set; } = 60;

	public bool RefreshEnabled { get; set; }

	public string RefreshTime { get; set; } = "21:00";

	public int RefreshDurationSeconds { get; set; } = 60;

	public string RefreshPattern { get; set; } = "glyphRain";
}
