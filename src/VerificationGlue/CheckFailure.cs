using System;
using System.Collections.Generic;

namespace VerificationGlue;

/// <summary>
/// The parts of one failed check, which <c>VerificationGlue.Tests</c> reads to write the <c>check</c>
/// section of a failure record without parsing <see cref="Exception.Message"/>.
/// </summary>
public sealed class CheckFailure
{
    internal CheckFailure(string text, string? file, int line, string? because, IReadOnlyList<string> detail)
        : this(text, file, line, null, null, null, because, detail)
    {
    }

    internal CheckFailure(string text, string? file, int line, string? subjectText, string? actual, string? expected, string? because, IReadOnlyList<string> detail)
    {
        Text = text;
        File = file;
        Line = line;
        SubjectText = subjectText;
        Actual = actual;
        Expected = expected;
        Because = because;
        Detail = detail;
    }

    /// <summary>The check's text, such as <c>Verify(order.Total == 30)</c> or <c>order.Total.Should().Be(30)</c>.</summary>
    public string Text { get; }

    /// <summary>
    /// The file of the call as the compiler gave it, a path relative to the project directory for a
    /// tier 3 copy, or null when the call has no file.
    /// </summary>
    public string? File { get; }

    /// <summary>The line of the call. 0 when <see cref="File"/> is null.</summary>
    public int Line { get; }

    /// <summary>
    /// The source text of the subject whose value <see cref="Actual"/> holds, such as <c>order.Total</c>.
    /// Null when the check has no values, or when <see cref="Actual"/> describes something other than
    /// the subject's value, such as the exception a delegate threw or the type of the subject.
    /// </summary>
    public string? SubjectText { get; }

    /// <summary>The actual value of a fluent check as written text, such as <c>27</c>, or null for a check with no values.</summary>
    public string? Actual { get; }

    /// <summary>
    /// The expected value of a fluent check as written text, or a description such as
    /// <c>greater than 0</c>. Null for a check with no values.
    /// </summary>
    public string? Expected { get; }

    /// <summary>The message the call passed, or null.</summary>
    public string? Because { get; }

    /// <summary>The lines that explain the failure, such as the values tier 3 captured, in the order the message gives them.</summary>
    public IReadOnlyList<string> Detail { get; }
}
