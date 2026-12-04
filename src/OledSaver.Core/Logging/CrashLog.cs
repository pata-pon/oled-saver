using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OledSaver.Core.Logging;

public static class CrashLog
{
	private const int MaxBreadcrumbs = 150;

	private const int MaxReports = 25;

	private static readonly object Gate = new object();

	private static readonly ConcurrentQueue<string> Breadcrumbs = new ConcurrentQueue<string>();

	private static string? _directory;

	private static string _appName = "OLED Saver";

	private static bool _initialized;

	public static string? LastReportPath { get; private set; }

	public static void Initialize(string directory, string appName = "OLED Saver")
	{
		_directory = directory;
		_appName = appName;
		_initialized = true;
		try
		{
			Directory.CreateDirectory(directory);
			CleanupOldReports(directory);
		}
		catch
		{
		}
		Breadcrumb("Crash logging initialized");
	}

	public static void Breadcrumb(string message)
	{
		try
		{
			Breadcrumbs.Enqueue($"{DateTimeOffset.Now:HH:mm:ss.fff} {message}");
			string result;
			while (Breadcrumbs.Count > 150 && Breadcrumbs.TryDequeue(out result))
			{
			}
		}
		catch
		{
		}
	}

	public static string? Write(Exception exception, string source, string? diagnostics = null, bool fatal = true)
	{
		if (!_initialized || string.IsNullOrWhiteSpace(_directory))
		{
			return null;
		}
		if (!Monitor.TryEnter(Gate, TimeSpan.FromSeconds(2L)))
		{
			TryFallback(exception, "Another crash report is already being written.");
			return null;
		}
		try
		{
			string directory = _directory;
			Directory.CreateDirectory(directory);
			string value = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss-fff");
			string text = Path.Combine(directory, $"crash-{value}-{Environment.ProcessId}.log");
			int num = 1;
			while (File.Exists(text))
			{
				text = Path.Combine(directory, $"crash-{value}-{Environment.ProcessId}-{num++}.log");
			}
			string value2 = Build(exception, source, diagnostics, fatal);
			using (FileStream fileStream = new FileStream(text, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
			{
				using StreamWriter streamWriter = new StreamWriter(fileStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				streamWriter.Write(value2);
				streamWriter.Flush();
				fileStream.Flush(flushToDisk: true);
			}
			LastReportPath = text;
			try
			{
				File.Copy(text, Path.Combine(directory, "crash-latest.log"), overwrite: true);
			}
			catch
			{
			}
			try
			{
				File.AppendAllText(Path.Combine(directory, "crash-index.log"), $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [{source}] {text}{Environment.NewLine}");
			}
			catch
			{
			}
			try
			{
				AppLog.Error("Crash report saved: " + text);
			}
			catch
			{
			}
			CleanupOldReports(directory);
			return text;
		}
		catch (Exception ex)
		{
			TryFallback(exception, ex.ToString());
			return null;
		}
		finally
		{
			Monitor.Exit(Gate);
		}
	}

	private static string Build(Exception exception, string source, string? diagnostics, bool fatal)
	{
		StringBuilder stringBuilder = new StringBuilder(16384);
		stringBuilder.AppendLine("OLED Saver crash report");
		stringBuilder.AppendLine("=======================");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
		handler.AppendLiteral("Application: ");
		handler.AppendFormatted(_appName);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(11, 1, stringBuilder2);
		handler.AppendLiteral("Generated: ");
		handler.AppendFormatted(DateTimeOffset.Now, "yyyy-MM-dd HH:mm:ss.fff zzz");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, stringBuilder2);
		handler.AppendLiteral("Generated UTC: ");
		handler.AppendFormatted(DateTimeOffset.UtcNow, "yyyy-MM-dd HH:mm:ss.fff");
		handler.AppendLiteral("Z");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder2);
		handler.AppendLiteral("Source: ");
		handler.AppendFormatted(source);
		stringBuilder6.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder2);
		handler.AppendLiteral("Fatal: ");
		handler.AppendFormatted(fatal);
		stringBuilder7.AppendLine(ref handler);
		stringBuilder.AppendLine();
		AppendProcess(stringBuilder);
		stringBuilder.AppendLine();
		AppendException(stringBuilder, exception);
		stringBuilder.AppendLine();
		AppendThread(stringBuilder);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Breadcrumbs (oldest first)");
		stringBuilder.AppendLine("--------------------------");
		if (Breadcrumbs.IsEmpty)
		{
			stringBuilder.AppendLine("(none)");
		}
		else
		{
			foreach (string breadcrumb in Breadcrumbs)
			{
				stringBuilder.AppendLine(breadcrumb);
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Diagnostics");
		stringBuilder.AppendLine("-----------");
		stringBuilder.AppendLine(string.IsNullOrWhiteSpace(diagnostics) ? "(not available)" : diagnostics);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Recent application log");
		stringBuilder.AppendLine("----------------------");
		stringBuilder.AppendLine(ReadLogTail(200));
		return stringBuilder.ToString();
	}

	private static void AppendProcess(StringBuilder builder)
	{
		builder.AppendLine("Process");
		builder.AppendLine("-------");
		StringBuilder stringBuilder = builder;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(6, 1, stringBuilder);
		handler.AppendLiteral("Name: ");
		handler.AppendFormatted(_appName);
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(5, 1, stringBuilder);
		handler.AppendLiteral("PID: ");
		handler.AppendFormatted(Environment.ProcessId);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder);
		handler.AppendLiteral("Executable: ");
		handler.AppendFormatted(Environment.ProcessPath ?? "(unknown)");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder);
		handler.AppendLiteral("Machine: ");
		handler.AppendFormatted(Environment.MachineName);
		stringBuilder5.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(6, 1, stringBuilder);
		handler.AppendLiteral("User: ");
		handler.AppendFormatted(Environment.UserName);
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(7, 2, stringBuilder);
		handler.AppendLiteral("OS: ");
		handler.AppendFormatted(RuntimeInformation.OSDescription);
		handler.AppendLiteral(" (");
		handler.AppendFormatted(RuntimeInformation.OSArchitecture);
		handler.AppendLiteral(")");
		stringBuilder7.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder8 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder);
		handler.AppendLiteral("Runtime: ");
		handler.AppendFormatted(RuntimeInformation.FrameworkDescription);
		stringBuilder8.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder9 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder);
		handler.AppendLiteral("Process architecture: ");
		handler.AppendFormatted(RuntimeInformation.ProcessArchitecture);
		stringBuilder9.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder10 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, stringBuilder);
		handler.AppendLiteral("64-bit process: ");
		handler.AppendFormatted(Environment.Is64BitProcess);
		stringBuilder10.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder11 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder);
		handler.AppendLiteral("Culture: ");
		handler.AppendFormatted(CultureInfo.CurrentCulture.Name);
		stringBuilder11.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder12 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder);
		handler.AppendLiteral("UI culture: ");
		handler.AppendFormatted(CultureInfo.CurrentUICulture.Name);
		stringBuilder12.AppendLine(ref handler);
		try
		{
			Assembly entryAssembly = Assembly.GetEntryAssembly();
			stringBuilder = builder;
			StringBuilder stringBuilder13 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder);
			handler.AppendLiteral("Assembly: ");
			handler.AppendFormatted(entryAssembly?.GetName().Name ?? "(unknown)");
			stringBuilder13.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder14 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder);
			handler.AppendLiteral("Assembly version: ");
			handler.AppendFormatted(entryAssembly?.GetName().Version?.ToString() ?? "(unknown)");
			stringBuilder14.AppendLine(ref handler);
			string value = (((object)entryAssembly == null) ? null : entryAssembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
			if (!string.IsNullOrWhiteSpace(value))
			{
				stringBuilder = builder;
				StringBuilder stringBuilder15 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(23, 1, stringBuilder);
				handler.AppendLiteral("Informational version: ");
				handler.AppendFormatted(value);
				stringBuilder15.AppendLine(ref handler);
			}
		}
		catch
		{
		}
		try
		{
			using Process process = Process.GetCurrentProcess();
			stringBuilder = builder;
			StringBuilder stringBuilder16 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder);
			handler.AppendLiteral("Started: ");
			handler.AppendFormatted(process.StartTime, "yyyy-MM-dd HH:mm:ss.fff");
			stringBuilder16.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder17 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder);
			handler.AppendLiteral("Uptime: ");
			handler.AppendFormatted(DateTime.Now - process.StartTime, "hh\\:mm\\:ss");
			stringBuilder17.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder18 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, stringBuilder);
			handler.AppendLiteral("Working set: ");
			handler.AppendFormatted(process.WorkingSet64 / 1048576);
			handler.AppendLiteral(" MB");
			stringBuilder18.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder19 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder);
			handler.AppendLiteral("Threads: ");
			handler.AppendFormatted(process.Threads.Count);
			stringBuilder19.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder20 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder);
			handler.AppendLiteral("Handles: ");
			handler.AppendFormatted(process.HandleCount);
			stringBuilder20.AppendLine(ref handler);
		}
		catch (Exception ex)
		{
			stringBuilder = builder;
			StringBuilder stringBuilder21 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("Process metrics unavailable: ");
			handler.AppendFormatted(ex.Message);
			stringBuilder21.AppendLine(ref handler);
		}
	}

	private static void AppendException(StringBuilder builder, Exception exception)
	{
		builder.AppendLine("Exception");
		builder.AppendLine("---------");
		AppendExceptionCore(builder, exception, 0);
		builder.AppendLine();
		builder.AppendLine("Full exception:");
		builder.AppendLine(exception.ToString());
	}

	private static void AppendExceptionCore(StringBuilder builder, Exception exception, int depth)
	{
		string value = new string(' ', depth * 2);
		StringBuilder stringBuilder = builder;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(6, 2, stringBuilder);
		handler.AppendFormatted(value);
		handler.AppendLiteral("Type: ");
		handler.AppendFormatted(exception.GetType().FullName);
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(9, 2, stringBuilder);
		handler.AppendFormatted(value);
		handler.AppendLiteral("Message: ");
		handler.AppendFormatted(exception.Message);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = builder;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(11, 2, stringBuilder);
		handler.AppendFormatted(value);
		handler.AppendLiteral("HResult: 0x");
		handler.AppendFormatted(exception.HResult, "X8");
		stringBuilder4.AppendLine(ref handler);
		try
		{
			stringBuilder = builder;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder);
			handler.AppendFormatted(value);
			handler.AppendLiteral("Source: ");
			handler.AppendFormatted(exception.Source ?? "(unknown)");
			stringBuilder5.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder);
			handler.AppendFormatted(value);
			handler.AppendLiteral("Target: ");
			handler.AppendFormatted(exception.TargetSite?.ToString() ?? "(unknown)");
			stringBuilder6.AppendLine(ref handler);
		}
		catch
		{
		}
		try
		{
			if (exception.Data.Count > 0)
			{
				stringBuilder = builder;
				StringBuilder stringBuilder7 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(5, 1, stringBuilder);
				handler.AppendFormatted(value);
				handler.AppendLiteral("Data:");
				stringBuilder7.AppendLine(ref handler);
				foreach (object key in exception.Data.Keys)
				{
					stringBuilder = builder;
					StringBuilder stringBuilder8 = stringBuilder;
					handler = new StringBuilder.AppendInterpolatedStringHandler(5, 3, stringBuilder);
					handler.AppendFormatted(value);
					handler.AppendLiteral("  ");
					handler.AppendFormatted<object>(key);
					handler.AppendLiteral(" = ");
					handler.AppendFormatted<object>(exception.Data[key]);
					stringBuilder8.AppendLine(ref handler);
				}
			}
		}
		catch
		{
		}
		if (!string.IsNullOrWhiteSpace(exception.StackTrace))
		{
			stringBuilder = builder;
			StringBuilder stringBuilder9 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder);
			handler.AppendFormatted(value);
			handler.AppendLiteral("Stack trace:");
			stringBuilder9.AppendLine(ref handler);
			string[] array = exception.StackTrace.Split('\n');
			foreach (string text in array)
			{
				stringBuilder = builder;
				StringBuilder stringBuilder10 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(2, 2, stringBuilder);
				handler.AppendFormatted(value);
				handler.AppendLiteral("  ");
				handler.AppendFormatted(text.TrimEnd());
				stringBuilder10.AppendLine(ref handler);
			}
		}
		if (exception is AggregateException ex)
		{
			int num = 0;
			foreach (Exception innerException in ex.InnerExceptions)
			{
				stringBuilder = builder;
				StringBuilder stringBuilder11 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(18, 2, stringBuilder);
				handler.AppendFormatted(value);
				handler.AppendLiteral("Aggregate inner #");
				handler.AppendFormatted(num++);
				handler.AppendLiteral(":");
				stringBuilder11.AppendLine(ref handler);
				AppendExceptionCore(builder, innerException, depth + 1);
			}
		}
		else if (exception is ReflectionTypeLoadException ex2)
		{
			int num2 = 0;
			Exception[] loaderExceptions = ex2.LoaderExceptions;
			foreach (Exception ex3 in loaderExceptions)
			{
				if (ex3 != null)
				{
					stringBuilder = builder;
					StringBuilder stringBuilder12 = stringBuilder;
					handler = new StringBuilder.AppendInterpolatedStringHandler(15, 2, stringBuilder);
					handler.AppendFormatted(value);
					handler.AppendLiteral("Loader inner #");
					handler.AppendFormatted(num2++);
					handler.AppendLiteral(":");
					stringBuilder12.AppendLine(ref handler);
					AppendExceptionCore(builder, ex3, depth + 1);
				}
			}
		}
		if (exception.InnerException != null && depth < 8)
		{
			stringBuilder = builder;
			StringBuilder stringBuilder13 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, stringBuilder);
			handler.AppendFormatted(value);
			handler.AppendLiteral("Inner exception:");
			stringBuilder13.AppendLine(ref handler);
			AppendExceptionCore(builder, exception.InnerException, depth + 1);
		}
	}

	private static void AppendThread(StringBuilder builder)
	{
		builder.AppendLine("Thread");
		builder.AppendLine("------");
		try
		{
			Thread currentThread = Thread.CurrentThread;
			StringBuilder stringBuilder = builder;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder);
			handler.AppendLiteral("Managed id: ");
			handler.AppendFormatted(currentThread.ManagedThreadId);
			stringBuilder2.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(6, 1, stringBuilder);
			handler.AppendLiteral("Name: ");
			handler.AppendFormatted(currentThread.Name ?? "(unnamed)");
			stringBuilder3.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(11, 1, stringBuilder);
			handler.AppendLiteral("Apartment: ");
			handler.AppendFormatted(currentThread.GetApartmentState());
			stringBuilder4.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder);
			handler.AppendLiteral("Background: ");
			handler.AppendFormatted(currentThread.IsBackground);
			stringBuilder5.AppendLine(ref handler);
			stringBuilder = builder;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
			handler.AppendLiteral("Thread pool: ");
			handler.AppendFormatted(currentThread.IsThreadPoolThread);
			stringBuilder6.AppendLine(ref handler);
		}
		catch
		{
		}
	}

	private static string ReadLogTail(int lineCount)
	{
		string filePath = AppLog.FilePath;
		if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
		{
			return "(application log not available)";
		}
		try
		{
			Queue<string> queue = new Queue<string>(lineCount);
			foreach (string item in File.ReadLines(filePath))
			{
				queue.Enqueue(item);
				if (queue.Count > lineCount)
				{
					queue.Dequeue();
				}
			}
			return (queue.Count == 0) ? "(application log is empty)" : string.Join(Environment.NewLine, queue);
		}
		catch (Exception ex)
		{
			return "(could not read application log: " + ex.Message + ")";
		}
	}

	private static void CleanupOldReports(string directory)
	{
		try
		{
			string[] array = (from text in Directory.GetFiles(directory, "crash-*.log")
				where !text.EndsWith("crash-latest.log", StringComparison.OrdinalIgnoreCase) && !text.EndsWith("crash-index.log", StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(text).StartsWith("crash-write-failure-", StringComparison.OrdinalIgnoreCase)
				select text).OrderByDescending(File.GetLastWriteTimeUtc).Skip(25).ToArray();
			foreach (string path in array)
			{
				try
				{
					File.Delete(path);
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
	}

	private static void TryFallback(Exception original, string writerError)
	{
		try
		{
			string? obj = _directory ?? Path.Combine(Path.GetTempPath(), "OledSaver");
			Directory.CreateDirectory(obj);
			File.WriteAllText(Path.Combine(obj, $"crash-write-failure-{DateTimeOffset.Now:yyyyMMdd-HHmmss-fff}.log"), "OLED Saver could not write a full crash report." + Environment.NewLine + Environment.NewLine + "Original failure:" + Environment.NewLine + original?.ToString() + Environment.NewLine + Environment.NewLine + "Report writer failure:" + Environment.NewLine + writerError + Environment.NewLine);
		}
		catch
		{
		}
	}
}
