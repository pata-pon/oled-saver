using System.Collections.Generic;
using OledSaver.Core.Models;

namespace OledSaver.Ui.Screensaver;

internal static class PatternCatalog
{
	public static string DefaultId => ScreensaverPatterns.DefaultId;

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
