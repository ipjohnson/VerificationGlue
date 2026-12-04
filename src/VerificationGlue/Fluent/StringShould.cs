using System;
using System.Globalization;

namespace VerificationGlue.Fluent;

/// <summary>The checks of a <see cref="string"/>. Every comparison is ordinal.</summary>
public readonly struct StringShould
{
    private readonly ShouldSite _site;

    internal StringShould(string? subject, ShouldSite site)
    {
        Subject = subject;
        _site = site;
    }

    /// <summary>The value the checks look at.</summary>
    public string? Subject { get; }

    /// <summary>Checks that the subject equals <paramref name="expected"/>. The failure gives the first index where they differ.</summary>
    /// <param name="expected">The text the subject must equal, or null.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> Be(string? expected, string because = "", params object[] becauseArgs)
    {
        if (!string.Equals(Subject, expected, StringComparison.Ordinal))
        {
            Fail("Be(" + Shown(expected) + ")", Shown(expected), because, becauseArgs, Difference(Subject, expected));
        }

        return new(this);
    }

    /// <summary>Checks that the subject does not equal <paramref name="unexpected"/>.</summary>
    /// <param name="unexpected">The text the subject must not equal, or null.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> NotBe(string? unexpected, string because = "", params object[] becauseArgs)
    {
        if (string.Equals(Subject, unexpected, StringComparison.Ordinal))
        {
            Fail("NotBe(" + Shown(unexpected) + ")", "not " + Shown(unexpected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is null.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> BeNull(string because = "", params object[] becauseArgs)
    {
        if (Subject is not null)
        {
            Fail("BeNull()", "null", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is not null.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> NotBeNull(string because = "", params object[] becauseArgs)
    {
        if (Subject is null)
        {
            Fail("NotBeNull()", "not null", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is the empty string. Null fails.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> BeEmpty(string because = "", params object[] becauseArgs)
    {
        if (Subject is not { Length: 0 })
        {
            Fail("BeEmpty()", "\"\"", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject has at least one character. Null fails.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> NotBeEmpty(string because = "", params object[] becauseArgs)
    {
        if (Subject is not { Length: > 0 })
        {
            Fail("NotBeEmpty()", "not empty", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is null or the empty string.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> BeNullOrEmpty(string because = "", params object[] becauseArgs)
    {
        if (!string.IsNullOrEmpty(Subject))
        {
            Fail("BeNullOrEmpty()", "null or empty", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is neither null nor the empty string.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> NotBeNullOrEmpty(string because = "", params object[] becauseArgs)
    {
        if (string.IsNullOrEmpty(Subject))
        {
            Fail("NotBeNullOrEmpty()", "not null or empty", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is null, empty or only white space.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> BeNullOrWhiteSpace(string because = "", params object[] becauseArgs)
    {
        if (!string.IsNullOrWhiteSpace(Subject))
        {
            Fail("BeNullOrWhiteSpace()", "null or white space", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject has a character that is not white space.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> NotBeNullOrWhiteSpace(string because = "", params object[] becauseArgs)
    {
        if (string.IsNullOrWhiteSpace(Subject))
        {
            Fail("NotBeNullOrWhiteSpace()", "not null or white space", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject starts with <paramref name="expected"/>.</summary>
    /// <param name="expected">The text the subject must start with.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is null.</exception>
    public ShouldResult<StringShould> StartWith(string expected, string because = "", params object[] becauseArgs)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (Subject is null || !Subject.StartsWith(expected, StringComparison.Ordinal))
        {
            Fail("StartWith(" + Shown(expected) + ")", "starts with " + Shown(expected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject ends with <paramref name="expected"/>.</summary>
    /// <param name="expected">The text the subject must end with.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is null.</exception>
    public ShouldResult<StringShould> EndWith(string expected, string because = "", params object[] becauseArgs)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (Subject is null || !Subject.EndsWith(expected, StringComparison.Ordinal))
        {
            Fail("EndWith(" + Shown(expected) + ")", "ends with " + Shown(expected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject contains <paramref name="expected"/>.</summary>
    /// <param name="expected">The text the subject must contain.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="expected"/> is empty. Every string contains it, so the check could not fail.</exception>
    public ShouldResult<StringShould> Contain(string expected, string because = "", params object[] becauseArgs)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (expected.Length == 0)
        {
            throw new ArgumentException("Every string contains the empty string, so the check could not fail.", nameof(expected));
        }

        if (Subject is null || Subject.IndexOf(expected, StringComparison.Ordinal) < 0)
        {
            Fail("Contain(" + Shown(expected) + ")", "contains " + Shown(expected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject does not contain <paramref name="unexpected"/>. A null subject passes.</summary>
    /// <param name="unexpected">The text the subject must not contain.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="unexpected"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="unexpected"/> is empty. Every string contains it, so the check could not pass.</exception>
    public ShouldResult<StringShould> NotContain(string unexpected, string because = "", params object[] becauseArgs)
    {
        ArgumentNullException.ThrowIfNull(unexpected);
        if (unexpected.Length == 0)
        {
            throw new ArgumentException("Every string contains the empty string, so the check could not pass.", nameof(unexpected));
        }

        var index = Subject?.IndexOf(unexpected, StringComparison.Ordinal) ?? -1;
        if (index >= 0)
        {
            Fail("NotContain(" + Shown(unexpected) + ")", "does not contain " + Shown(unexpected), because, becauseArgs, "found at index " + index.ToString(CultureInfo.InvariantCulture));
        }

        return new(this);
    }

    /// <summary>Checks that the subject has <paramref name="expected"/> characters.</summary>
    /// <param name="expected">The length the subject must have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<StringShould> HaveLength(int expected, string because = "", params object[] becauseArgs)
    {
        if (Subject is null || Subject.Length != expected)
        {
            var length = expected.ToString(CultureInfo.InvariantCulture);
            Fail("HaveLength(" + length + ")", "length " + length, because, becauseArgs, Subject is null ? null : "length " + Subject.Length.ToString(CultureInfo.InvariantCulture));
        }

        return new(this);
    }

    private void Fail(string call, string expected, string because, object[] becauseArgs, string? detail = null) =>
        FluentFailure.Throw(_site, call, Shown(Subject), expected, because, becauseArgs, detail);

    private static string Shown(string? text) => FluentFailure.Value(text);

    /// <summary>The first index where two strings differ and the character of each there, or null when either is null.</summary>
    private static string? Difference(string? actual, string? expected)
    {
        if (actual is null || expected is null)
        {
            return null;
        }

        var index = 0;
        while (index < actual.Length && index < expected.Length && actual[index] == expected[index])
        {
            index++;
        }

        var at = index.ToString(CultureInfo.InvariantCulture);
        if (index < actual.Length && index < expected.Length)
        {
            return "first difference at index " + at + ": " + FluentFailure.Value(actual[index]) + " in actual, " + FluentFailure.Value(expected[index]) + " in expected";
        }

        return index < expected.Length
            ? "actual ends at index " + at + ", where expected has " + FluentFailure.Value(expected[index])
            : "expected ends at index " + at + ", where actual has " + FluentFailure.Value(actual[index]);
    }
}
