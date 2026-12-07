using System;

namespace VerificationGlue.Fluent;

/// <summary>
/// The ordering checks of a subject whose type implements <see cref="IComparable{T}"/> and gets
/// <see cref="ObjectShould{T}"/>, such as <see cref="DateTime"/>, <see cref="DateTimeOffset"/>,
/// <see cref="TimeSpan"/>, <see cref="DateOnly"/>, <see cref="TimeOnly"/>, <see cref="Guid"/> and
/// <see cref="Version"/>, and of the nullable form of such a value type. They compare with
/// <see cref="IComparable{T}.CompareTo"/>. A null subject fails each of them.
/// </summary>
// RS0026 flags each check because it has two overloads with optional parameters. Their receivers,
// ObjectShould<T> and ObjectShould<T?>, never both apply, and the optional parameters are because and becauseArgs.
#pragma warning disable RS0026
public static class ComparableShouldExtensions
{
    /// <summary>Checks that the subject is greater than <paramref name="expected"/>.</summary>
    /// <typeparam name="T">The type of the subject.</typeparam>
    /// <param name="should">The checks of the subject.</param>
    /// <param name="expected">The value the subject must be greater than.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public static ShouldResult<ObjectShould<T>> BeGreaterThan<T>(this ObjectShould<T> should, T expected, string because = "", params object[] becauseArgs)
        where T : IComparable<T>?
    {
        Comparables.Compare(should.Site, should.Subject, Relation.GreaterThan, expected, because, becauseArgs);
        return new(should);
    }

    /// <summary>Checks that the subject is greater than or equal to <paramref name="expected"/>.</summary>
    /// <typeparam name="T">The type of the subject.</typeparam>
    /// <param name="should">The checks of the subject.</param>
    /// <param name="expected">The value the subject must be at least.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public static ShouldResult<ObjectShould<T>> BeGreaterThanOrEqualTo<T>(this ObjectShould<T> should, T expected, string because = "", params object[] becauseArgs)
        where T : IComparable<T>?
    {
        Comparables.Compare(should.Site, should.Subject, Relation.GreaterThanOrEqualTo, expected, because, becauseArgs);
        return new(should);
    }

    /// <summary>Checks that the subject is less than <paramref name="expected"/>.</summary>
    /// <typeparam name="T">The type of the subject.</typeparam>
    /// <param name="should">The checks of the subject.</param>
    /// <param name="expected">The value the subject must be less than.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public static ShouldResult<ObjectShould<T>> BeLessThan<T>(this ObjectShould<T> should, T expected, string because = "", params object[] becauseArgs)
        where T : IComparable<T>?
    {
        Comparables.Compare(should.Site, should.Subject, Relation.LessThan, expected, because, becauseArgs);
        return new(should);
    }

    /// <summary>Checks that the subject is less than or equal to <paramref name="expected"/>.</summary>
    /// <typeparam name="T">The type of the subject.</typeparam>
    /// <param name="should">The checks of the subject.</param>
    /// <param name="expected">The value the subject must be at most.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public static ShouldResult<ObjectShould<T>> BeLessThanOrEqualTo<T>(this ObjectShould<T> should, T expected, string because = "", params object[] becauseArgs)
        where T : IComparable<T>?
    {
        Comparables.Compare(should.Site, should.Subject, Relation.LessThanOrEqualTo, expected, because, becauseArgs);
        return new(should);
    }

