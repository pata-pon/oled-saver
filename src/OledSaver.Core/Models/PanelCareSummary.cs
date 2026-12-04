namespace OledSaver.Core.Models;

public sealed class PanelCareSummary
{
	public double ActiveHoursThisWeek { get; init; }

	public double LongestStaticMinutes { get; init; }

	public int CareScore { get; init; }

	public string ScoreLabel { get; init; } = string.Empty;

	public string? LastRefreshDate { get; init; }
}
