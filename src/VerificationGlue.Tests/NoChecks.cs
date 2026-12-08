using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using VerificationGlue.Mocks;

namespace VerificationGlue.Tests;

/// <summary>
/// Counts the checks of one attempt. The runner sets it as <see cref="CheckReports.Listener"/> and
/// <see cref="CallCheckReports.Listener"/> on the flow of the test method, so a check in the constructor,
/// <see cref="IAsyncInitializer"/>, middleware, a listener, a scope or a cleanup does not count.
/// </summary>
internal sealed class CheckCounter : ICheckListener, ICallCheckListener
{
    private int _count;

    /// <summary>The checks that ran so far.</summary>
    public int Count => Volatile.Read(ref _count);

    public void CheckRan(string? file, int line) => Interlocked.Increment(ref _count);

    public void CallCheckRan() => Interlocked.Increment(ref _count);

    /// <summary>Sets this counter on the calling flow until the returned value is disposed.</summary>
    public Listening Listen()
    {
        CheckReports.Listener = this;
        CallCheckReports.Listener = this;
        return default;
    }

    /// <summary>Clears both listeners of the flow that set them.</summary>
    public readonly struct Listening : IDisposable
    {
        public void Dispose()
        {
            CheckReports.Listener = null;
            CallCheckReports.Listener = null;
        }
    }
}

/// <summary>
/// The mark of docs/design/empty-and-flaky-tests.md on a test that passed and whose last attempt ran no check:
/// the first line of its output, and the warning at the end of the run that names each such test.
/// </summary>
internal sealed class NoChecks
{
    /// <summary>The first line of the output of a marked test, after the line on its attempts.</summary>
    public const string Line = "Ran no check.";

    private const int ListedTestLimit = 20;

    private readonly List<string> _names = [];

    /// <summary>The number of tests marked so far.</summary>
    public int Count
    {
        get
        {
            lock (_names)
            {
                return _names.Count;
            }
        }
    }

    /// <summary>True when <paramref name="outcome"/> is the result of a test that passed with no check and allows none.</summary>
    public static bool Marks(TestDescriptor test, TestOutcome outcome) =>
        !test.AllowNoChecks && !outcome.IsSuperseded && outcome.SkipReason is null && outcome.Failures.Count == 0 && outcome.Checks == 0;

    /// <summary>
    /// <paramref name="outcome"/> with <see cref="Line"/> at the start of its output, or after the first line when the
    /// test has attempts, and counts the test. Returns <paramref name="outcome"/> when it is not marked.
    /// </summary>
    public TestOutcome Mark(TestDescriptor test, TestOutcome outcome)
    {
        if (!Marks(test, outcome))
        {
            return outcome;
        }

        lock (_names)
        {
            _names.Add(test.TypeName + "." + test.DisplayName);
        }

        var text = outcome.Output.Text;
        var end = outcome.Attempt > 0 ? text.IndexOf('\n') : -1;
        var marked = end < 0
            ? Line + "\n" + text
            : text[..(end + 1)] + Line + "\n" + text[(end + 1)..];

        var output = new TestOutput();
        output.Write(marked, error: false);
        if (outcome.Output.Error is { Length: > 0 } error)
        {
            output.Write(error, error: true);
        }

        foreach (var file in outcome.Output.Files)
        {
            output.Add(file);
        }

        output.End();
        return outcome with { Output = output };
    }

    /// <summary>
    /// The warning at the end of the run, such as <c>2 tests passed and ran no check: OrderTests.Opens, StartupTests.Starts.</c>,
    /// or null when no test was marked. It names up to 20 tests, by class and display name in ordinal order.
    /// </summary>
    public string? Warning()
    {
        string[] names;
        lock (_names)
        {
            names = [.. _names];
        }

        if (names.Length == 0)
        {
            return null;
        }

        Array.Sort(names, StringComparer.Ordinal);
        var text = new StringBuilder(FailureRecord.More(names.Length, "test", "tests")).Append(" passed and ran no check: ");
        var listed = Math.Min(names.Length, ListedTestLimit);
        text.AppendJoin(", ", names.Take(listed));
        if (names.Length > listed)
        {
            text.Append(", and ").Append(names.Length - listed).Append(" more");
        }

        return text.Append('.').ToString();
    }
}
