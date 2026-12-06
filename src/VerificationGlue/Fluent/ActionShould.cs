using System;
using System.Threading.Tasks;

namespace VerificationGlue.Fluent;

/// <summary>The checks of an <see cref="Action"/>: what it throws when it runs.</summary>
public readonly struct ActionShould
{
    private readonly ShouldSite _site;

    internal ActionShould(Action subject, ShouldSite site)
    {
        Subject = subject;
        _site = site;
    }

    /// <summary>The action the checks run.</summary>
    public Action Subject { get; }

    /// <summary>Runs the subject and checks that it throws a <typeparamref name="TException"/>, or an exception derived from it.</summary>
    /// <typeparam name="TException">The type of the exception.</typeparam>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <returns>The checks of the exception.</returns>
    public ExceptionShould<TException> Throw<TException>(string because = "", params object[] becauseArgs)
        where TException : Exception =>
        ThrowChecks.Expect<TException>(_site, Subject is null, Run(), "Throw", exactly: false, because, becauseArgs);

    /// <summary>Runs the subject and checks that it throws an exception whose type is exactly <typeparamref name="TException"/>.</summary>
    /// <typeparam name="TException">The type of the exception. A derived type fails.</typeparam>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <returns>The checks of the exception.</returns>
    public ExceptionShould<TException> ThrowExactly<TException>(string because = "", params object[] becauseArgs)
        where TException : Exception =>
        ThrowChecks.Expect<TException>(_site, Subject is null, Run(), "ThrowExactly", exactly: true, because, becauseArgs);

    /// <summary>Runs the subject and checks that it throws nothing.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<ActionShould> NotThrow(string because = "", params object[] becauseArgs)
    {
        ThrowChecks.ExpectNone(_site, Subject is null, Run(), "NotThrow", because, becauseArgs);
        return new(this);
    }

    private Exception? Run()
    {
        if (Subject is null)
        {
            return null;
        }

        try
        {
            Subject();
            return null;
        }
        catch (Exception thrown)
        {
            return thrown;
        }
        finally
        {
            _site.Report();
        }
    }
}

/// <summary>
/// The checks of a <see cref="Func{Task}"/>: what its task throws. An exception thrown before the
/// task is returned counts as thrown by the task.
/// </summary>
public readonly struct AsyncActionShould
{
    private readonly ShouldSite _site;

    internal AsyncActionShould(Func<Task> subject, ShouldSite site)
    {
        Subject = subject;
        _site = site;
    }

    /// <summary>The function the checks run and await.</summary>
    public Func<Task> Subject { get; }

    /// <summary>Awaits the subject and checks that it throws a <typeparamref name="TException"/>, or an exception derived from it.</summary>
    /// <typeparam name="TException">The type of the exception.</typeparam>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <returns>The checks of the exception.</returns>
    public Task<ExceptionShould<TException>> ThrowAsync<TException>(string because = "", params object[] becauseArgs)
        where TException : Exception =>
        Expect<TException>(Subject, _site, "ThrowAsync", exactly: false, because, becauseArgs);

    /// <summary>Awaits the subject and checks that it throws an exception whose type is exactly <typeparamref name="TException"/>.</summary>
    /// <typeparam name="TException">The type of the exception. A derived type fails.</typeparam>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <returns>The checks of the exception.</returns>
    public Task<ExceptionShould<TException>> ThrowExactlyAsync<TException>(string because = "", params object[] becauseArgs)
        where TException : Exception =>
        Expect<TException>(Subject, _site, "ThrowExactlyAsync", exactly: true, because, becauseArgs);

    /// <summary>Awaits the subject and checks that it throws nothing.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public async Task<ShouldResult<AsyncActionShould>> NotThrowAsync(string because = "", params object[] becauseArgs)
    {
        ThrowChecks.ExpectNone(_site, Subject is null, await RunAsync(Subject, _site).ConfigureAwait(false), "NotThrowAsync", because, becauseArgs);
        return new(this);
    }

    private static async Task<ExceptionShould<TException>> Expect<TException>(Func<Task> action, ShouldSite site, string name, bool exactly, string because, object[] becauseArgs)
        where TException : Exception =>
        ThrowChecks.Expect<TException>(site, action is null, await RunAsync(action, site).ConfigureAwait(false), name, exactly, because, becauseArgs);

    private static async Task<Exception?> RunAsync(Func<Task>? action, ShouldSite site)
    {
        if (action is null)
        {
            return null;
        }

        try
        {
            await action().ConfigureAwait(false);
            return null;
        }
        catch (Exception thrown)
        {
            return thrown;
        }
        finally
        {
            site.Report();
        }
    }
}

