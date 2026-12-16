using System.Diagnostics;

namespace NuttX.Typed.Tests;

internal sealed class AssertionFailedException : Exception
{
    public AssertionFailedException(string message)
        : base(message)
    {
    }
}

internal static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new AssertionFailedException(message);
        }
    }

    public static void False(bool condition, string message)
    {
        if (condition)
        {
            throw new AssertionFailedException(message);
        }
    }

    public static void Equal<T>(T expected, T actual, string? context = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            string prefix = string.IsNullOrEmpty(context) ? string.Empty : $"{context}: ";
            throw new AssertionFailedException($"{prefix}expected <{expected}>, got <{actual}>.");
        }
    }

    public static void NotEqual<T>(T notExpected, T actual, string? context = null)
    {
        if (EqualityComparer<T>.Default.Equals(notExpected, actual))
        {
            string prefix = string.IsNullOrEmpty(context) ? string.Empty : $"{context}: ";
            throw new AssertionFailedException($"{prefix}did not expect <{actual}>.");
        }
    }

    public static void NotNull<T>(T? value, string? context = null) where T : class
    {
        if (value is null)
        {
            string prefix = string.IsNullOrEmpty(context) ? string.Empty : $"{context}: ";
            throw new AssertionFailedException($"{prefix}expected non-null value.");
        }
    }

    public static void Null<T>(T? value, string? context = null) where T : class
    {
        if (value is not null)
        {
            string prefix = string.IsNullOrEmpty(context) ? string.Empty : $"{context}: ";
            throw new AssertionFailedException($"{prefix}expected null, got <{value}>.");
        }
    }

    public static TException Throws<TException>(Action action, string? context = null)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException ex)
        {
            return ex;
        }
        catch (Exception ex)
        {
            string prefix = string.IsNullOrEmpty(context) ? string.Empty : $"{context}: ";
            throw new AssertionFailedException(
                $"{prefix}expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }

        string msgPrefix = string.IsNullOrEmpty(context) ? string.Empty : $"{context}: ";
        throw new AssertionFailedException($"{msgPrefix}expected {typeof(TException).Name}, but no exception was thrown.");
    }
}

internal sealed class TestRunner
{
    private readonly List<(string Suite, string Name, string Error)> _failures = new();
    private int _passed;

    public int Passed => _passed;

    public int Failed => _failures.Count;

    public int Total => _passed + _failures.Count;

    public void Run(string suite, string name, Action body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            body();
            sw.Stop();
            _passed++;
            Console.WriteLine($"  [PASS] {suite}.{name} ({sw.ElapsedMilliseconds}ms)");
        }
        catch (Exception ex)
        {
            sw.Stop();
            _failures.Add((suite, name, ex.Message));
            Console.Error.WriteLine($"  [FAIL] {suite}.{name} ({sw.ElapsedMilliseconds}ms): {ex.Message}");
        }
    }

    public void PrintSummary()
    {
        Console.WriteLine();
        Console.WriteLine($"=== Summary: {Passed}/{Total} passed, {Failed} failed ===");
        if (_failures.Count > 0)
        {
            Console.Error.WriteLine("Failures:");
            foreach (var (suite, name, error) in _failures)
            {
                Console.Error.WriteLine($"  - {suite}.{name}: {error}");
            }
        }
    }
}
