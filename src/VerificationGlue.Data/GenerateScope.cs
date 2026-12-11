using System;
using System.Collections.Generic;

namespace VerificationGlue.Data;

/// <summary>
/// The seed of the values generated in a flow, from <see cref="Generate.Scope"/> until <see cref="Dispose"/>.
/// Disposing it makes the scope that was open before it current again.
/// </summary>
public sealed class GenerateScope : IDisposable
{
    private readonly GenerateScope? _previous;
    private readonly Dictionary<string, int> _drawn = new(StringComparer.Ordinal);
    private readonly Dictionary<(Type? DeclaringType, string Name), HashSet<object>> _kept = new(MemberComparer.Instance);
    private readonly Dictionary<Type, int> _retries = [];
    private bool _disposed;

    internal GenerateScope(long seed, GenerateScope? previous, string? culture)
    {
        Seed = seed;
        _previous = previous;
        Culture = culture ?? previous?.Culture ?? DefaultCulture;
    }

    internal const string DefaultCulture = "en";

    /// <summary>The seed that this scope gives <see cref="Generate.CurrentSeed"/>.</summary>
    public long Seed { get; }

    /// <summary>
    /// The language of the data made in this scope, such as <c>en</c> or <c>fr-CA</c>: the culture given to
    /// <see cref="Generate.Scope"/>, or else the culture of the scope open before it, or else <c>en</c>.
    /// </summary>
    public string Culture { get; }

    /// <summary>
    /// For each type, how many times a plan made a value of it again in this scope because its constructor or a setter
    /// threw <see cref="ArgumentException"/>, as <see cref="GenerateContext.Construct{T}"/> counts. A type with no retry
    /// is not listed. A high count says that the plan of the type draws values that its own checks reject.
    /// </summary>
    public IReadOnlyDictionary<Type, int> Retries
    {
        get
        {
            lock (_retries)
            {
                return new Dictionary<Type, int>(_retries);
            }
        }
    }

    /// <summary>
    /// Makes the scope that was open when this one began current again, or the nearest one before it that is not
    /// disposed.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var previous = _previous;
        while (previous is { _disposed: true })
        {
            previous = previous._previous;
        }

        Generate.Restore(previous);
    }

    /// <summary>
    /// The source of the next value of the type that <paramref name="typeKey"/> names. Its seed is keyed by the
    /// type and by the number of values of that type this scope gave before, so a value of another type drawn
    /// before it leaves it as it was.
    /// </summary>
    internal GenerateSource NextSource(string typeKey)
    {
        int index;
        lock (_drawn)
        {
            _drawn.TryGetValue(typeKey, out index);
            _drawn[typeKey] = index + 1;
        }

        return new GenerateSource(GenerateSeed.ForValue(Seed, typeKey, index));
    }

    /// <summary>
    /// Keeps <paramref name="value"/> as a value of <paramref name="member"/> and returns true, or returns false when
    /// the scope kept an equal value of the member before. A member is its declaring type and its name ignoring case,
    /// so a constructor parameter and the property of its name are one member, and an inherited member is one member
    /// for each type that inherits it.
    /// </summary>
    internal bool Keep(GenerateMember member, object value)
    {
        lock (_kept)
        {
            var key = (member.DeclaringType, member.Name);
            if (!_kept.TryGetValue(key, out var values))
            {
                _kept[key] = values = new HashSet<object>(ValueComparer.Instance);
            }

            return values.Add(value);
        }
    }

    internal void Retried(Type type)
    {
        lock (_retries)
        {
            _retries.TryGetValue(type, out var count);
            _retries[type] = count + 1;
        }
    }

    private sealed class MemberComparer : IEqualityComparer<(Type? DeclaringType, string Name)>
    {
        public static readonly MemberComparer Instance = new();

        public bool Equals((Type? DeclaringType, string Name) x, (Type? DeclaringType, string Name) y) =>
            x.DeclaringType == y.DeclaringType && string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((Type? DeclaringType, string Name) obj) =>
            HashCode.Combine(obj.DeclaringType, StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name));
    }

    /// <summary>Compares strings ignoring case, as the default collation of SQL Server does, and other values with <see cref="object.Equals(object)"/>.</summary>
    private sealed class ValueComparer : IEqualityComparer<object>
    {
        public static readonly ValueComparer Instance = new();

        public new bool Equals(object? x, object? y) =>
            x is string a && y is string b ? string.Equals(a, b, StringComparison.OrdinalIgnoreCase) : object.Equals(x, y);

        public int GetHashCode(object obj) => obj is string text ? StringComparer.OrdinalIgnoreCase.GetHashCode(text) : obj.GetHashCode();
    }
}
