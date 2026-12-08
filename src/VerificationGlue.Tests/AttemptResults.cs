using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace VerificationGlue.Tests;

/// <summary>
/// The rules of docs/design/time-limits-and-attempts.md for the attempts that <see cref="RetryAttribute"/>
/// and <see cref="RepeatAttribute"/> start: when another attempt starts, and what the test's result says.
/// </summary>
internal static class AttemptResults
{
    /// <summary>
    /// True when another attempt follows <paramref name="outcome"/>: <c>[Retry]</c> after a failure and
    /// <c>[Repeat]</c> after a pass, while attempts are left. No attempt follows a skip, code left running
    /// after a time limit, a cancelled run, or a class or assembly scope that failed.
    /// </summary>
    public static bool StartsAnother(TestDescriptor test, TestOutcome outcome, int attempt, CancellationToken run) =>
        attempt < test.MaxAttempts &&
        !run.IsCancellationRequested &&
        outcome.SkipReason is null &&
        !outcome.IsStillRunning &&
        !outcome.Failures.Any(failure => failure is TestScopeException) &&
        (test.Repeat > 0 ? outcome.Failures.Count == 0 : outcome.Failures.Count > 0);

    /// <summary>
    /// The test's result: the last attempt, with output that starts with one line on how the attempts went,
    /// then each earlier attempt's failures, then each attempt's output under its number. A skip after a
    /// failed attempt is reported as that failure. A result that passed after a failed attempt keeps that attempt
    /// as <see cref="TestOutcome.LastFailed"/>.
    /// </summary>
    public static TestOutcome Result(TestDescriptor test, IReadOnlyList<TestOutcome> attempts)
    {
        var last = attempts[^1];
        var max = test.MaxAttempts;
        var number = last.Attempt;
        var failures = last.Failures;
        var record = last.Record;
        var child = last.Child;
        var skip = last.SkipReason;
        string summary;
        if (skip is not null && attempts.LastOrDefault(attempt => attempt.Failures.Count > 0) is { } failed)
        {
            failures = failed.Failures;
            record = failed.Record;
            child = failed.Child;
            skip = null;
            summary = $"Failed on attempt {failed.Attempt} of {max}. Attempt {number} skipped, so no other attempt started.";
        }
        else if (skip is not null)
        {
            summary = $"Skipped on attempt {number} of {max}.";
        }
        else if (failures.Count == 0)
        {
            summary = test.Repeat > 0 && number == max ? $"Passed each of {max} attempts." : $"Passed on attempt {number} of {max}.";
        }
        else if (test.Repeat > 0)
        {
            summary = $"Failed on attempt {number} of {max}." + (number switch
            {
                1 => "",
                2 => " Attempt 1 passed.",
                _ => $" Attempts 1 to {number - 1} passed.",
            });
        }
        else if (number == max)
        {
            summary = $"Failed on each of {max} attempts.";
        }
        else
        {
            summary = $"Failed on attempt {number} of {max}." + (
                last.IsStillRunning ? " No other attempt started, because its code is still running."
                : last.Failures.Any(failure => failure is TestScopeException) ? " No other attempt started, because its class or assembly scope failed."
                : " No other attempt started, because the run was cancelled.");
        }

        var text = new StringBuilder(summary);
        foreach (var attempt in attempts)
        {
            if (attempt != last && attempt.Failures.Count > 0)
            {
                text.Append("\n\nAttempt ").Append(attempt.Attempt).Append(" failed:\n").Append(Describe(attempt.Failures));
            }
        }

        var error = new StringBuilder();
        var output = new TestOutput();
        foreach (var attempt in attempts)
        {
            if (attempt.Output.Text.TrimEnd('\n') is { Length: > 0 } written)
            {
                text.Append("\n\nOutput of attempt ").Append(attempt.Attempt).Append(":\n").Append(written);
            }

            if (attempt.Output.Error.TrimEnd('\n') is { Length: > 0 } errorWritten)
            {
                error.Append(error.Length == 0 ? "" : "\n\n").Append("Attempt ").Append(attempt.Attempt).Append(":\n").Append(errorWritten);
            }

            foreach (var file in attempt.Output.Files)
            {
                output.Add(file);
            }
        }

        output.Write(text.Append('\n').ToString(), error: false);
        if (error.Length > 0)
        {
            output.Write(error.Append('\n').ToString(), error: true);
        }

        var lastFailed = failures.Count == 0 && skip is null ? attempts.LastOrDefault(attempt => attempt.Failures.Count > 0) : null;
        return last with { Failures = failures, SkipReason = skip, Output = output, Record = record, Child = child, LastFailed = lastFailed };
    }

    /// <summary>The failures of one attempt as its result's message gives them.</summary>
    private static string Describe(IReadOnlyList<Exception> failures)
    {
        var failure = failures.Count == 1 ? failures[0] : new TestFailuresException(failures);
        return failures[0].FailureTypeName() + ": " + failure.Message;
    }
}
