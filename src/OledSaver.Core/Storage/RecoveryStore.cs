using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using OledSaver.Core.Models;

namespace OledSaver.Core.Storage;

public sealed class RecoveryStore
{
	private readonly object _gate = new object();

	public string DirectoryPath { get; }

	public string FilePath { get; }

	public bool Exists => File.Exists(FilePath);

	public RecoveryStore(string? directory = null)
	{
		DirectoryPath = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OledSaver");
		FilePath = Path.Combine(DirectoryPath, "recovery.json");
	}

	public RecoveryState? Load(out string? warning)
	{
		warning = null;
		if (!File.Exists(FilePath))
		{
			return null;
		}
		try
		{
			RecoveryState recoveryState = JsonSerializer.Deserialize<RecoveryState>(File.ReadAllText(FilePath), SettingsStore.JsonOptions);
			if (recoveryState == null)
			{
				warning = "Recovery file was empty.";
				return null;
			}
			RecoveryState recoveryState2 = recoveryState;
			if (recoveryState2.Gamma == null)
			{
				List<GammaRecovery> list = (recoveryState2.Gamma = new List<GammaRecovery>());
			}
			recoveryState2 = recoveryState;
			if (recoveryState2.Hardware == null)
			{
				List<HardwareRecovery> list3 = (recoveryState2.Hardware = new List<HardwareRecovery>());
			}
			return recoveryState;
		}
		catch (Exception ex)
		{
			warning = "Could not read recovery file: " + ex.Message;
			return null;
		}
	}

	public void Save(RecoveryState state)
	{
		lock (_gate)
		{
			Directory.CreateDirectory(DirectoryPath);
			string contents = JsonSerializer.Serialize(state, SettingsStore.JsonOptions);
			string text = FilePath + ".tmp";
			try
			{
				File.WriteAllText(text, contents);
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

	public void Delete()
	{
		lock (_gate)
		{
			try
			{
				if (File.Exists(FilePath))
				{
					File.Delete(FilePath);
				}
			}
			catch
			{
			}
		}
	}
}
