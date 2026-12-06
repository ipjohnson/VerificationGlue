using System;
using System.ComponentModel;
using System.Threading;

namespace VerificationGlue;

/// <summary>
/// The comparers that <c>VerifyEquivalent</c> and <c>CheckEquivalent</c> find by the types of their
/// two values. The generator registers one for each pair of types from a module initializer. A call
/// whose values have one type looks up the pair of that type with itself.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class EquivalenceComparers
{
    /// <summary>
    /// Registers the comparer of <typeparamref name="TActual"/> and <typeparamref name="TExpected"/>.
    /// When the pair already has a comparer, the first one stays.
    /// </summary>
    /// <typeparam name="TActual">The type of the actual value.</typeparam>
    /// <typeparam name="TExpected">The type of the expected value.</typeparam>
    /// <param name="comparer">
    /// Compares the actual value with the expected value and adds each difference to the
    /// <see cref="EquivalenceDifferences"/>. It gets the options of the call, or null for a call without options.
    /// </param>
    public static void Register<TActual, TExpected>(Action<TActual, TExpected, EquivalenceOptions<TExpected>?, EquivalenceDifferences> comparer)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        Interlocked.CompareExchange(ref Registered<TActual, TExpected>.Comparer, comparer, null);
    }

    /// <summary>The comparer registered for the pair, or null.</summary>
    internal static Action<TActual, TExpected, EquivalenceOptions<TExpected>?, EquivalenceDifferences>? Find<TActual, TExpected>() =>
        Volatile.Read(ref Registered<TActual, TExpected>.Comparer);

    private static class Registered<TActual, TExpected>
    {
        public static Action<TActual, TExpected, EquivalenceOptions<TExpected>?, EquivalenceDifferences>? Comparer;
    }
}
