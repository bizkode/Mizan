using Mizan.Core.Common;

namespace Mizan.SelfCheck;

/// <summary>A tiny test runner: each check is a named action; a thrown exception means it failed.</summary>
static class Check
{
    static int passed, failed;
    static readonly List<string> failures = new();

    public static void Run(string name, Action body)
    {
        try { body(); passed++; Console.WriteLine("  ok    " + name); }
        catch (Exception ex)
        {
            failed++;
            string msg = name + " -> " + ex.GetType().Name + ": " + ex.Message;
            failures.Add(msg);
            Console.WriteLine("  FAIL  " + msg);
        }
    }

    public static void Section(string title) => Console.WriteLine(Environment.NewLine + title);

    public static int Finish()
    {
        Console.WriteLine();
        Console.WriteLine($"{passed} passed, {failed} failed");
        foreach (string f in failures) Console.WriteLine("  - " + f);
        return failed == 0 ? 0 : 1;
    }
}

static class Assert
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition) throw new Exception(message ?? "expected true");
    }

    public static void False(bool condition, string? message = null) => True(!condition, message ?? "expected false");

    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception((message == null ? "" : message + ": ") + $"expected [{expected}] but was [{actual}]");
    }

    /// <summary>Two lists hold the same items in the same order.</summary>
    public static void Same<T>(IEnumerable<T> expected, IEnumerable<T> actual, string? message = null)
    {
        var e = expected.ToList(); var a = actual.ToList();
        if (!e.SequenceEqual(a))
            throw new Exception((message == null ? "" : message + ": ") + $"expected [{string.Join(", ", e)}] but was [{string.Join(", ", a)}]");
    }

    public static void Near(double expected, double actual, double tolerance = 0.0001) =>
        True(Math.Abs(expected - actual) <= tolerance, $"expected {expected} but was {actual}");

    /// <summary>The action must raise a business-rule error with exactly this translation key.</summary>
    public static void Rule(string code, Action action)
    {
        try { action(); }
        catch (BusinessRuleException ex)
        {
            if (ex.Code != code) throw new Exception($"expected rule [{code}] but got [{ex.Code}]");
            return;
        }
        throw new Exception($"expected rule [{code}] but nothing was raised");
    }

    public static void Contains(string needle, string haystack) =>
        True(haystack.Contains(needle, StringComparison.Ordinal), $"[{needle}] not found in [{(haystack.Length > 200 ? haystack.Substring(0, 200) + "..." : haystack)}]");

    /// <summary>The action must throw, and the error text must contain this fragment.</summary>
    public static void Throws(string messagePart, Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            if (ex.Message.Contains(messagePart, StringComparison.OrdinalIgnoreCase)) return;
            throw new Exception($"expected an error containing [{messagePart}] but got [{ex.Message}]");
        }
        throw new Exception($"expected an error containing [{messagePart}] but nothing was raised");
    }

    public static void NotEqualText(string a, string b) => True(a != b, $"both texts are [{a}]");

    public static void NotContains(string needle, string haystack) =>
        True(!haystack.Contains(needle, StringComparison.OrdinalIgnoreCase), $"[{needle}] must not appear");
}
