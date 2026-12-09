namespace DataEngine;

/// <summary>Anything that gives a whole number from 0 to a bound, inclusive.</summary>
public interface IChoices
{
    ulong Draw(ulong max);
}

/// <summary>
/// The recorded source of the design. Every number it gives is appended to <see cref="Choices"/>. It draws
/// from a generator, or replays a choice sequence: a recorded number above the bound asked for now is
/// clamped to the bound, and a draw past the end gives 0.
/// </summary>
public sealed class ChoiceSource : IChoices
{
    private readonly IBits? _bits;
    private readonly IReadOnlyList<ulong>? _replay;
    private readonly List<(int Start, int End)> _spans = [];
    private int _position;

    public ChoiceSource(IBits bits) => _bits = bits;

    public ChoiceSource(IReadOnlyList<ulong> replay) => _replay = replay;

    public List<ulong> Choices { get; } = [];

    /// <summary>The ranges of <see cref="Choices"/> that one generated part, such as one member or one element, drew.</summary>
    public IReadOnlyList<(int Start, int End)> Spans => _spans;

    /// <summary>True when a replay drew past the end of its sequence.</summary>
    public bool Overran { get; private set; }

    public ulong Draw(ulong max)
    {
        ulong value;
        if (_bits is not null)
        {
            value = Bounded(_bits, max);
        }
        else if (_position < _replay!.Count)
        {
            value = Math.Min(_replay[_position], max);
        }
        else
        {
            value = 0;
            Overran = true;
        }

        _position++;
        Choices.Add(value);
        return value;
    }

    public int Int(int min, int max) => (int)(min + (long)Draw((ulong)((long)max - min)));

    /// <summary>Marks the draws <paramref name="draw"/> makes as one part, so the reducer can delete the part whole.</summary>
    public T Span<T>(Func<T> draw)
    {
        var start = Choices.Count;
        var value = draw();
        _spans.Add((start, Choices.Count));
        return value;
    }

    /// <summary>A uniform number from 0 to <paramref name="max"/> by Lemire's method, with whole-number arithmetic only.</summary>
    public static ulong Bounded(IBits bits, ulong max)
    {
        if (max == ulong.MaxValue)
        {
            return bits.Next64();
        }

        if (max < uint.MaxValue)
        {
            var range32 = (uint)max + 1;
            var product32 = (ulong)bits.Next32() * range32;
            if ((uint)product32 < range32)
            {
                var threshold32 = (0u - range32) % range32;
                while ((uint)product32 < threshold32)
                {
                    product32 = (ulong)bits.Next32() * range32;
                }
            }

            return product32 >> 32;
        }

        var range = max + 1;
        var high = Math.BigMul(bits.Next64(), range, out var low);
        if (low < range)
        {
            var threshold = (0UL - range) % range;
            while (low < threshold)
            {
                high = Math.BigMul(bits.Next64(), range, out low);
            }
        }

        return high;
    }
}
