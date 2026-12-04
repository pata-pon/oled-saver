namespace OledSaver.Core.Models;

public sealed class DisplaySettings
{
	public string Id { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	public bool Enabled { get; set; } = true;

	public DisplayMode Mode { get; set; }

	public int ExtraDimPercent { get; set; }

	public DisplaySettings Clone()
	{
		return new DisplaySettings
		{
			Id = Id,
			Name = Name,
			Enabled = Enabled,
			Mode = Mode,
			ExtraDimPercent = ExtraDimPercent
		};
	}
}
