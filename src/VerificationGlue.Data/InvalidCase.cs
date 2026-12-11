using System;

namespace VerificationGlue.Data;

/// <summary>
/// The path, rule and key of an <see cref="InvalidCase{T}"/>, without its type. A test framework reads
/// <see cref="Key"/> to name a row.
/// </summary>
public interface IInvalidCase
{
    /// <summary>The path of the member whose rule the value breaks, such as <c>Customer.Email</c> or <c>Lines[0].Quantity</c>.</summary>
    string Path { get; }

    /// <summary>The rule that the value breaks, such as <see cref="Data.Rule.EmailAddress"/>.</summary>
    Rule Rule { get; }

    /// <summary>
    /// The path and the rule, such as <c>Customer.Email:EmailAddress</c>. It names this case and no other case of the
    /// type, and it does not change when a rule is added to another member.
    /// </summary>
    string Key { get; }
}

/// <summary>
/// One case of <see cref="Generate.EachInvalid{T}"/>: a value of <typeparamref name="T"/> that breaks one rule, the
/// path and the rule it breaks, and the key of the case. Used as a row of a test, the key names the row.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class InvalidCase<T> : IInvalidCase
{
    private readonly Func<GenerateScope, T> _make;
    private readonly object _gate = new();
    private GenerateScope? _scope;
    private T _value = default!;

    internal InvalidCase(string path, Rule rule, string key, Func<GenerateScope, T> make)
    {
        Path = path;
        Rule = rule;
        Key = key;
        _make = make;
    }

    /// <summary>
    /// A value that breaks <see cref="Rule"/> at <see cref="Path"/>, with every other member valid. The value is made
    /// when it is first read in a scope, from a stream of the scope keyed by <see cref="Key"/>, so the seed of a test
    /// replays it and each attempt of the test gets it again. A second read in the same scope gives the same value. A
    /// read where no scope is open gives the value made last, such as when a failure record writes the row after the
    /// test, or makes one from the seed of the process.
    /// </summary>
    /// <exception cref="InvalidOperationException">No plan made a value at <see cref="Path"/>.</exception>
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
    public string Path { get; }

    /// <inheritdoc />
    public Rule Rule { get; }

    /// <inheritdoc />
    public string Key { get; }

    /// <summary>The <see cref="Key"/>, which a test's display name shows.</summary>
    public override string ToString() => Key;
}
