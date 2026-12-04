using System;
using System.Collections.Generic;

namespace OledSaver.Core.Models;

public sealed class PanelCareDay
{
	public string Date { get; set; } = string.Empty;

	public double ActiveSeconds { get; set; }

	public Dictionary<string, double> DisplaySeconds { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
}