/// <summary>
/// The checks of an exception that a <c>Throw</c> call caught. After a <c>Throw</c> call whose failure a
/// <see cref="VerifyScope"/> recorded, there is no exception, and the checks here pass without looking.
/// </summary>
/// <typeparam name="TException">The type the check named.</typeparam>
public readonly struct ExceptionShould<TException>
    where TException : Exception
{
    private readonly ShouldSite _site;
    private readonly string? _before;
    private readonly string _name;

    internal ExceptionShould(TException exception, ShouldSite site, string? before, string name)
    {
        Which = exception;
        _site = site;
        _before = before;
        _name = name;
    }

    /// <summary>The exception, or null after a failure that a <see cref="VerifyScope"/> recorded.</summary>
    public TException Which { get; }

    /// <summary>The exception, to continue with its members.</summary>
    public TException And => Which;

    /// <summary>The text of the calls after <c>Should()</c> up to this one, such as <c>Throw&lt;FormatException&gt;()</c>.</summary>
    private string Text => (_before is null ? "" : _before + ".") + _name + "<" + FluentFailure.TypeName<TException>() + ">()";

    /// <summary>
    /// Checks that the exception's message matches <paramref name="pattern"/>, where <c>*</c> matches
    /// any text and <c>?</c> one character. The match is ordinal, and a <c>\r\n</c> line break
    /// matches a <c>\n</c>, so a message written with <see cref="Environment.NewLine"/> matches on every OS.
    /// </summary>
    /// <param name="pattern">The message, with wildcards.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pattern"/> is null.</exception>
    public ExceptionShould<TException> WithMessage(string pattern, string because = "", params object[] becauseArgs)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (Which is not null && !Wildcard.Matches(Which.Message.Replace("\r\n", "\n"), pattern.Replace("\r\n", "\n")))
        {
            var shown = FluentFailure.Value(pattern);
            FluentFailure.FailOther(_site, Text + ".WithMessage(" + shown + ")", FluentFailure.Value(Which.Message), shown, because, becauseArgs, null, Which);
        }

        return this;
    }

    /// <summary>Checks that the exception's inner exception is a <typeparamref name="TInner"/>, or an exception derived from it.</summary>
    /// <typeparam name="TInner">The type of the inner exception.</typeparam>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <returns>The checks of the inner exception.</returns>
    public ExceptionShould<TInner> WithInnerException<TInner>(string because = "", params object[] becauseArgs)
        where TInner : Exception
    {
        if (Which is null)
        {
            return default;
        }

        if (Which.InnerException is TInner inner)
        {
            return new(inner, _site, Text, "WithInnerException");
        }

        var actual = Which.InnerException is { } other ? FluentFailure.Described(other) : "no inner exception";
        FluentFailure.FailOther(_site, Text + ".WithInnerException<" + FluentFailure.TypeName<TInner>() + ">()", actual, FluentFailure.TypeName<TInner>(), because, becauseArgs, null, Which);
        return default;
    }
}

/// <summary>The checks on the task that <c>ThrowAsync</c> returns, so they can follow it before the <c>await</c>.</summary>
public static class ExceptionShouldExtensions
{
    /// <summary>Awaits the task, then checks the message as <see cref="ExceptionShould{TException}.WithMessage"/> does.</summary>
    /// <typeparam name="TException">The type the check named.</typeparam>
    /// <param name="task">The task of a <c>ThrowAsync</c> or <c>ThrowExactlyAsync</c> call.</param>
    /// <param name="pattern">The message, with wildcards.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public static async Task<ExceptionShould<TException>> WithMessage<TException>(this Task<ExceptionShould<TException>> task, string pattern, string because = "", params object[] becauseArgs)
        where TException : Exception
    {
        ArgumentNullException.ThrowIfNull(task);
        var should = await task.ConfigureAwait(false);
        return should.WithMessage(pattern, because, becauseArgs);
    }
}

/// <summary>The checks that <see cref="ActionShould"/> and <see cref="AsyncActionShould"/> share.</summary>
internal static class ThrowChecks
{
    /// <summary>Fails unless <paramref name="thrown"/> is a <typeparamref name="TException"/>. <paramref name="missing"/> is true when the subject is null, so nothing ran.</summary>
    public static ExceptionShould<TException> Expect<TException>(ShouldSite site, bool missing, Exception? thrown, string name, bool exactly, string because, object[] becauseArgs)
        where TException : Exception
    {
        if (thrown is TException expected && (!exactly || expected.GetType() == typeof(TException)))
        {
            return new(expected, site, null, name);
        }

        var type = FluentFailure.TypeName<TException>();
        var call = name + "<" + type + ">()";
        var wanted = exactly ? "exactly " + type : type;
        if (missing)
        {
            FluentFailure.Fail(site, call, "null", wanted, because, becauseArgs);
        }
        else
        {
            var actual = thrown is null ? "nothing thrown" : FluentFailure.Described(thrown);
            FluentFailure.FailOther(site, call, actual, wanted, because, becauseArgs, null, thrown);
        }

        return default;
    }

    public static void ExpectNone(ShouldSite site, bool missing, Exception? thrown, string name, string because, object[] becauseArgs)
    {
        if (missing)
        {
            FluentFailure.Fail(site, name + "()", "null", "nothing thrown", because, becauseArgs);
        }
        else if (thrown is not null)
        {
            FluentFailure.FailOther(site, name + "()", FluentFailure.Described(thrown), "nothing thrown", because, becauseArgs, null, thrown);
        }
    }
}

/// <summary>Matches text with a pattern where <c>*</c> matches any text and <c>?</c> one character.</summary>
internal static class Wildcard
{
    public static bool Matches(string text, string pattern)
    {
        int at = 0, next = 0, star = -1, resume = 0;
        while (at < text.Length)
        {
            if (next < pattern.Length && pattern[next] == '*')
            {
                star = next++;
                resume = at;
            }
            else if (next < pattern.Length && (pattern[next] == '?' || pattern[next] == text[at]))
            {
                at++;
                next++;
            }
            else if (star >= 0)
            {
                next = star + 1;
                at = ++resume;
            }
            else
            {
                return false;
            }
        }

        while (next < pattern.Length && pattern[next] == '*')
        {
            next++;
        }

        return next == pattern.Length;
    }
}
