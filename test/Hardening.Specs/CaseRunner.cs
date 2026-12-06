using System.Text.RegularExpressions;
using VerificationGlue;

namespace Hardening.Specs;

/// <summary>What one run showed: its outcome, the probe's trace and final state, and the probe calls it skipped.</summary>
public sealed record Observation(string Outcome, IReadOnlyList<string> Trace, string State, IReadOnlyList<int> Skipped)
{
    public override string ToString() =>
        $"outcome {Outcome}, trace [{string.Join(", ", Trace)}], {State}, skipped [{string.Join(", ", Skipped)}]";
}

public enum Classification
{
    /// <summary>The form kept plain C# behavior.</summary>
    Passed,

    Mismatch,
}

/// <summary>
/// The comparison of one form of one expression with the plain C# baseline. <see cref="MismatchKind"/>
/// is outcome, trace, state, skipped or message, or null when they all match.
/// </summary>
public sealed record FormResult(
    ExpressionCase Case,
    Form Form,
    Observation Baseline,
    Observation Actual,
    string? Message,
    string? MismatchKind,
    string? Detail)
{
    public Classification Classification => MismatchKind is not null ? Classification.Mismatch : Classification.Passed;
}

public static class CaseRunner
{
    /// <summary>
    /// Compiles <paramref name="cases"/> in one batch and compares every form of each with its baseline.
    /// <paramref name="assertedText"/> changes the expression inside the assertions only, which lets a
    /// spec check that the comparison finds a change to evaluation.
    /// </summary>
    public static async Task<IReadOnlyList<FormResult>> RunAsync(
        IReadOnlyList<ExpressionCase> cases,
        Func<string, string>? assertedText = null)
    {
        var source = new CaseSource(cases, assertedText);
        using var batch = CaseCompiler.Compile(source);
        var results = new List<FormResult>();
        foreach (var expression in cases)
        {
            var baselines = new Dictionary<string, Observation>();
            foreach (var form in Forms.All)
            {
                var shape = Forms.Baseline(form);
                if (!baselines.TryGetValue(shape, out var baseline))
                {
                    baseline = baselines[shape] = await RunBaselineAsync(batch, expression, shape);
                }

                results.Add(await RunFormAsync(batch, expression, form, baseline, assertedText?.Invoke(expression.Text) ?? expression.Text));
            }
        }

        return results;
    }

    private static async Task<Observation> RunBaselineAsync(CompiledBatch batch, ExpressionCase expression, string shape)
    {
        var probe = new Probe();
        Exception? thrown = null;
        try
        {
            await Invoke(batch.Baseline(expression.Name, shape, expression.IsAsync), probe);
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        return Observe(expression, probe, Outcome(thrown, probe.Failures));
    }

    private static async Task<FormResult> RunFormAsync(CompiledBatch batch, ExpressionCase expression, Form form, Observation baseline, string asserted)
    {
        var probe = new Probe();
        var check = Forms.IsCheck(form);
        var scope = check ? VerifyScope.Begin() : null;
        var failures = 0;
        Exception? thrown = null;
        string? message = null;
        try
        {
            await Invoke(batch.Form(expression.Name, form, expression.IsAsync), probe);
        }
        catch (VerifyException exception) when (!check)
        {
            failures = 1;
            message = exception.Message;
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        if (scope is not null)
        {
            var recorded = scope.Failures;
            try
            {
                scope.Dispose();
            }
            catch (VerifyException)
            {
            }

            failures = recorded.Count;
            message = recorded.Count > 0 ? recorded[0].Message : null;
        }

        var actual = Observe(expression, probe, Outcome(thrown, failures));
        var site = batch.Source.Site(expression.Name, form);
        var (kind, detail) = Compare(baseline, actual, message, check, asserted, site.Line);
        return new FormResult(expression, form, baseline, actual, message, kind, detail);
    }

    private static (string?, string?) Compare(Observation baseline, Observation actual, string? message, bool check, string asserted, int line)
    {
        if (actual.Outcome != baseline.Outcome)
        {
            return ("outcome", $"plain C# gives {baseline.Outcome}, the assertion gives {actual.Outcome}");
        }

        if (!actual.Trace.SequenceEqual(baseline.Trace))
        {
            return ("trace", $"plain C# records [{string.Join(", ", baseline.Trace)}], the assertion records [{string.Join(", ", actual.Trace)}]");
        }

        if (actual.State != baseline.State)
        {
            return ("state", $"plain C# ends with {baseline.State}, the assertion ends with {actual.State}");
        }

        if (!actual.Skipped.SequenceEqual(baseline.Skipped))
        {
            return ("skipped", $"plain C# skips [{string.Join(", ", baseline.Skipped)}], the assertion skips [{string.Join(", ", actual.Skipped)}]");
        }

        if (message is not null && MessageProblem(message, check, asserted, line) is { } problem)
        {
            return ("message", problem);
        }

        return (null, null);
    }

    private static string? MessageProblem(string message, bool check, string asserted, int line)
    {
        var lines = message.Split('\n');
        var first = $"{(check ? "Check" : "Verify")} failed: {asserted}";
        if (lines[0] != first)
        {
            return $"the first line is '{lines[0]}', not '{first}'";
        }

        if (lines.Any(text => text.Contains(" → ", StringComparison.Ordinal)))
        {
            return $"the message lists values: {message}";
        }

        var location = $"  at Cases.cs:{line}";
        return lines[^1] != location ? $"the last line is '{lines[^1]}', not '{location}'" : null;
    }

    private static Observation Observe(ExpressionCase expression, Probe probe, string outcome)
    {
        var ran = probe.Trace.Select(item => Regex.Match(item, @"(\d+)$")).Where(match => match.Success).Select(match => int.Parse(match.Value, System.Globalization.CultureInfo.InvariantCulture)).ToHashSet();
        return new Observation(outcome, [.. probe.Trace], probe.FinalState, [.. expression.Ids.Where(id => !ran.Contains(id))]);
    }

    private static Task Invoke(Delegate run, Probe probe)
    {
        if (run is Func<Probe, Task> async)
        {
            return async(probe);
        }

        ((Action<Probe>)run)(probe);
        return Task.CompletedTask;
    }

    /// <summary>
    /// The outcome in the same words for both sides: passed, failed, failed twice, or the exception,
    /// with the number of false results before it.
    /// </summary>
    private static string Outcome(Exception? thrown, int failures)
    {
        var outcome = (thrown, failures) switch
        {
            (null, 0) => "passed",
            (null, 1) => "failed",
            (null, _) => $"failed {failures} times",
            _ => $"throws {thrown.GetType().FullName}: {thrown.Message}",
        };

        return thrown is not null && failures > 0 ? $"{outcome} after {failures} false results" : outcome;
    }
}
