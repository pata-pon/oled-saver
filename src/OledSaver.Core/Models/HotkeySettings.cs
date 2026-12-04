namespace OledSaver.Core.Models;

public sealed class HotkeySettings
{
	public bool Enabled { get; set; }

	public string DimDown { get; set; } = "Ctrl+Alt+Down";

	public string DimUp { get; set; } = "Ctrl+Alt+Up";

	public string Toggle { get; set; } = "Ctrl+Alt+D";

	public string Reset { get; set; } = "Ctrl+Alt+Shift+R";

	public HotkeySettings Clone()
	{
		return new HotkeySettings
		{
			Enabled = Enabled,
			DimDown = DimDown,
			DimUp = DimUp,
			Toggle = Toggle,
			Reset = Reset
		};
	}
}
