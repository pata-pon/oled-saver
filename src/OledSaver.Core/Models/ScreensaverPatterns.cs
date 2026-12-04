using System;
using System.Collections.Generic;
using System.Linq;

namespace OledSaver.Core.Models;

/// <summary>
/// Canonical screensaver pattern identifiers and migration rules.
/// Kept in Core so settings, the controller, and the UI agree on the same list.
/// </summary>
public static class ScreensaverPatterns
{
	public const string GlyphRain = "glyphRain";
	public const string Mascot = "mascot";
	public const string Fireflies = "fireflies";
	public const string Aquarium = "aquarium";

	/// <summary>The removed pattern id that older settings files may still contain.</summary>
	private const string LegacyStarfield = "starfield";

	public static string DefaultId => GlyphRain;

	public static IReadOnlyList<string> All { get; } = new[] { GlyphRain, Mascot, Fireflies, Aquarium };

	/// <summary>
	/// Returns a known pattern id, mapping null, blank, unknown, and legacy ids
	/// (such as "starfield") to <see cref="DefaultId"/>.
	/// </summary>
	public static string Normalize(string? patternId)
	{
		if (string.IsNullOrWhiteSpace(patternId))
		{
			return DefaultId;
		}

		string candidate = patternId.Trim();
		if (string.Equals(candidate, LegacyStarfield, StringComparison.OrdinalIgnoreCase))
		{
			return DefaultId;
		}

		foreach (string known in All)
		{
			if (string.Equals(candidate, known, StringComparison.OrdinalIgnoreCase))
			{
				return known;
			}
		}

		return DefaultId;
	}

	/// <summary>
	/// Normalizes a multi-select list in order, removes duplicates, and falls back
	/// to every pattern when the list is null or empty.
	/// </summary>
	public static List<string> NormalizeList(IEnumerable<string>? patternIds)
	{
		if (patternIds == null)
		{
			return new List<string>(All);
		}

		List<string> result = new();
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		foreach (string id in patternIds)
		{
			string normalized = Normalize(id);
			if (seen.Add(normalized))
			{
				result.Add(normalized);
			}
		}

		return result.Count == 0 ? new List<string>(All) : result;
	}

	/// <summary>
	/// Indicates whether an id refers to a pattern this build can render.
	/// </summary>
	public static bool IsKnown(string? patternId) =>
		!string.IsNullOrWhiteSpace(patternId) &&
		All.Any(known => string.Equals(known, patternId.Trim(), StringComparison.OrdinalIgnoreCase));
}
