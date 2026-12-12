using System;
using System.Buffers.Binary;
using System.Text;

namespace VerificationGlue.Data;

/// <summary>
/// The seeds of each level below the run. Each is the 64-bit FNV-1a hash of the seed above it, written as 8 bytes
/// little-endian, and of the UTF-8 bytes of a key. <see cref="string.GetHashCode()"/> is not used, because it changes
/// in each process.
/// </summary>
public static class GenerateSeed
{
    private const ulong FnvOffsetBasis = 0xCBF29CE484222325UL;
    private const ulong FnvPrime = 0x100000001B3UL;

    private const byte ParameterLevel = 1;
    private const byte ValueLevel = 2;
    private const byte CaseLevel = 3;
    private const byte InputLevel = 4;
    private const byte PairLevel = 5;

    /// <summary>
    /// The seed of a test: the hash of the run's seed and the test's ID. A test gets the same seed alone, filtered,
    /// in parallel or in another order, and each attempt of the test gets it too.
    /// </summary>
    public static long ForTest(long runSeed, string testId)
    {
        ArgumentNullException.ThrowIfNull(testId);
        var hash = Seed(FnvOffsetBasis, runSeed);
        hash = Utf8(hash, testId);
        return unchecked((long)hash);
    }

    /// <summary>The seed of the stream of a test parameter, keyed by the parameter's name.</summary>
    public static long ForParameter(long testSeed, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var hash = Seed(FnvOffsetBasis, testSeed);
        hash = Byte(hash, ParameterLevel);
        hash = Utf8(hash, name);
        return unchecked((long)hash);
    }

    /// <summary>
    /// The seed of the stream of one generated value, keyed by its type and by <paramref name="index"/>, the number of
    /// values of that type the test drew before. A value of another type drawn before it does not change it.
    /// </summary>
    public static long ForValue(long testSeed, string typeKey, int index)
    {
        ArgumentNullException.ThrowIfNull(typeKey);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var hash = Seed(FnvOffsetBasis, testSeed);
        hash = Byte(hash, ValueLevel);
        hash = Utf8(hash, typeKey);
        hash = Byte(hash, 0);
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, index);
        hash = Fnv1a(hash, bytes);
        return unchecked((long)hash);
    }

    /// <summary>
    /// The seed of the stream of one case of <see cref="Generate.EachInvalid{T}"/>, keyed by the type and by the case's
    /// <see cref="InvalidCase{T}.Key"/>, so it does not depend on the other values of the test or on their order.
    /// </summary>
    internal static long ForCase(long testSeed, string typeKey, string caseKey)
    {
        var hash = Seed(FnvOffsetBasis, testSeed);
        hash = Byte(hash, CaseLevel);
        hash = Utf8(hash, typeKey);
        hash = Byte(hash, 0);
        hash = Utf8(hash, caseKey);
        return unchecked((long)hash);
    }

    /// <summary>
    /// The seed of the stream of one case of <see cref="Generate.Pairwise{T}"/>, keyed by the type and by the case's
    /// <see cref="PairwiseCase{T}.Key"/>. The value that finds the classes of the plan has the seed 0 and an empty key.
    /// </summary>
    internal static long ForPair(long testSeed, string typeKey, string caseKey)
    {
        var hash = Seed(FnvOffsetBasis, testSeed);
        hash = Byte(hash, PairLevel);
        hash = Utf8(hash, typeKey);
        hash = Byte(hash, 0);
        hash = Utf8(hash, caseKey);
        return unchecked((long)hash);
    }

    /// <summary>
    /// The seed of the stream of <see cref="Generate.From(string)"/> or, with <paramref name="typeKey"/>, of
    /// <see cref="Generate.From{T}(string, string, int)"/>: a hash of the input alone, with no seed above it, so one input
    /// gives one value in every run.
    /// </summary>
    internal static long ForInput(string input, string typeKey = "")
    {
        var hash = Byte(FnvOffsetBasis, InputLevel);
        hash = Utf8(hash, typeKey);
        hash = Byte(hash, 0);
        hash = Utf8(hash, input);
        return unchecked((long)hash);
    }

    /// <summary>The 64-bit FNV-1a hash of <paramref name="bytes"/>, continued from <paramref name="hash"/>.</summary>
    internal static ulong Fnv1a(ulong hash, ReadOnlySpan<byte> bytes)
    {
        foreach (var b in bytes)
        {
            hash ^= b;
            hash *= FnvPrime;
        }

        return hash;
    }

    internal static ulong Fnv1a(ReadOnlySpan<byte> bytes) => Fnv1a(FnvOffsetBasis, bytes);

    private static ulong Seed(ulong hash, long seed)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, seed);
        return Fnv1a(hash, bytes);
    }

    private static ulong Byte(ulong hash, byte value) => Fnv1a(hash, [value]);

    private static ulong Utf8(ulong hash, string text) => Fnv1a(hash, Encoding.UTF8.GetBytes(text));
}
