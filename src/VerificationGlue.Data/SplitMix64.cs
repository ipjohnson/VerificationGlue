namespace VerificationGlue.Data;

/// <summary>
/// SplitMix64 by Sebastiano Vigna, as in <c>java.util.SplittableRandom</c>. Its output depends only on its seed, so
/// it is the same on every runtime, operating system and processor. <see cref="System.Random"/> is not used, because
/// its seeded output is an implementation detail of the runtime.
/// </summary>
internal sealed class SplitMix64(ulong seed)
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
