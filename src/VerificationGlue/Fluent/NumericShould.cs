using System;
using System.Globalization;
using System.Numerics;

namespace VerificationGlue.Fluent;

/// <summary>The checks of a number, such as an <see cref="int"/>, a <see cref="double"/> or a <see cref="decimal"/>.</summary>
/// <typeparam name="T">The type of the number.</typeparam>
public readonly struct NumericShould<T>
    where T : struct, INumber<T>
{
    internal NumericShould(T subject, ShouldSite site)
    {
        Subject = subject;
        Site = site;
    }

    /// <summary>The value the checks look at.</summary>
    public T Subject { get; }

    internal ShouldSite Site { get; }

    /// <summary>Checks that the subject equals <paramref name="expected"/>. The failure gives the difference.</summary>
    /// <param name="expected">The value the subject must equal.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> Be(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Be<T>(Site, Subject, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject does not equal <paramref name="unexpected"/>.</summary>
    /// <param name="unexpected">The value the subject must not equal.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> NotBe(T unexpected, string because = "", params object[] becauseArgs)
    {
        Numbers.NotBe<T>(Site, Subject, unexpected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is greater than <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must be greater than.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> BeGreaterThan(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Compare<T>(Site, Subject, Relation.GreaterThan, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is greater than or equal to <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must be at least.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> BeGreaterThanOrEqualTo(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Compare<T>(Site, Subject, Relation.GreaterThanOrEqualTo, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is less than <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must be less than.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> BeLessThan(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Compare<T>(Site, Subject, Relation.LessThan, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is less than or equal to <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must be at most.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> BeLessThanOrEqualTo(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Compare<T>(Site, Subject, Relation.LessThanOrEqualTo, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is between <paramref name="minimum"/> and <paramref name="maximum"/>, both included.</summary>
    /// <param name="minimum">The least value the subject may have.</param>
    /// <param name="maximum">The greatest value the subject may have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> BeInRange(T minimum, T maximum, string because = "", params object[] becauseArgs)
    {
        Numbers.InRange<T>(Site, Subject, minimum, maximum, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is greater than 0.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> BePositive(string because = "", params object[] becauseArgs)
    {
        Numbers.Sign<T>(Site, Subject, positive: true, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is less than 0.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NumericShould<T>> BeNegative(string because = "", params object[] becauseArgs)
    {
        Numbers.Sign<T>(Site, Subject, positive: false, because, becauseArgs);
        return new(this);
    }
}

/// <summary>The checks of a nullable number. A comparison fails when the subject is null.</summary>
/// <typeparam name="T">The type of the number.</typeparam>
public readonly struct NullableNumericShould<T>
    where T : struct, INumber<T>
{
    internal NullableNumericShould(T? subject, ShouldSite site)
    {
        Subject = subject;
        Site = site;
    }

    /// <summary>The value the checks look at.</summary>
    public T? Subject { get; }

    internal ShouldSite Site { get; }

    /// <summary>Checks that the subject has a value.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> HaveValue(string because = "", params object[] becauseArgs)
    {
        NullChecks.HasValue(Site, Subject, "HaveValue()", "a value", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject has no value.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> NotHaveValue(string because = "", params object[] becauseArgs)
    {
        NullChecks.IsNull(Site, Subject, "NotHaveValue()", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is null. It passes and fails as <see cref="NotHaveValue"/> does.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> BeNull(string because = "", params object[] becauseArgs)
    {
        NullChecks.IsNull(Site, Subject, "BeNull()", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is not null. It passes and fails as <see cref="HaveValue"/> does.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> NotBeNull(string because = "", params object[] becauseArgs)
    {
        NullChecks.HasValue(Site, Subject, "NotBeNull()", "not null", because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject equals <paramref name="expected"/>. The failure gives the difference.</summary>
    /// <param name="expected">The value the subject must equal, or null.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> Be(T? expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Be(Site, Subject, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject does not equal <paramref name="unexpected"/>.</summary>
    /// <param name="unexpected">The value the subject must not equal, or null.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> NotBe(T? unexpected, string because = "", params object[] becauseArgs)
    {
        Numbers.NotBe(Site, Subject, unexpected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is greater than <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must be greater than.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> BeGreaterThan(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Compare(Site, Subject, Relation.GreaterThan, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is greater than or equal to <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must be at least.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> BeGreaterThanOrEqualTo(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Compare(Site, Subject, Relation.GreaterThanOrEqualTo, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is less than <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must be less than.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> BeLessThan(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Compare(Site, Subject, Relation.LessThan, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is less than or equal to <paramref name="expected"/>.</summary>
    /// <param name="expected">The value the subject must be at most.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> BeLessThanOrEqualTo(T expected, string because = "", params object[] becauseArgs)
    {
        Numbers.Compare(Site, Subject, Relation.LessThanOrEqualTo, expected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is between <paramref name="minimum"/> and <paramref name="maximum"/>, both included.</summary>
    /// <param name="minimum">The least value the subject may have.</param>
    /// <param name="maximum">The greatest value the subject may have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> BeInRange(T minimum, T maximum, string because = "", params object[] becauseArgs)
    {
        Numbers.InRange(Site, Subject, minimum, maximum, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is greater than 0.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> BePositive(string because = "", params object[] becauseArgs)
    {
        Numbers.Sign(Site, Subject, positive: true, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject is less than 0.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<NullableNumericShould<T>> BeNegative(string because = "", params object[] becauseArgs)
    {
        Numbers.Sign(Site, Subject, positive: false, because, becauseArgs);
        return new(this);
    }
}

/// <summary>
/// <c>BeApproximately</c> for <see cref="float"/>, <see cref="double"/> and <see cref="decimal"/>, and their
/// nullable forms. A subject equal to the expected value passes, so an infinity is approximately itself.
/// An expected value of NaN throws <see cref="ArgumentException"/>, because no value is near it.
/// </summary>
public static class ApproximateShouldExtensions
{
    /// <summary>Checks that the subject differs from <paramref name="expected"/> by at most <paramref name="precision"/>.</summary>
    /// <param name="should">The checks of the subject.</param>
    /// <param name="expected">The value the subject must be near.</param>
    /// <param name="precision">The largest difference that passes. It must not be negative.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public static ShouldResult<NumericShould<double>> BeApproximately(this NumericShould<double> should, double expected, double precision, string because = "", params object[] becauseArgs)
    {
        Numbers.Approximately<double>(should.Site, should.Subject, expected, precision, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeApproximately(NumericShould{double}, double, double, string, object[])"/>
    public static ShouldResult<NumericShould<float>> BeApproximately(this NumericShould<float> should, float expected, float precision, string because = "", params object[] becauseArgs)
    {
        Numbers.Approximately<float>(should.Site, should.Subject, expected, precision, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeApproximately(NumericShould{double}, double, double, string, object[])"/>
    public static ShouldResult<NumericShould<decimal>> BeApproximately(this NumericShould<decimal> should, decimal expected, decimal precision, string because = "", params object[] becauseArgs)
    {
        Numbers.Approximately<decimal>(should.Site, should.Subject, expected, precision, because, becauseArgs);
        return new(should);
    }

    /// <summary>Checks that the subject has a value that differs from <paramref name="expected"/> by at most <paramref name="precision"/>.</summary>
    /// <param name="should">The checks of the subject.</param>
    /// <param name="expected">The value the subject must be near.</param>
    /// <param name="precision">The largest difference that passes. It must not be negative.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public static ShouldResult<NullableNumericShould<double>> BeApproximately(this NullableNumericShould<double> should, double expected, double precision, string because = "", params object[] becauseArgs)
    {
        Numbers.Approximately(should.Site, should.Subject, expected, precision, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeApproximately(NullableNumericShould{double}, double, double, string, object[])"/>
    public static ShouldResult<NullableNumericShould<float>> BeApproximately(this NullableNumericShould<float> should, float expected, float precision, string because = "", params object[] becauseArgs)
    {
        Numbers.Approximately(should.Site, should.Subject, expected, precision, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeApproximately(NullableNumericShould{double}, double, double, string, object[])"/>
    public static ShouldResult<NullableNumericShould<decimal>> BeApproximately(this NullableNumericShould<decimal> should, decimal expected, decimal precision, string because = "", params object[] becauseArgs)
    {
        Numbers.Approximately(should.Site, should.Subject, expected, precision, because, becauseArgs);
        return new(should);
    }
}

internal enum Relation
{
    GreaterThan,
    GreaterThanOrEqualTo,
    LessThan,
    LessThanOrEqualTo,
}

/// <summary>The checks that <see cref="NumericShould{T}"/> and <see cref="NullableNumericShould{T}"/> share.</summary>
internal static class Numbers
{
    public static void Be<T>(ShouldSite site, T? actual, T? expected, string because, object[] becauseArgs)
        where T : struct, INumber<T>
    {
        if (!Nullable.Equals(actual, expected))
        {
            FluentFailure.Fail(site, "Be(" + FluentFailure.Value(expected) + ")", FluentFailure.Value(actual), FluentFailure.Value(expected), because, becauseArgs, Difference(actual, expected));
        }
    }

    public static void NotBe<T>(ShouldSite site, T? actual, T? unexpected, string because, object[] becauseArgs)
        where T : struct, INumber<T>
    {
        if (Nullable.Equals(actual, unexpected))
        {
            FluentFailure.Fail(site, "NotBe(" + FluentFailure.Value(unexpected) + ")", FluentFailure.Value(actual), "not " + FluentFailure.Value(unexpected), because, becauseArgs);
        }
    }

    public static void Compare<T>(ShouldSite site, T? actual, Relation relation, T bound, string because, object[] becauseArgs)
        where T : struct, INumber<T>
    {
        if (actual is { } value && relation switch
            {
                Relation.GreaterThan => value > bound,
                Relation.GreaterThanOrEqualTo => value >= bound,
                Relation.LessThan => value < bound,
                _ => value <= bound,
            })
        {
            return;
        }

        var (name, words) = relation switch
        {
            Relation.GreaterThan => ("BeGreaterThan", "greater than "),
            Relation.GreaterThanOrEqualTo => ("BeGreaterThanOrEqualTo", "greater than or equal to "),
            Relation.LessThan => ("BeLessThan", "less than "),
            _ => ("BeLessThanOrEqualTo", "less than or equal to "),
        };
        var shown = FluentFailure.Value(bound);
        FluentFailure.Fail(site, name + "(" + shown + ")", FluentFailure.Value(actual), words + shown, because, becauseArgs);
    }

    public static void InRange<T>(ShouldSite site, T? actual, T minimum, T maximum, string because, object[] becauseArgs)
        where T : struct, INumber<T>
    {
        if (actual is { } value && value >= minimum && value <= maximum)
        {
            return;
        }

        var low = FluentFailure.Value(minimum);
        var high = FluentFailure.Value(maximum);
        FluentFailure.Fail(site, "BeInRange(" + low + ", " + high + ")", FluentFailure.Value(actual), "between " + low + " and " + high, because, becauseArgs);
    }

    public static void Sign<T>(ShouldSite site, T? actual, bool positive, string because, object[] becauseArgs)
        where T : struct, INumber<T>
    {
        if (actual is { } value && (positive ? value > T.Zero : value < T.Zero))
        {
            return;
        }

        FluentFailure.Fail(site, positive ? "BePositive()" : "BeNegative()", FluentFailure.Value(actual), (positive ? "greater than " : "less than ") + FluentFailure.Value(T.Zero), because, becauseArgs);
    }

    public static void Approximately<T>(ShouldSite site, T? actual, T expected, T precision, string because, object[] becauseArgs)
        where T : struct, INumber<T>
    {
        if (precision < T.Zero || T.IsNaN(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision), precision, "The precision must be 0 or more.");
        }

        if (T.IsNaN(expected))
        {
            throw new ArgumentException("No value is near NaN. Check for NaN with Be.", nameof(expected));
        }

        if (actual is { } value && (value == expected || T.Abs(value - expected) <= precision))
        {
            return;
        }

        var shownExpected = FluentFailure.Value(expected);
        var shownPrecision = FluentFailure.Value(precision);
        var detail = actual is { } found ? "differs by " + Shown(T.Abs(found - expected)) : null;
        FluentFailure.Fail(site, "BeApproximately(" + shownExpected + ", " + shownPrecision + ")", FluentFailure.Value(actual), shownExpected + " within " + shownPrecision, because, becauseArgs, detail);
    }

    /// <summary>
    /// How far the actual value is from the expected one, such as <c>3 less than expected</c>. Null
    /// when either is null or not a number, or when the difference does not fit in <typeparamref name="T"/>.
    /// </summary>
    private static string? Difference<T>(T? actual, T? expected)
        where T : struct, INumber<T>
    {
        if (actual is not { } found || expected is not { } wanted || T.IsNaN(found) || T.IsNaN(wanted))
        {
            return null;
        }

        T difference;
        try
        {
            difference = checked(found > wanted ? found - wanted : wanted - found);
        }
        catch (OverflowException)
        {
            return null;
        }

        if (!T.IsFinite(difference) || difference < T.Zero)
        {
            return null;
        }

        return Shown(difference) + (found > wanted ? " more than expected" : " less than expected");
    }

    /// <summary>
    /// A difference as a failure shows it. A <see cref="double"/> keeps 12 significant digits and a
    /// <see cref="float"/> 6, so the error of the subtraction, such as <c>0.004999999999999977</c>, is not shown.
    /// </summary>
    private static string Shown<T>(T difference) => difference switch
    {
        double number => number.ToString("G12", CultureInfo.InvariantCulture),
        float number => number.ToString("G6", CultureInfo.InvariantCulture),
        _ => FluentFailure.Value(difference),
    };
}