    /// <summary>Checks that the subject is between <paramref name="minimum"/> and <paramref name="maximum"/>, both included.</summary>
    /// <typeparam name="T">The type of the subject.</typeparam>
    /// <param name="should">The checks of the subject.</param>
    /// <param name="minimum">The least value the subject may have.</param>
    /// <param name="maximum">The greatest value the subject may have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public static ShouldResult<ObjectShould<T>> BeInRange<T>(this ObjectShould<T> should, T minimum, T maximum, string because = "", params object[] becauseArgs)
        where T : IComparable<T>?
    {
        Comparables.InRange(should.Site, should.Subject, minimum, maximum, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeGreaterThan{T}(ObjectShould{T}, T, string, object[])"/>
    public static ShouldResult<ObjectShould<T?>> BeGreaterThan<T>(this ObjectShould<T?> should, T expected, string because = "", params object[] becauseArgs)
        where T : struct, IComparable<T>
    {
        Comparables.Compare(should.Site, should.Subject, Relation.GreaterThan, expected, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeGreaterThanOrEqualTo{T}(ObjectShould{T}, T, string, object[])"/>
    public static ShouldResult<ObjectShould<T?>> BeGreaterThanOrEqualTo<T>(this ObjectShould<T?> should, T expected, string because = "", params object[] becauseArgs)
        where T : struct, IComparable<T>
    {
        Comparables.Compare(should.Site, should.Subject, Relation.GreaterThanOrEqualTo, expected, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeLessThan{T}(ObjectShould{T}, T, string, object[])"/>
    public static ShouldResult<ObjectShould<T?>> BeLessThan<T>(this ObjectShould<T?> should, T expected, string because = "", params object[] becauseArgs)
        where T : struct, IComparable<T>
    {
        Comparables.Compare(should.Site, should.Subject, Relation.LessThan, expected, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeLessThanOrEqualTo{T}(ObjectShould{T}, T, string, object[])"/>
    public static ShouldResult<ObjectShould<T?>> BeLessThanOrEqualTo<T>(this ObjectShould<T?> should, T expected, string because = "", params object[] becauseArgs)
        where T : struct, IComparable<T>
    {
        Comparables.Compare(should.Site, should.Subject, Relation.LessThanOrEqualTo, expected, because, becauseArgs);
        return new(should);
    }

    /// <inheritdoc cref="BeInRange{T}(ObjectShould{T}, T, T, string, object[])"/>
    public static ShouldResult<ObjectShould<T?>> BeInRange<T>(this ObjectShould<T?> should, T minimum, T maximum, string because = "", params object[] becauseArgs)
        where T : struct, IComparable<T>
    {
        Comparables.InRange(should.Site, should.Subject, minimum, maximum, because, becauseArgs);
        return new(should);
    }
}
#pragma warning restore RS0026

/// <summary>
/// The ordering checks of <see cref="ComparableShouldExtensions"/>, and the failures they share with
/// the comparisons of <see cref="Numbers"/>.
/// </summary>
internal static class Comparables
{
    public static void Compare<T>(ShouldSite site, T actual, Relation relation, T bound, string because, object[] becauseArgs)
        where T : IComparable<T>?
    {
        if (actual is null || !Holds(relation, actual.CompareTo(bound)))
        {
            FailCompare(site, FluentFailure.Value<T?>(actual), relation, FluentFailure.Value(bound), because, becauseArgs);
        }
    }

    public static void Compare<T>(ShouldSite site, T? actual, Relation relation, T bound, string because, object[] becauseArgs)
        where T : struct, IComparable<T>
    {
        if (actual is not { } value || !Holds(relation, value.CompareTo(bound)))
        {
            FailCompare(site, FluentFailure.Value(actual), relation, FluentFailure.Value(bound), because, becauseArgs);
        }
    }

    public static void InRange<T>(ShouldSite site, T actual, T minimum, T maximum, string because, object[] becauseArgs)
        where T : IComparable<T>?
    {
        if (actual is null || actual.CompareTo(minimum) < 0 || actual.CompareTo(maximum) > 0)
        {
            FailInRange(site, FluentFailure.Value<T?>(actual), FluentFailure.Value(minimum), FluentFailure.Value(maximum), because, becauseArgs);
        }
    }

    public static void InRange<T>(ShouldSite site, T? actual, T minimum, T maximum, string because, object[] becauseArgs)
        where T : struct, IComparable<T>
    {
        if (actual is not { } value || value.CompareTo(minimum) < 0 || value.CompareTo(maximum) > 0)
        {
            FailInRange(site, FluentFailure.Value(actual), FluentFailure.Value(minimum), FluentFailure.Value(maximum), because, becauseArgs);
        }
    }

    /// <summary>Fails a comparison with the check text <c>BeGreaterThan(bound)</c> and the expected value <c>greater than bound</c>.</summary>
    public static void FailCompare(ShouldSite site, string actual, Relation relation, string bound, string because, object[] becauseArgs)
    {
        var (name, words) = relation switch
        {
            Relation.GreaterThan => ("BeGreaterThan", "greater than "),
            Relation.GreaterThanOrEqualTo => ("BeGreaterThanOrEqualTo", "greater than or equal to "),
            Relation.LessThan => ("BeLessThan", "less than "),
            _ => ("BeLessThanOrEqualTo", "less than or equal to "),
        };
        FluentFailure.Fail(site, name + "(" + bound + ")", actual, words + bound, because, becauseArgs);
    }

    /// <summary>Fails a range check with the check text <c>BeInRange(low, high)</c> and the expected value <c>between low and high</c>.</summary>
    public static void FailInRange(ShouldSite site, string actual, string low, string high, string because, object[] becauseArgs) =>
        FluentFailure.Fail(site, "BeInRange(" + low + ", " + high + ")", actual, "between " + low + " and " + high, because, becauseArgs);

    private static bool Holds(Relation relation, int order) => relation switch
    {
        Relation.GreaterThan => order > 0,
        Relation.GreaterThanOrEqualTo => order >= 0,
        Relation.LessThan => order < 0,
        _ => order <= 0,
    };
}
