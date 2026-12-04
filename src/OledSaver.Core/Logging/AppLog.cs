using System;
using System.IO;

namespace OledSaver.Core.Logging;

public static class AppLog
{
	private static readonly object Gate = new object();

	private static string? _path;

	public static bool Enabled { get; set; }

	public static string? FilePath => _path;

	public static void Initialize(string? path)
	{
		_path = path;
	}

	public static void Info(string message)
	{
		Write("INFO", message);
	}

	public static void Error(string message)
	{
		Write("ERROR", message);
	}

	public static void Error(string message, Exception exception)
	{
		Write("ERROR", $"{message}: {exception}");
	}

	private static void Write(string level, string message)
	{
		if (!Enabled || string.IsNullOrWhiteSpace(_path))
		{
			return;
		}
		try
		{
			lock (Gate)
			{
				string directoryName = Path.GetDirectoryName(_path);
				if (!string.IsNullOrWhiteSpace(directoryName))
				{
					Directory.CreateDirectory(directoryName);
				}
				if (File.Exists(_path) && new FileInfo(_path).Length > 524288)
				{
					File.Move(_path, _path + ".old", overwrite: true);
				}
				File.AppendAllText(_path, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [{level}] {message}{Environment.NewLine}");
			}
		}
		catch
		{
		}
	}
}
