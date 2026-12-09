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
    private bool _disposed;

    internal GenerateScope(long seed, GenerateScope? previous)
    {
        Seed = seed;
        _previous = previous;
    }

    /// <summary>The seed that this scope gives <see cref="Generate.CurrentSeed"/>.</summary>
    public long Seed { get; }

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
}
