using System.Collections.Generic;

namespace VerificationGlue.Fluent;

/// <summary>The checks of a value of any type, which <c>Should()</c> returns when no other family fits.</summary>
/// <typeparam name="T">The static type of the subject.</typeparam>
/// <remarks>
/// A type that implements <see cref="System.IComparable{T}"/>, such as <see cref="System.DateTime"/> or
/// <see cref="System.TimeSpan"/>, and its nullable form also get the ordering checks of <see cref="ComparableShouldExtensions"/>.
/// </remarks>
public readonly struct ObjectShould<T>
{
    private readonly ShouldSite _site;

    internal ObjectShould(T subject, ShouldSite site)
    {
        Subject = subject;
        _site = site;
    }

    /// <summary>The value the checks look at.</summary>
    public T Subject { get; }

    internal ShouldSite Site => _site;

    /// <summary>Checks that the subject equals <paramref name="expected"/> by <see cref="EqualityComparer{T}.Default"/>.</summary>
    /// <param name="expected">The value the subject must equal.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<ObjectShould<T>> Be(T expected, string because = "", params object[] becauseArgs)
    {
        if (!EqualityComparer<T>.Default.Equals(Subject, expected))
        {
            FluentFailure.Fail(_site, "Be(" + FluentFailure.Value(expected) + ")", FluentFailure.Value(Subject), FluentFailure.Value(expected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject does not equal <paramref name="unexpected"/> by <see cref="EqualityComparer{T}.Default"/>.</summary>
    /// <param name="unexpected">The value the subject must not equal.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<ObjectShould<T>> NotBe(T unexpected, string because = "", params object[] becauseArgs)
    {
        if (EqualityComparer<T>.Default.Equals(Subject, unexpected))
        {
            FluentFailure.Fail(_site, "NotBe(" + FluentFailure.Value(unexpected) + ")", FluentFailure.Value(Subject), "not " + FluentFailure.Value(unexpected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is null.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<ObjectShould<T>> BeNull(string because = "", params object[] becauseArgs)
    {
        if (Subject is not null)
        {
            FluentFailure.Fail(_site, "BeNull()", FluentFailure.Value(Subject), "null", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is not null.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<ObjectShould<T>> NotBeNull(string because = "", params object[] becauseArgs)
    {
        if (Subject is null)
        {
            FluentFailure.Fail(_site, "NotBeNull()", "null", "not null", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is the same instance as <paramref name="expected"/>. A value type is never the same instance.</summary>
    /// <param name="expected">The instance the subject must be.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<ObjectShould<T>> BeSameAs(T expected, string because = "", params object[] becauseArgs)
    {
        if (!ReferenceEquals(Subject, expected))
        {
            FluentFailure.Fail(_site, "BeSameAs(" + FluentFailure.Value(expected) + ")", FluentFailure.Value(Subject), "the same instance as " + FluentFailure.Value(expected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is not the same instance as <paramref name="unexpected"/>.</summary>
    /// <param name="unexpected">The instance the subject must not be.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<ObjectShould<T>> NotBeSameAs(T unexpected, string because = "", params object[] becauseArgs)
    {
        if (ReferenceEquals(Subject, unexpected))
        {
            FluentFailure.Fail(_site, "NotBeSameAs(" + FluentFailure.Value(unexpected) + ")", FluentFailure.Value(Subject), "another instance than " + FluentFailure.Value(unexpected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the run-time type of the subject is exactly <typeparamref name="TExpected"/>. A derived type fails.</summary>
    /// <typeparam name="TExpected">The type the subject must have.</typeparam>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <returns>A result whose <c>Which</c> is the subject as a <typeparamref name="TExpected"/>, or default after a failure that a scope recorded.</returns>
    public ShouldResult<ObjectShould<T>, TExpected> BeOfType<TExpected>(string because = "", params object[] becauseArgs)
    {
        if (Subject is TExpected typed && typed.GetType() == typeof(TExpected))
        {
            return new(this, typed);
        }

        FluentFailure.FailOther(_site, "BeOfType<" + FluentFailure.TypeName<TExpected>() + ">()", RunTimeType(), FluentFailure.TypeName<TExpected>(), because, becauseArgs);
        return new(this, default!);
    }

    /// <summary>Checks that the subject is a <typeparamref name="TExpected"/>, or of a type derived from it or that implements it.</summary>
    /// <typeparam name="TExpected">The type the subject must convert to.</typeparam>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <returns>A result whose <c>Which</c> is the subject as a <typeparamref name="TExpected"/>, or default after a failure that a scope recorded.</returns>
    public ShouldResult<ObjectShould<T>, TExpected> BeAssignableTo<TExpected>(string because = "", params object[] becauseArgs)
    {
        if (Subject is TExpected typed)
        {
            return new(this, typed);
        }

        FluentFailure.FailOther(_site, "BeAssignableTo<" + FluentFailure.TypeName<TExpected>() + ">()", RunTimeType(), FluentFailure.TypeName<TExpected>(), because, becauseArgs);
        return new(this, default!);
    }

    private string RunTimeType() => Subject is null ? "null" : VerifyFailure.TypeName(Subject.GetType());
}

/// <summary>The checks of a <see cref="bool"/>.</summary>
public readonly struct BooleanShould
{
    private readonly ShouldSite _site;

    internal BooleanShould(bool subject, ShouldSite site)
    {
        Subject = subject;
        _site = site;
    }

    /// <summary>The value the checks look at.</summary>
    public bool Subject { get; }

    /// <summary>Checks that the subject is true.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<BooleanShould> BeTrue(string because = "", params object[] becauseArgs)
    {
        Booleans.Be(_site, Subject, true, "BeTrue()", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is false.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<BooleanShould> BeFalse(string because = "", params object[] becauseArgs)
    {
        Booleans.Be(_site, Subject, false, "BeFalse()", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject equals <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<BooleanShould> Be(bool expected, string because = "", params object[] becauseArgs)
    {
        Booleans.Be(_site, Subject, expected, null, because, becauseArgs);
        return new(this);
    }
}

/// <summary>The checks of a nullable <see cref="bool"/>. <c>BeTrue</c> and <c>BeFalse</c> fail when the subject is null.</summary>
public readonly struct NullableBooleanShould
{
    private readonly ShouldSite _site;

    internal NullableBooleanShould(bool? subject, ShouldSite site)
    {
        Subject = subject;
        _site = site;
    }

    /// <summary>The value the checks look at.</summary>
    public bool? Subject { get; }

    /// <summary>Checks that the subject is true.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableBooleanShould> BeTrue(string because = "", params object[] becauseArgs)
    {
        Booleans.Be(_site, Subject, true, "BeTrue()", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is false.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableBooleanShould> BeFalse(string because = "", params object[] becauseArgs)
    {
        Booleans.Be(_site, Subject, false, "BeFalse()", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject equals <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must have, or null.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableBooleanShould> Be(bool? expected, string because = "", params object[] becauseArgs)
    {
        Booleans.Be(_site, Subject, expected, null, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is null.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableBooleanShould> BeNull(string because = "", params object[] becauseArgs)
    {
        NullChecks.IsNull(_site, Subject, "BeNull()", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is not null.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableBooleanShould> NotBeNull(string because = "", params object[] becauseArgs)
    {
        NullChecks.HasValue(_site, Subject, "NotBeNull()", "not null", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject has a value. It passes and fails as <see cref="NotBeNull"/> does.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableBooleanShould> HaveValue(string because = "", params object[] becauseArgs)
    {
        NullChecks.HasValue(_site, Subject, "HaveValue()", "a value", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject has no value. It passes and fails as <see cref="BeNull"/> does.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableBooleanShould> NotHaveValue(string because = "", params object[] becauseArgs)
    {
        NullChecks.IsNull(_site, Subject, "NotHaveValue()", because, becauseArgs);
        return new(this);
    }
}

/// <summary>The checks that <see cref="BooleanShould"/> and <see cref="NullableBooleanShould"/> share.</summary>
internal static class Booleans
{
    /// <summary>Fails when <paramref name="actual"/> is not <paramref name="expected"/>. A null <paramref name="call"/> names the check <c>Be(expected)</c>.</summary>
    public static void Be(ShouldSite site, bool? actual, bool? expected, string? call, string because, object[] becauseArgs)
    {
        if (actual != expected)
        {
            var shown = FluentFailure.Value(expected);
            FluentFailure.Fail(site, call ?? "Be(" + shown + ")", FluentFailure.Value(actual), shown, because, becauseArgs);
        }
    }
}
