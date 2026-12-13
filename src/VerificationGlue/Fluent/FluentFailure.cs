using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VerificationGlue.Fluent;

/// <summary>
/// The caller info that a <c>Should()</c> call took, which each check on its result reports. A check of another
/// package, such as the benchmark checks of <c>VerificationGlue.Tests.Benchmarks</c>, takes the caller info in its
/// own <c>Should()</c>, keeps a site, and calls <see cref="Fail"/> when its check fails.
/// </summary>
public readonly struct ShouldSite
{
    /// <summary>Creates the site of a <c>Should()</c> call and reports the check to the runner's check listener.</summary>
    /// <param name="text">The subject's source text, from <see cref="System.Runtime.CompilerServices.CallerArgumentExpressionAttribute"/>.</param>
    /// <param name="file">The file of the call, from <see cref="System.Runtime.CompilerServices.CallerFilePathAttribute"/>.</param>
    /// <param name="line">The line of the call, from <see cref="System.Runtime.CompilerServices.CallerLineNumberAttribute"/>.</param>
    public ShouldSite(string? text, string? file, int line)
        : this(text, file, line, report: true)
    {
    }

    /// <summary>
    /// Creates the site and reports the check to <see cref="CheckReports"/>, unless <paramref name="report"/>
    /// is false for a subject that runs code, which reports after the code ran.
    /// </summary>
    internal ShouldSite(string? text, string? file, int line, bool report)
    {
        Text = text;
        File = string.IsNullOrEmpty(file) ? null : file;
        Line = line;
        Detail = null;
        if (report)
        {
            CheckReports.Ran(File, line);
        }
    }

    private ShouldSite(ShouldSite site, string? detail)
    {
        Text = site.Text;
        File = site.File;
        Line = site.Line;
        Detail = string.IsNullOrEmpty(detail) ? null : detail;
    }

    /// <summary>Reports the check to <see cref="CheckReports"/>.</summary>
    internal void Report() => CheckReports.Ran(File, Line);

    /// <summary>The subject's source text, or null when the compiler gave none.</summary>
    public string? Text { get; }

    /// <summary>The file of the <c>Should()</c> call, or null when the compiler gave none.</summary>
    public string? File { get; }

    /// <summary>The line of the <c>Should()</c> call.</summary>
    public int Line { get; }

    /// <summary>The lines that each failure at this site adds to its <c>detail</c>, after the check's own, or null.</summary>
    public string? Detail { get; }

    /// <summary>
    /// The same site with <paramref name="detail"/> as the lines that each failure at it adds to its <c>detail</c>.
    /// The built-in checks of a value created with the site, such as <see cref="NumericShould{T}"/>, add them too.
    /// </summary>
    /// <param name="detail">The lines to add, or null for none.</param>
    public ShouldSite WithDetail(string? detail) => new(this, detail);

    /// <summary>
    /// Fails the check. Inside a <see cref="VerifyScope"/> that records fluent failures, the failure is recorded and
    /// the method returns. Otherwise it throws the <see cref="VerifyException"/>. Its message is the <c>check</c>
    /// section of the failure record, and its <see cref="VerifyException.Check"/> holds each part.
    /// </summary>
    /// <param name="call">The check after <c>Should().</c>, as the test wrote it, such as <c>BeFasterThan(parseLegacy)</c>.</param>
    /// <param name="actual">What the check found. The <c>actual</c> line shows it after the subject's text and <c>=</c>.</param>
    /// <param name="expected">What the check expected, such as <c>less than 0.8</c>.</param>
    /// <param name="because">Why the check must pass. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <param name="detail">Lines that explain the difference, shown before <see cref="Detail"/>, or null.</param>
    /// <exception cref="VerifyException">No scope records the failure.</exception>
    public void Fail(string call, string actual, string expected, string because = "", object[]? becauseArgs = null, string? detail = null)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentNullException.ThrowIfNull(expected);
        FluentFailure.Fail(this, call, actual, expected, because, becauseArgs, detail);
    }
}

/// <summary>
/// Builds the <see cref="VerifyException"/> of a failed fluent check. Its message is the <c>check</c>
/// section of the failure record: one labelled line for each part. Each <c>Fail</c> method records the
/// failure in a <see cref="VerifyScope"/> that the test opened and returns, or throws it when there is none.
/// A check that returns after a failure gives a default <c>Which</c>.
/// </summary>
internal static class FluentFailure
{
    private const int LabelWidth = 10;

    /// <summary>Fails a check whose actual value is the subject.</summary>
    public static void Fail(ShouldSite site, string call, string actual, string expected, string because, object[]? becauseArgs, string? detail = null) =>
        VerifyScope.Report(Create(site, call, site.Text, actual, expected, because, becauseArgs, detail, null), fluent: true);

    /// <summary>
    /// Fails a check whose actual value describes something other than the subject's value, such as
    /// the exception a delegate threw.
    /// </summary>
    public static void FailOther(ShouldSite site, string call, string actual, string expected, string because, object[]? becauseArgs, string? detail = null, Exception? innerException = null) =>
        VerifyScope.Report(Create(site, call, null, actual, expected, because, becauseArgs, detail, innerException), fluent: true);

