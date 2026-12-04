using System.Collections.Generic;
using System.Globalization;

namespace OledSaver.Tests;

internal sealed class TestFailureException(string message) : Exception(message);

internal static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new TestFailureException(message);
        }
    }

    public static void False(bool condition, string message)
    {
        True(!condition, message);
    }

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new TestFailureException($"{message}. Expected: {Format(expected)} Actual: {Format(actual)}");
        }
    }

    public static void NotNull<T>(T? value, string message) where T : class
    {
        if (value is null)
        {
            throw new TestFailureException($"{message}. Expected non-null value.");
        }
    }

    public static void Null<T>(T? value, string message) where T : class
    {
        if (value is not null)
        {
            throw new TestFailureException($"{message}. Expected null, got {Format(value)}.");
        }
    }

    public static void Throws<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new TestFailureException($"{message}. Expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }

        throw new TestFailureException($"{message}. Expected {typeof(TException).Name}, but no exception was thrown.");
    }

    public static void InRange(double actual, double min, double max, string message)
    {
        if (actual < min || actual > max)
        {
            throw new TestFailureException($"{message}. Expected in [{Format(min)}, {Format(max)}], actual {Format(actual)}.");
        }
    }

    private static string Format<T>(T value)
    {
        return value switch
        {
            null => "<null>",
            string s => "\"" + s + "\"",
            double d => d.ToString("G17", CultureInfo.InvariantCulture),
            float f => f.ToString("G9", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "<null>"
        };
    }
}

internal sealed record TestCase(string Name, Action Run);

internal static class TestRunner
{
    public static int Run(IEnumerable<TestCase> tests)
    {
        int passed = 0;
        int failed = 0;

        foreach (TestCase test in tests)
        {
            try
            {
                test.Run();
                passed++;
                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception ex)
            {
                failed++;
                string detail = ex is TestFailureException ? ex.Message : $"{ex.GetType().Name}: {ex.Message}";
                Console.WriteLine($"FAIL {test.Name}");
                Console.WriteLine($"  {detail}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Passed: {passed}  Failed: {failed}");
        return failed == 0 ? 0 : 1;
    }
}
