using System.Globalization;

namespace FluentAssertionsComparison;

/// <summary>What one run of a case saw, as labelled values. Two runs agree when their entries are equal.</summary>
public sealed class Observations
{
    /// <summary>
    /// The exceptions a failed check throws: VerificationGlue's, the one FluentAssertions throws with no
    /// test framework, and the one it throws when it finds xunit. A type derived from one of them counts too.
    /// </summary>
    private static readonly string[] FailureTypes =
    [
        "VerificationGlue.VerifyException",
        "FluentAssertions.Execution.AssertionFailedException",
        "Xunit.Sdk.XunitException",
    ];

    private readonly List<Observation> _entries = [];

    public IReadOnlyList<Observation> Entries => _entries;

    public void Record(string label, object? value) => _entries.Add(new Observation(label, Format(value)));

    /// <summary>
    /// Runs the check <paramref name="check"/> and records <c>passes</c>, <c>fails</c> when it throws
    /// the library's failed-check exception, or the type of another exception it throws.
    /// </summary>
    public void Check(string label, Action check)
    {
        try
        {
            check();
            _entries.Add(new Observation(label, "passes"));
        }
        catch (Exception exception)
        {
            _entries.Add(new Observation(label, Outcome(exception)));
        }
    }

    /// <summary>Awaits the check <paramref name="check"/> and records its outcome as <see cref="Check"/> does.</summary>
    public async Task CheckAsync(string label, Func<Task> check)
    {
        try
        {
            await check();
            _entries.Add(new Observation(label, "passes"));
        }
        catch (Exception exception)
        {
            _entries.Add(new Observation(label, Outcome(exception)));
        }
    }

    /// <summary>
    /// Records the value <paramref name="check"/> returns, such as a <c>Which</c>, or the outcome of the
    /// exception it throws.
    /// </summary>
    public void Value<T>(string label, Func<T> check)
    {
        try
        {
            Record(label, check());
        }
        catch (Exception exception)
        {
            _entries.Add(new Observation(label, Outcome(exception)));
        }
    }

    /// <summary>Awaits <paramref name="check"/> and records its value as <see cref="Value{T}"/> does.</summary>
    public async Task ValueAsync<T>(string label, Func<Task<T>> check)
    {
        try
        {
            Record(label, await check());
        }
        catch (Exception exception)
        {
            _entries.Add(new Observation(label, Outcome(exception)));
        }
    }

    /// <summary>
    /// Runs the check <paramref name="check"/>, which must fail, and records whether its failure message
    /// holds <paramref name="reason"/>.
    /// </summary>
    public void Reason(string label, Action check, string reason)
    {
        try
        {
            check();
            _entries.Add(new Observation(label, "passes"));
        }
        catch (Exception exception) when (IsFailure(exception))
        {
            var shown = exception.Message.Contains(reason, StringComparison.Ordinal) ? "fails and shows " : "fails and does not show ";
            _entries.Add(new Observation(label, shown + Format(reason)));
        }
        catch (Exception exception)
        {
            _entries.Add(new Observation(label, Outcome(exception)));
        }
    }

    internal void Add(Observation observation) => _entries.Add(observation);

    internal static string Outcome(Exception exception) =>
        IsFailure(exception) ? "fails" : "throws " + exception.GetType().Name;

    private static bool IsFailure(Exception exception)
    {
        for (var type = exception.GetType(); type is not null; type = type.BaseType)
        {
            if (FailureTypes.Contains(type.FullName))
            {
                return true;
            }
        }

        return false;
    }

    private static string Format(object? value) => value switch
    {
        null => "null",
        string text => "\"" + text + "\"",
        bool flag => flag ? "true" : "false",
        Exception exception => exception.GetType().Name,
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
    };
}

public sealed record Observation(string Label, string Value);
