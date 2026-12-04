using System.Collections.Generic;

namespace OledSaver.Core.Models;

public sealed class PanelCareState
{
	public int SchemaVersion { get; set; } = 1;

	public List<PanelCareDay> Days { get; set; } = new List<PanelCareDay>();

	public double LongestStaticSeconds { get; set; }

	public string? LastRefreshDate { get; set; }
}
