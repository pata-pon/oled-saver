using System;
using System.IO;
using Microsoft.Win32;

namespace OledSaver.Windows;

public sealed class StartupRegistration
{
	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string ValueName = "OledSaver";

	public bool IsEnabled()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: false);
			return registryKey?.GetValue("OledSaver") is string value && !string.IsNullOrWhiteSpace(value);
		}
		catch
		{
			return false;
		}
	}

	public bool TrySet(bool enabled, out string? error)
	{
		error = null;
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			if (!enabled)
			{
				registryKey.DeleteValue("OledSaver", throwOnMissingValue: false);
				return true;
			}
			string value = BuildCommand();
			if (string.IsNullOrWhiteSpace(value))
			{
				error = "The application path could not be determined.";
				return false;
			}
			registryKey.SetValue("OledSaver", value, RegistryValueKind.String);
			return true;
		}
		catch (Exception ex)
		{
			error = "Could not update the Windows startup entry: " + ex.Message;
			return false;
		}
	}

	public bool PointsAtCurrentExecutable()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: false);
			return registryKey?.GetValue("OledSaver") is string a && string.Equals(a, BuildCommand(), StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	private static string BuildCommand()
	{
		string processPath = Environment.ProcessPath;
		if (string.IsNullOrWhiteSpace(processPath))
		{
			return string.Empty;
		}
		if (string.Equals(Path.GetFileName(processPath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			if (commandLineArgs.Length == 0 || string.IsNullOrWhiteSpace(commandLineArgs[0]))
			{
				return string.Empty;
			}
			return $"\"{processPath}\" \"{commandLineArgs[0]}\"";
		}
		return "\"" + processPath + "\"";
	}
}
