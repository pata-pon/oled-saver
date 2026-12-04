namespace OledSaver.Core.Models;

public sealed class ProcessProfile
{
	public string ProcessName { get; set; } = string.Empty;

	public ProcessProfileAction Action { get; set; }

	public int LevelPercent { get; set; } = 50;

	public bool ApplyToAllDisplays { get; set; }

	public ProcessProfile Clone()
	{
		return new ProcessProfile
		{
			ProcessName = ProcessName,
			Action = Action,
			LevelPercent = LevelPercent,
			ApplyToAllDisplays = ApplyToAllDisplays
		};
	}
}