    /// <summary>Fails a check whose actual value belongs to <paramref name="subjectText"/>, such as the keys of a dictionary.</summary>
    public static void FailFor(ShouldSite site, string call, string? subjectText, string actual, string expected, string because, object[]? becauseArgs) =>
        VerifyScope.Report(Create(site, call, subjectText, actual, expected, because, becauseArgs, null, null), fluent: true);

    /// <summary>The value as a failure shows it.</summary>
    public static string Value<T>(T value) => ValueFormat.Format(value);

    /// <summary>The type name and message of an exception, such as <c>FormatException: bad digit</c>.</summary>
    public static string Described(Exception exception) => VerifyFailure.TypeName(exception.GetType()) + ": " + exception.Message;

    /// <summary>The name of <typeparamref name="T"/> as a failure shows it, such as <c>List&lt;Int32&gt;</c>.</summary>
    public static string TypeName<T>() => VerifyFailure.TypeName(typeof(T));

    /// <summary>The reason with its arguments formatted in, or null when the check has no reason.</summary>
    public static string? Reason(string? because, object[]? becauseArgs)
    {
        if (string.IsNullOrWhiteSpace(because))
        {
            return null;
        }

        if (becauseArgs is null || becauseArgs.Length == 0)
        {
            return because;
        }

        try
        {
            return string.Format(CultureInfo.InvariantCulture, because!, becauseArgs);
        }
        catch (FormatException)
        {
            return because;
        }
    }

    private static VerifyException Create(ShouldSite site, string call, string? subjectText, string actual, string expected, string because, object[]? becauseArgs, string? detail, Exception? innerException)
    {
        var text = (site.Text ?? "subject") + ".Should()." + call;
        var reason = Reason(because, becauseArgs);
        var lines = new List<string>();
        AddLines(lines, detail);
        AddLines(lines, site.Detail);
        var callers = new StringBuilder();
        VerifyHelperCall.AppendCallers(callers);
        AddLines(lines, callers.Replace("\n  ", "\n").ToString().TrimStart('\n'));
        return Labelled(text, site.File, site.Line, subjectText, actual, expected, reason, lines, innerException);
    }

    /// <summary>
    /// The exception of a failed check whose message has one labelled line for each part: <c>check</c>, <c>at</c>,
    /// <c>actual</c>, <c>expected</c>, <c>because</c> and <c>detail</c>.
    /// </summary>
    internal static VerifyException Labelled(string text, string? file, int line, string? subjectText, string actual, string expected, string? reason, List<string> lines, Exception? innerException)
    {
        var message = new StringBuilder();
        Append(message, "check", text);
        if (file is not null)
        {
            Append(message, "at", VerifyFailure.Shown(file) + ":" + line.ToString(CultureInfo.InvariantCulture));
        }

        Append(message, "actual", subjectText is null || subjectText == actual ? actual : subjectText + " = " + actual);
        Append(message, "expected", expected);
        if (reason is not null)
        {
            Append(message, "because", reason);
        }

        if (lines.Count > 0)
        {
            Append(message, "detail", string.Join("\n", lines));
        }

        var check = new CheckFailure(text, file, file is null ? 0 : line, subjectText, actual, expected, reason, lines);
        return new VerifyException(message.ToString(), check, innerException);
    }

    /// <summary>Appends a labelled line. The lines of a value after its first are indented under it.</summary>
    private static void Append(StringBuilder message, string label, string value)
    {
        if (message.Length > 0)
        {
            message.Append('\n');
        }

        message.Append(label.PadRight(LabelWidth)).Append(value.Replace("\r\n", "\n").Replace("\n", "\n" + new string(' ', LabelWidth)));
    }

    private static void AddLines(List<string> lines, string? text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            lines.AddRange(text!.Split('\n'));
        }
    }
}

/// <summary>The null checks that <see cref="NullableNumericShould{T}"/> and <see cref="NullableBooleanShould"/> share.</summary>
internal static class NullChecks
{
    /// <summary>Fails <paramref name="call"/> with <c>null</c> and <paramref name="expected"/> when <paramref name="actual"/> is null.</summary>
    public static void HasValue<T>(ShouldSite site, T? actual, string call, string expected, string because, object[] becauseArgs)
        where T : struct
    {
        if (actual is null)
        {
            FluentFailure.Fail(site, call, "null", expected, because, becauseArgs);
        }
    }

    /// <summary>Fails <paramref name="call"/> with the value and <c>null</c> when <paramref name="actual"/> has a value.</summary>
    public static void IsNull<T>(ShouldSite site, T? actual, string call, string because, object[] becauseArgs)
        where T : struct
    {
        if (actual is not null)
        {
            FluentFailure.Fail(site, call, FluentFailure.Value(actual), "null", because, becauseArgs);
        }
    }
}
