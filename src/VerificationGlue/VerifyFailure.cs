using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace VerificationGlue;

/// <summary>
/// Builds failure messages. <see cref="VerifySyntax"/> and the generated code call it.
/// </summary>
/// <remarks>
/// A message has a first line with the kind of call and its source text. The lines after it are
/// indented: what was expected, details from the run, the user's message, the file and line, and a
/// <c>called from</c> line for each <c>[VerifyHelper]</c> call the failure is inside. A line that
/// is not known is left out.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class VerifyFailure
{
    private const int MaxListedItems = 10;

    /// <summary>Runs <paramref name="action"/> and returns the <typeparamref name="T"/> it throws.</summary>
    /// <typeparam name="T">The exception type, or a base type of it.</typeparam>
    /// <param name="action">The code that must throw.</param>
    /// <param name="expression">The source text of the action.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static T Throws<T>(Action action, string? expression, string? file, int line)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T expected)
        {
            return expected;
        }
        catch (Exception other)
        {
            throw WrongException<T>("Throws", other, expression, file, line);
        }
        finally
        {
            CheckReports.Ran(file, line);
        }

        throw NoException<T>("Throws", expression, file, line);
    }

    /// <summary>Awaits <paramref name="action"/> and returns the <typeparamref name="T"/> it throws.</summary>
    /// <typeparam name="T">The exception type, or a base type of it.</typeparam>
    /// <param name="action">The code that must throw.</param>
    /// <param name="expression">The source text of the action.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static async Task<T> ThrowsAsync<T>(Func<Task> action, string? expression, string? file, int line)
        where T : Exception
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (T expected)
        {
            return expected;
        }
        catch (Exception other)
        {
            throw WrongException<T>("ThrowsAsync", other, expression, file, line);
        }
        finally
        {
            CheckReports.Ran(file, line);
        }

        throw NoException<T>("ThrowsAsync", expression, file, line);
    }

    /// <summary>Runs <paramref name="action"/> and returns the exception it throws when its type is exactly <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The exact exception type.</typeparam>
    /// <param name="action">The code that must throw.</param>
    /// <param name="expression">The source text of the action.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static T ThrowsExactly<T>(Action action, string? expression, string? file, int line)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (Exception thrown)
        {
            if (thrown.GetType() == typeof(T))
            {
                return (T)thrown;
            }

            throw NotExactly<T>("ThrowsExactly", thrown, expression, file, line);
        }
        finally
        {
            CheckReports.Ran(file, line);
        }

        throw NoException<T>("ThrowsExactly", expression, file, line);
    }

    /// <summary>Awaits <paramref name="action"/> and returns the exception it throws when its type is exactly <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The exact exception type.</typeparam>
    /// <param name="action">The code that must throw.</param>
    /// <param name="expression">The source text of the action.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static async Task<T> ThrowsExactlyAsync<T>(Func<Task> action, string? expression, string? file, int line)
        where T : Exception
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (Exception thrown)
        {
            if (thrown.GetType() == typeof(T))
            {
                return (T)thrown;
            }

            throw NotExactly<T>("ThrowsExactlyAsync", thrown, expression, file, line);
        }
        finally
        {
            CheckReports.Ran(file, line);
        }

        throw NoException<T>("ThrowsExactlyAsync", expression, file, line);
    }

    /// <summary>Returns the only item of <paramref name="items"/>.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The items, of which there must be one.</param>
    /// <param name="expression">The source text of the items.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static T Single<T>(IEnumerable<T>? items, string? expression, string? file, int line)
    {
        CheckReports.Ran(file, line);
        if (items is null)
        {
            throw Failed("Single", expression, "expected one item, but the items were null", null, null, file, line);
        }

        var found = new List<T>();
        var count = 0;
        foreach (var item in items)
        {
            if (count++ < MaxListedItems)
            {
                found.Add(item);
            }
        }

        if (count == 1)
        {
            return found[0];
        }

        throw Failed("Single", expression, "expected one item, but found " + Found(found, count), null, null, file, line);
    }

    /// <summary>Returns the only item of <paramref name="items"/> that matches <paramref name="predicate"/>.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The items, of which one must match.</param>
    /// <param name="predicate">The test each item is matched with.</param>
    /// <param name="expression">The source text of the items.</param>
    /// <param name="predicateExpression">The source text of the predicate.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static T Single<T>(IEnumerable<T>? items, Func<T, bool> predicate, string? expression, string? predicateExpression, string? file, int line)
    {
        CheckReports.Ran(file, line);
        var text = predicateExpression is null ? expression : expression + ", " + predicateExpression;
        if (items is null)
        {
            throw Failed("Single", text, "expected one match, but the items were null", null, null, file, line);
        }

        var found = new List<T>();
        var count = 0;
        foreach (var item in items)
        {
            if (predicate(item) && count++ < MaxListedItems)
            {
                found.Add(item);
            }
        }

        if (count == 1)
        {
            return found[0];
        }

        throw Failed("Single", text, "expected one match, but found " + Found(found, count), null, null, file, line);
    }

    /// <summary>Returns <paramref name="value"/> as a <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The type the value must have, or a base type of it.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The source text of the value.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static T Is<T>(object? value, string? expression, string? file, int line)
    {
        CheckReports.Ran(file, line);
        if (value is T typed)
        {
            return typed;
        }

        var actual = value is null ? "null" : TypeName(value.GetType());
        throw Failed("Is", expression, $"expected {TypeName(typeof(T))}, but it was {actual}", null, null, file, line);
    }

    /// <summary>Returns <paramref name="value"/> as a <typeparamref name="T"/> when its type is exactly <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The type the value must have. A type derived from it fails.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The source text of the value.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static T IsExactly<T>(object? value, string? expression, string? file, int line)
    {
        CheckReports.Ran(file, line);
        if (value is not null && value.GetType() == typeof(T))
        {
            return (T)value;
        }

        var actual = value is null ? "null" : TypeName(value.GetType());
        throw Failed("IsExactly", expression, $"expected exactly {TypeName(typeof(T))}, but it was {actual}", null, null, file, line);
    }

    /// <summary>Returns <paramref name="value"/> when it is not null.</summary>
    /// <typeparam name="T">The reference type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The source text of the value.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static T NotNull<T>([NotNull] T? value, string? expression, string? file, int line)
        where T : class
    {
        CheckReports.Ran(file, line);
        return value ?? throw Failed("NotNull", expression, null, null, null, file, line);
    }

    /// <summary>Returns the value of <paramref name="value"/> when it has one.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The source text of the value.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    public static T NotNull<T>([NotNull] T? value, string? expression, string? file, int line)
        where T : struct
    {
        CheckReports.Ran(file, line);
        return value ?? throw Failed("NotNull", expression, null, null, null, file, line);
    }

    /// <summary>Throws the failure of a <c>Fail</c> call.</summary>
    /// <param name="message">The message from the call, or null.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    /// <returns>Never returns. The return type lets a caller write <c>throw Fail(...)</c>.</returns>
    [DoesNotReturn]
    public static VerifyException Fail(string? message, string? file, int line)
    {
        CheckReports.Ran(file, line);
        file = string.IsNullOrEmpty(file) ? null : file;
        var text = new StringBuilder("Fail");
        if (!string.IsNullOrEmpty(message))
        {
            text.Append(": ").Append(message);
        }

        if (file is not null)
        {
            AppendLine(text, $"at {Shown(file)}:{line}");
        }

        var lines = new List<string>();
        AppendCallers(text, lines);
        throw new VerifyException(text.ToString(), new CheckFailure("Fail", file, file is null ? 0 : line, string.IsNullOrEmpty(message) ? null : message, lines));
    }

    /// <summary>
    /// The failure of a check that a runner makes, in the format of a fluent check: one labelled line each for
    /// <c>check</c>, <c>at</c>, <c>actual</c>, <c>expected</c> and <c>detail</c>.
    /// </summary>
    /// <param name="check">The check's text, such as <c>[AllocationTest(0)]</c>.</param>
    /// <param name="file">The file of the check, or null.</param>
    /// <param name="line">The line of the check. Ignored when <paramref name="file"/> is null.</param>
    /// <param name="actual">The actual value as written text.</param>
    /// <param name="expected">The expected value as written text.</param>
    /// <param name="detail">The lines that explain the failure, in order.</param>
    public static VerifyException Labelled(string check, string? file, int line, string actual, string expected, IReadOnlyList<string> detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        file = string.IsNullOrEmpty(file) ? null : file;
        return Fluent.FluentFailure.Labelled(check, file, line, null, actual, expected, null, [.. detail], null);
    }

    /// <summary>The name of the file at <paramref name="path"/>, or null when the path is empty.</summary>
    internal static string? FileName(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        return path!.Substring(path.LastIndexOfAny(new[] { '/', '\\' }) + 1);
    }

    /// <summary>Throws when a registered <c>VerifyEquivalent</c> comparer found any difference.</summary>
    /// <param name="differences">The differences the comparer found.</param>
    /// <param name="actualExpression">The source text of the actual value.</param>
    /// <param name="expectedExpression">The source text of the expected value.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    private static void Equivalent(EquivalenceDifferences differences, string? actualExpression, string? expectedExpression, string? file, int line)
    {
        CheckReports.Ran(file, line);
        if (differences.Count > 0)
        {
            throw NotEquivalent("VerifyEquivalent", differences, actualExpression, expectedExpression, null, file, line);
        }
    }

    /// <summary>
    /// Records the failure of a <c>CheckEquivalent</c> call whose registered comparer found any
    /// difference in the current <see cref="VerifyScope"/>, or throws it when no scope is open.
    /// </summary>
    /// <param name="differences">The differences the comparer found.</param>
    /// <param name="actualExpression">The source text of the actual value.</param>
    /// <param name="expectedExpression">The source text of the expected value.</param>
    /// <param name="file">The file of the call, or null.</param>
    /// <param name="line">The line of the call. Ignored when <paramref name="file"/> is null.</param>
    private static void CheckEquivalent(EquivalenceDifferences differences, string? actualExpression, string? expectedExpression, string? file, int line)
    {
        CheckReports.Ran(file, line);
        if (differences.Count > 0)
        {
            VerifyScope.Report(NotEquivalent("CheckEquivalent", differences, actualExpression, expectedExpression, null, file, line));
        }
    }

    /// <summary>
    /// The differences of two values that compare with <see cref="EqualityComparer{T}.Default"/>, for
    /// a pair of types with no registered comparer, such as a private nested type.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="actual">The actual value.</param>
    /// <param name="expected">The expected value.</param>
    private static EquivalenceDifferences EqualsDifferences<T>(T actual, T expected)
    {
        var differences = new EquivalenceDifferences();
        differences.Equal("", "", actual, expected);
        return differences;
    }

    /// <summary>
    /// The <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> of two values of one type. It compares
    /// with the comparer registered for the type, or with <see cref="EqualityComparer{T}.Default"/>
    /// when none is registered.
    /// </summary>
    internal static void CompareEquivalent<T>(
        string kind,
        T actual,
        T expected,
        Func<EquivalenceOptions<T>, EquivalenceOptions<T>>? options,
        string? actualExpression,
        string? expectedExpression,
        string? file,
        int line)
    {
        if (EquivalenceComparers.Find<T, T>() is { } comparer)
        {
            EquivalentWithComparer(kind, comparer, actual, expected, options, actualExpression, expectedExpression, file, line);
        }
        else
        {
            EquivalentWithoutGenerator(kind, actual, expected, actualExpression, expectedExpression, file, line);
        }
    }

    /// <summary>
    /// The <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> of two values of different types. It
    /// compares with the comparer registered for the pair, or with <see cref="object.Equals(object, object)"/>
    /// when none is registered.
    /// </summary>
    internal static void CompareEquivalentPair<TActual, TExpected>(
        string kind,
        in TActual actual,
        in TExpected expected,
        Func<EquivalenceOptions<TExpected>, EquivalenceOptions<TExpected>>? options,
        string? actualExpression,
        string? expectedExpression,
        string? file,
        int line)
    {
        if (EquivalenceComparers.Find<TActual, TExpected>() is { } comparer)
        {
            EquivalentWithComparer(kind, comparer, actual, expected, options, actualExpression, expectedExpression, file, line);
        }
        else
        {
            EquivalentWithoutGenerator<object?>(kind, actual, expected, actualExpression, expectedExpression, file, line);
        }
    }

    /// <summary>
    /// The <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> of a pair of types with a registered
    /// comparer. It runs <paramref name="options"/> once and passes what they record to the comparer.
    /// </summary>
    /// <exception cref="ArgumentException">A member lambda of the options is not a chain of member accesses on its parameter.</exception>
    private static void EquivalentWithComparer<TActual, TExpected>(
        string kind,
        Action<TActual, TExpected, EquivalenceOptions<TExpected>?, EquivalenceDifferences> comparer,
        TActual actual,
        TExpected expected,
        Func<EquivalenceOptions<TExpected>, EquivalenceOptions<TExpected>>? options,
        string? actualExpression,
        string? expectedExpression,
        string? file,
        int line)
    {
        EquivalenceOptions<TExpected>? recorded = null;
        if (options is not null)
        {
            recorded = new EquivalenceOptions<TExpected>();
            options(recorded);
            if (recorded.Unread.Count > 0)
            {
                throw new ArgumentException(
                    "The " + kind + " option '" + recorded.Unread[0] + "' does not name a member. Pass a lambda that is a chain of member accesses on its parameter, such as 'x => x.Lines'.",
                    nameof(options));
            }
        }

        var differences = new EquivalenceDifferences();
        comparer(actual, expected, recorded, differences);
        if (kind == "CheckEquivalent")
        {
            CheckEquivalent(differences, actualExpression, expectedExpression, file, line);
        }
        else
        {
            Equivalent(differences, actualExpression, expectedExpression, file, line);
        }
    }

    /// <summary>
    /// The <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> of a project without the generator,
    /// which compares with <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    private static void EquivalentWithoutGenerator<T>(string kind, T actual, T expected, string? actualExpression, string? expectedExpression, string? file, int line)
    {
        CheckReports.Ran(file, line);
        var differences = EqualsDifferences(actual, expected);
        if (differences.Count == 0)
        {
            return;
        }

        var failure = NotEquivalent(kind, differences, actualExpression, expectedExpression, "compared with Equals, because the VerificationGlue generator registered no comparer for these types", file, line);
        if (kind == "CheckEquivalent")
        {
            VerifyScope.Report(failure);
            return;
        }

        throw failure;
    }

    private static VerifyException NotEquivalent(string kind, EquivalenceDifferences differences, string? actualExpression, string? expectedExpression, string? detail, string? file, int line) =>
        Failed(kind, NotEquivalent(actualExpression, expectedExpression), differences.Describe(), detail, null, file, line);

    private static string NotEquivalent(string? actualExpression, string? expectedExpression) =>
        (actualExpression ?? "actual") + " is not equivalent to " + (expectedExpression ?? "expected");

    private static string Found<T>(List<T> listed, int count)
    {
        var text = new StringBuilder(count.ToString(CultureInfo.InvariantCulture));
        if (count == 0)
        {
            return text.ToString();
        }

        text.Append(": [");
        for (var index = 0; index < listed.Count; index++)
        {
            text.Append(index == 0 ? "" : ", ").Append(ValueFormat.Format(listed[index]));
        }

        return text.Append(count > listed.Count ? ", …]" : "]").ToString();
    }

    internal static string TypeName(Type type)
    {
        if (!type.IsGenericType)
        {
            return type.Name;
        }

        var name = type.Name;
        var tick = name.IndexOf('`');
        var arguments = Array.ConvertAll(type.GetGenericArguments(), TypeName);
        return (tick < 0 ? name : name.Substring(0, tick)) + "<" + string.Join(", ", arguments) + ">";
    }

    private static VerifyException NotExactly<T>(string kind, Exception thrown, string? expression, string? file, int line) =>
        thrown is T
            ? Failed(kind, expression, $"expected exactly {typeof(T).Name}, but {thrown.GetType().Name} was thrown", null, null, file, line, thrown)
            : WrongException<T>(kind, thrown, expression, file, line);

    private static VerifyException NoException<T>(string kind, string? expression, string? file, int line) =>
        Failed(kind, expression, Expected<T>(), "no exception was thrown", null, file, line);

    private static VerifyException WrongException<T>(string kind, Exception thrown, string? expression, string? file, int line) =>
        Failed(kind, expression, Expected<T>(), $"it threw {thrown.GetType().FullName}: {thrown.Message}", null, file, line, thrown);

    private static string Expected<T>() => "expected " + typeof(T).Name;

    /// <summary>
    /// The exception of a failed call, with its message and its <see cref="CheckFailure"/>. The
    /// message shows the file name of a rooted <paramref name="file"/>, and the check keeps the path.
    /// </summary>
    internal static VerifyException Failed(string kind, string? expression, string? message, string? detail, string? userMessage, string? file, int line, Exception? innerException = null)
    {
        file = string.IsNullOrEmpty(file) ? null : file;
        var text = new StringBuilder(kind).Append(" failed: ").Append(expression);
        var lines = new List<string>();
        AppendLine(text, message);
        AddLines(lines, message);
        AppendLine(text, detail);
        AddLines(lines, detail);
        AppendLine(text, userMessage);
        if (file is not null)
        {
            AppendLine(text, $"at {Shown(file)}:{line}");
        }

        AppendCallers(text, lines);
        var check = new CheckFailure(kind + "(" + expression + ")", file, file is null ? 0 : line, string.IsNullOrEmpty(userMessage) ? null : userMessage, lines);
        return new VerifyException(text.ToString(), check, innerException);
    }

    /// <summary>The file name of a rooted path, and a relative path as it is.</summary>
    internal static string Shown(string file) =>
        file.Length > 0 && (file[0] is '/' or '\\' || (file.Length > 1 && file[1] == ':')) ? FileName(file)! : file;

    /// <summary>Adds the <c>called from</c> line of each <c>[VerifyHelper]</c> call to the message and to the check's lines.</summary>
    private static void AppendCallers(StringBuilder text, List<string> lines)
    {
        var callers = new StringBuilder();
        VerifyHelperCall.AppendCallers(callers);
        text.Append(callers);
        AddLines(lines, callers.ToString().TrimStart('\n'));
    }

    /// <summary>Adds each line of <paramref name="text"/>, without the indent the message gives the lines after the first.</summary>
    private static void AddLines(List<string> lines, string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        foreach (var line in text!.Split('\n'))
        {
            lines.Add(line.StartsWith("  ", StringComparison.Ordinal) ? line.Substring(2) : line);
        }
    }

    private static void AppendLine(StringBuilder text, string? line)
    {
        if (!string.IsNullOrEmpty(line))
        {
            text.Append("\n  ").Append(line);
        }
    }
}
