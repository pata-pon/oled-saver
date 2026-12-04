namespace OledSaver.Core.Models;

public sealed class CaptureAwarePauseSettings
{
	public bool Enabled { get; set; }

	public bool PauseOnRecordingApps { get; set; } = true;
}
