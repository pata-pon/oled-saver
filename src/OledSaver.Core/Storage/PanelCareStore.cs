using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OledSaver.Core.Models;

namespace OledSaver.Core.Storage;

public sealed class PanelCareStore
{
	private readonly object _gate = new object();

	public string DirectoryPath { get; }

	public string FilePath { get; }

	public string BackupPath { get; }

	public static JsonSerializerOptions JsonOptions => SettingsStore.JsonOptions;

	public PanelCareStore(string? directory = null)
	{
		DirectoryPath = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OledSaver");
		FilePath = Path.Combine(DirectoryPath, "panelcare.json");
		BackupPath = FilePath + ".bak";
	}

	public PanelCareState Load()
	{
		string[] array = new string[2] { FilePath, BackupPath };
		foreach (string path in array)
		{
			if (!File.Exists(path))
			{
				continue;
			}
			try
			{
				PanelCareState panelCareState = JsonSerializer.Deserialize<PanelCareState>(File.ReadAllText(path), JsonOptions);
				if (panelCareState != null)
				{
					Normalize(panelCareState);
					return panelCareState;
				}
			}
			catch
			{
			}
		}
		return new PanelCareState();
	}

	public void Save(PanelCareState state)
	{
		Normalize(state);
		lock (_gate)
		{
			Directory.CreateDirectory(DirectoryPath);
			string contents = JsonSerializer.Serialize(state, JsonOptions);
			string text = FilePath + ".tmp";
			try
			{
				File.WriteAllText(text, contents);
				if (File.Exists(FilePath))
				{
					File.Copy(FilePath, BackupPath, overwrite: true);
				}
				File.Move(text, FilePath, overwrite: true);
			}
			finally
			{
				if (File.Exists(text))
				{
					try
					{
						File.Delete(text);
					}
					catch
					{
					}
				}
			}
		}
	}

	private static void Normalize(PanelCareState state)
	{
		if (state.SchemaVersion < 1)
		{
			state.SchemaVersion = 1;
		}
		if (state.Days == null)
		{
			state.Days = new List<PanelCareDay>();
		}
		state.Days = (from @group in state.Days.Where((PanelCareDay item) => !string.IsNullOrWhiteSpace(item.Date)).GroupBy((PanelCareDay item) => item.Date, StringComparer.Ordinal)
			select @group.First() into item
			orderby item.Date descending
			select item).Take(90).ToList();
		if (state.LongestStaticSeconds < 0.0)
		{
			state.LongestStaticSeconds = 0.0;
		}
	}
}
