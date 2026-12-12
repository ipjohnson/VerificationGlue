using System;
using System.Collections.Generic;

namespace VerificationGlue.Data;

/// <summary>
/// The key and the classes of a <see cref="PairwiseCase{T}"/>, without its type. A test framework reads
/// <see cref="Key"/> to name a row.
/// </summary>
public interface IPairwiseCase
{
    /// <summary>
    /// The path and the class of each member whose class is not <see cref="ValueClass.Typical"/>, in the order of the
    /// plan, such as <c>Quantity:Minimum Note:Null</c>, or <c>Typical</c> when every member is typical. It names this
    /// case and no other case of the type, and the same plan gives the same keys in every run.
    /// </summary>
    string Key { get; }

    /// <summary>
    /// The class of each member that has a value in the case, by its path, such as <c>Lines[0].Quantity</c>. A member
    /// below a value that the case makes null or empty has no value, and is not listed.
    /// </summary>
    IReadOnlyDictionary<string, ValueClass> Classes { get; }
}

/// <summary>
/// One case of <see cref="Generate.Pairwise{T}"/>: a value of <typeparamref name="T"/> whose members each have the
/// class that <see cref="Classes"/> gives them, and the key of the case. Used as a row of a test, the key names the row.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class PairwiseCase<T> : IPairwiseCase
{
    private readonly Func<GenerateScope, T> _make;
    private readonly object _gate = new();
    private GenerateScope? _scope;
    private T _value = default!;

    internal PairwiseCase(string key, IReadOnlyDictionary<string, ValueClass> classes, Func<GenerateScope, T> make)
    {
        Key = key;
        Classes = classes;
        _make = make;
    }

    /// <summary>
    /// A value whose members have the classes of <see cref="Classes"/>, with every other draw as the plan makes it. The
    /// value is made when it is first read in a scope, from a stream of the scope keyed by <see cref="Key"/>, so the
    /// seed of a test replays it and each attempt of the test gets it again. A second read in the same scope gives the
    /// same value. A read where no scope is open gives the value made last, or makes one from the seed of the process.
    /// </summary>
    public T Value
    {
        get
        {
            var open = Generate.Open;
            lock (_gate)
            {
                if (_scope is null || (open is not null && !ReferenceEquals(_scope, open)))
                {
                    var scope = open ?? Generate.Current;
                    _value = _make(scope);
                    _scope = scope;
                }

                return _value;
            }
        }
    }

    /// <inheritdoc />
    public string Key { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, ValueClass> Classes { get; }

    /// <summary>The <see cref="Key"/>, which a test's display name shows.</summary>
    public override string ToString() => Key;
}
