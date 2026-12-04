namespace VerificationGlue.Fluent;

/// <summary>What a passed check returns. <see cref="And"/> continues the chain on the same subject.</summary>
/// <typeparam name="TShould">The checks of the subject.</typeparam>
public readonly struct ShouldResult<TShould>
{
    /// <summary>Creates the result of a check, for a custom check that returns it.</summary>
    /// <param name="and">The checks of the subject.</param>
    public ShouldResult(TShould and)
    {
        And = and;
    }

    /// <summary>The checks of the same subject.</summary>
    public TShould And { get; }
}

/// <summary>
/// What a passed check returns when it also gives a value: <see cref="And"/> continues the chain on
/// the same subject, and <see cref="Which"/> is the value, such as the one item of a collection.
/// </summary>
/// <typeparam name="TShould">The checks of the subject.</typeparam>
/// <typeparam name="TWhich">The type of the value.</typeparam>
public readonly struct ShouldResult<TShould, TWhich>
{
    /// <summary>Creates the result of a check, for a custom check that returns it.</summary>
    /// <param name="and">The checks of the subject.</param>
    /// <param name="which">The value the check gives.</param>
    public ShouldResult(TShould and, TWhich which)
    {
        And = and;
        Which = which;
    }

    /// <summary>The checks of the same subject.</summary>
    public TShould And { get; }

    /// <summary>The value the check gives, such as the subject cast to the type a type check named.</summary>
    public TWhich Which { get; }
}
