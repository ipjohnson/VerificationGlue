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
    private readonly Dictionary<(Type? DeclaringType, string Name), List<object>> _keptInOrder = new(MemberComparer.Instance);
    private readonly Dictionary<Type, int> _retries = [];
    private readonly Dictionary<Type, (int Order, object? Value)> _shared = [];
    private readonly string? _profile;
    private bool _disposed;

    internal GenerateScope(long seed, GenerateScope? previous, string? culture, string? profile = null, TimeProvider? time = null, int? size = null)
    {
        Seed = seed;
        _previous = previous;
        Culture = culture ?? previous?.Culture ?? DefaultCulture;
        _profile = profile ?? previous?._profile;
        Time = time ?? previous?.Time;
        Size = size ?? previous?.Size ?? MaxSize;
    }

    internal const string DefaultCulture = "en";

    /// <summary>The largest <see cref="Size"/>, which keeps every range as the plan gives it.</summary>
    public const int MaxSize = 100;

    /// <summary>The seed that this scope gives <see cref="Generate.CurrentSeed"/>.</summary>
    public long Seed { get; }

    /// <summary>
    /// The language of the data made in this scope, such as <c>en</c> or <c>fr-CA</c>: the culture given to
    /// <see cref="Generate.Scope"/>, or else the culture of the scope open before it, or else <c>en</c>.
    /// </summary>
    public string Culture { get; }

    /// <summary>
    /// The profile of the values made in this scope, one of <see cref="Profiles.All"/>: the profile given to
    /// <see cref="Generate.Scope"/>, or else the profile of the scope open before it, or else
    /// <see cref="Profiles.Default"/>, which <see cref="GenerateProfileAttribute"/> sets and is <c>typical</c> without it.
    /// </summary>
    public string Profile => _profile ?? Profiles.Default;

    /// <summary>
    /// The clock that generated dates are relative to: the clock given to <see cref="Generate.Scope"/>, or else the
    /// clock of the scope open before it, or null for <see cref="Dates.Reference"/>.
    /// </summary>
    public TimeProvider? Time { get; }

    /// <summary>
    /// The size of the values made in this scope, from 0 to <see cref="MaxSize"/>: the size given to
    /// <see cref="Generate.Scope"/>, or else the size of the scope open before it, or else <see cref="MaxSize"/>. The
    /// most items of each collection is its fewest plus this share in a hundred of the rest, so at 0 a collection has
    /// its fewest items, and at <see cref="MaxSize"/> its range is the plan's. A search opens a scope for each case and
    /// grows the size over its cases, so early cases are small.
    /// </summary>
    public int Size { get; }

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
    internal (GenerateSource Source, long Seed) NextSource(string typeKey)
    {
        int index;
        lock (_drawn)
        {
            _drawn.TryGetValue(typeKey, out index);
            _drawn[typeKey] = index + 1;
        }

        var seed = GenerateSeed.ForValue(Seed, typeKey, index);
        return (new GenerateSource(seed), seed);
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

            if (!values.Add(value))
            {
                return false;
            }

            if (!_keptInOrder.TryGetValue(key, out var ordered))
            {
                _keptInOrder[key] = ordered = [];
            }

            ordered.Add(value);
            return true;
        }
    }

    /// <summary>The values of <paramref name="member"/> that <see cref="Keep"/> kept, in the order it kept them.</summary>
    internal IReadOnlyList<object> Kept(GenerateMember member)
    {
        lock (_kept)
        {
            return _keptInOrder.TryGetValue((member.DeclaringType, member.Name), out var ordered) ? ordered.ToArray() : [];
        }
    }

    /// <summary>The date that a value begun now is relative to: the time of <see cref="Time"/>, or <see cref="Dates.Reference"/>.</summary>
    internal DateTime Reference() => Time is { } time ? time.GetUtcNow().UtcDateTime : Dates.Reference;

    /// <summary>Keeps <paramref name="value"/> as the one value of <paramref name="type"/> for this scope, unless it keeps one already.</summary>
    internal void Share(Type type, object? value)
    {
        lock (_shared)
        {
            _shared.TryAdd(type, (_shared.Count, value));
        }
    }

    /// <summary>How many values <see cref="Share"/> kept.</summary>
    internal int SharedCount
    {
        get
        {
            lock (_shared)
            {
                return _shared.Count;
            }
        }
    }

    /// <summary>
    /// The value of <typeparamref name="T"/> that <see cref="Share"/> kept, if any. With a <paramref name="limit"/>,
    /// only the first values it kept count, so a replay sees the shared values that the value saw when it began.
    /// </summary>
    internal bool TryShared<T>(out T value, int limit = int.MaxValue)
    {
        lock (_shared)
        {
            if (_shared.Count > 0 && _shared.TryGetValue(typeof(T), out var shared) && shared.Order < limit)
            {
                value = (T)shared.Value!;
                return true;
            }
        }

        value = default!;
        return false;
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
