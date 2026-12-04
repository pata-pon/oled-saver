using System.Collections.Generic;

namespace OledSaver.Ui.Screensaver;

internal static class PatternCatalog
{
	public static string DefaultId => "glyphRain";

	public static IReadOnlyList<ScreensaverPattern> CreateAll()
	{
		return new ScreensaverPattern[4]
		{
			new GlyphRainPattern(),
			new BouncingMascotPattern(),
			new FirefliesPattern(),
			new PixelAquariumPattern()
		};
	}
}
