namespace DataEngine;

/// <summary>A fixed random number generator. Its output depends only on its seed.</summary>
public interface IBits
{
    uint Next32();

    ulong Next64();
}

/// <summary>SplitMix64 by Sebastiano Vigna, as in java.util.SplittableRandom.</summary>
public sealed class SplitMix64(ulong seed) : IBits
{
    private ulong _state = seed;

    public ulong Next64()
    {
        var z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public uint Next32() => (uint)(Next64() >> 32);
}

/// <summary>PCG32 (XSH RR 64/32) by Melissa O'Neill, seeded as pcg32_srandom_r does.</summary>
public sealed class Pcg32 : IBits
{
    private ulong _state;
    private readonly ulong _increment;

    public Pcg32(ulong seed, ulong stream = 0xDA3E39CB94B95BDBUL)
    {
        _increment = (stream << 1) | 1;
        Next32();
        _state += seed;
        Next32();
    }

    public uint Next32()
    {
        var old = _state;
        _state = unchecked((old * 6364136223846793005UL) + _increment);
        var shifted = (uint)(((old >> 18) ^ old) >> 27);
        var rotation = (int)(old >> 59);
        return (shifted >> rotation) | (shifted << (-rotation & 31));
    }

    public ulong Next64() => ((ulong)Next32() << 32) | Next32();
}
