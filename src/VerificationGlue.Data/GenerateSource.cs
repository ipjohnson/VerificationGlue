using System;
using System.Collections.Generic;

namespace VerificationGlue.Data;

/// <summary>
/// The recorded source of every generated value. Each draw is built on one primitive, a whole number from 0 to a
/// bound, and each of those numbers is appended to <see cref="Choices"/>. A source made with a seed draws from a
/// fixed random number generator. A source made with <see cref="Replay"/> reads a recorded choice sequence, so the
/// same draws give the same values. Draws use whole-number arithmetic and the basic operations of
/// <see cref="double"/>, so a seed gives the same values on every operating system and processor.
/// </summary>
/// <remarks>A source is not thread-safe. Give each flow its own.</remarks>
public sealed class GenerateSource
{
    private const int MaxDecimalScale = 28;

    private static readonly UInt128 MaxDecimalMantissa = ((UInt128)uint.MaxValue << 64) | ulong.MaxValue;

    private readonly SplitMix64? _random;
    private readonly ulong[]? _replay;
    private readonly List<ulong> _choices = [];
    private int _position;

    /// <summary>A source that draws from a random number generator seeded with <paramref name="seed"/>.</summary>
    public GenerateSource(long seed)
    {
        _random = new SplitMix64(unchecked((ulong)seed));
    }

    private GenerateSource(ulong[] replay)
    {
        _replay = replay;
    }

    /// <summary>
    /// A source that reads <paramref name="choices"/>, as recorded in <see cref="Choices"/>, in place of the random
    /// number generator. A number above the bound that a draw asks for now is lowered to the bound. A draw past the
    /// end of the sequence gives 0 and sets <see cref="Overran"/>.
    /// </summary>
    public static GenerateSource Replay(IReadOnlyList<ulong> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return new GenerateSource([.. choices]);
    }

    /// <summary>The choice sequence: every whole number this source gave, in order.</summary>
    public IReadOnlyList<ulong> Choices => _choices;

    /// <summary>True when a replay drew past the end of its sequence.</summary>
    public bool Overran { get; private set; }

    /// <summary>A number from <paramref name="min"/> to <paramref name="max"/>, both included.</summary>
    public int Int(int min, int max)
    {
        ThrowIfReversed(min, max);
        return (int)(min + (long)Draw((ulong)((long)max - min)));
    }

    /// <summary>A number from <paramref name="min"/> to <paramref name="max"/>, both included.</summary>
    public long Long(long min, long max)
    {
        ThrowIfReversed(min, max);
        return unchecked(min + (long)Draw((ulong)(max - min)));
    }

    /// <summary>
    /// A number from <paramref name="min"/> to <paramref name="max"/>, both included, with
    /// <paramref name="scale"/> digits after the decimal point. Every value of that scale in the range is equally
    /// likely.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="scale"/> is not from 0 to 28, the range holds no value of that scale, or a bound times
    /// 10 to the power of <paramref name="scale"/> does not fit in a <see cref="decimal"/>.
    /// </exception>
    public decimal Decimal(decimal min, decimal max, int scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(scale);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(scale, MaxDecimalScale);
        ThrowIfReversed(min, max);

        var low = Units(min, scale, roundUp: true, nameof(min));
        var high = Units(max, scale, roundUp: false, nameof(max));
        if (low > high)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, $"No number with {scale} digits after the decimal point lies from {min} to {max}.");
        }

        var units = low + (Int128)Draw128((UInt128)(high - low));
        var magnitude = (UInt128)(units < 0 ? -units : units);
        return new decimal((int)(uint)magnitude, (int)(uint)(magnitude >> 32), (int)(uint)(magnitude >> 64), units < 0, (byte)scale);
    }

    /// <summary>
    /// A number from <paramref name="min"/> to <paramref name="max"/>, both included. The range is cut into
    /// 2<sup>53</sup> equal steps, and one step is drawn.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A bound is NaN or infinite.</exception>
    public double Double(double min, double max)
    {
        if (!double.IsFinite(min))
        {
            throw new ArgumentOutOfRangeException(nameof(min), min, "The bound must be a finite number.");
        }

        if (!double.IsFinite(max))
        {
            throw new ArgumentOutOfRangeException(nameof(max), max, "The bound must be a finite number.");
        }

        ThrowIfReversed(min, max);

        const ulong steps = 1UL << 53;
        var fraction = Draw(steps) / (double)steps;
        var width = max - min;
        var value = double.IsFinite(width)
            ? min + (width * fraction)
            : (min * (1 - fraction)) + (max * fraction);
        return Math.Clamp(value, min, max);
    }

    /// <summary><see langword="true"/> or <see langword="false"/>, each equally likely.</summary>
    public bool Bool() => Draw(1) == 1;

    /// <summary>One item of <paramref name="values"/>, each equally likely.</summary>
    /// <exception cref="ArgumentException"><paramref name="values"/> is empty.</exception>
    public T Pick<T>(IReadOnlyList<T> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            throw new ArgumentException("There is nothing to pick from.", nameof(values));
        }

        return values[(int)Draw((ulong)(values.Count - 1))];
    }

    /// <summary>
    /// The number of items of a collection, from <paramref name="min"/> to <paramref name="max"/>, both included. A
    /// replay that lowers the recorded number gives a shorter collection.
    /// </summary>
    public int Count(int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        return Int(min, max);
    }

    /// <summary>
    /// A string of <paramref name="minLength"/> to <paramref name="maxLength"/> characters, both included, each
    /// drawn from <paramref name="chars"/>. The length is drawn first.
    /// </summary>
    public string String(int minLength, int maxLength, CharSet chars)
    {
        ArgumentNullException.ThrowIfNull(chars);
        var length = Count(minLength, maxLength);
        var text = new char[length];
        var last = (ulong)(chars.Chars.Length - 1);
        for (var i = 0; i < text.Length; i++)
        {
            text[i] = chars.Chars[(int)Draw(last)];
        }

        return new string(text);
    }

    /// <summary>
    /// A time from <paramref name="min"/> to <paramref name="max"/>, both included, to the tick. Its
    /// <see cref="DateTime.Kind"/> is that of the bounds, or <see cref="DateTimeKind.Unspecified"/> when the
    /// bounds differ.
    /// </summary>
    public DateTime DateTime(DateTime min, DateTime max)
    {
        ThrowIfReversed(min, max);
        var kind = min.Kind == max.Kind ? min.Kind : DateTimeKind.Unspecified;
        return new DateTime(Long(min.Ticks, max.Ticks), kind);
    }

    /// <summary>A version 4 <see cref="System.Guid"/>, built from two draws of 64 bits.</summary>
    public Guid Guid()
    {
        var high = Draw(ulong.MaxValue);
        var low = Draw(ulong.MaxValue);
        return new Guid(
            (int)(high >> 32),
            (short)(high >> 16),
            (short)((high & 0x0FFF) | 0x4000),
            (byte)(((low >> 56) & 0x3F) | 0x80),
            (byte)(low >> 48),
            (byte)(low >> 40),
            (byte)(low >> 32),
            (byte)(low >> 24),
            (byte)(low >> 16),
            (byte)(low >> 8),
            (byte)low);
    }

    /// <summary>
    /// The primitive that every draw is built on: a whole number from 0 to <paramref name="max"/>, both included,
    /// appended to <see cref="Choices"/>.
    /// </summary>
    internal ulong Draw(ulong max)
    {
        ulong value;
        if (_random is not null)
        {
            value = Bounded(_random, max);
        }
        else if (_position < _replay!.Length)
        {
            value = Math.Min(_replay[_position], max);
        }
        else
        {
            value = 0;
            Overran = true;
        }

        _position++;
        _choices.Add(value);
        return value;
    }

    /// <summary>
    /// A whole number from 0 to <paramref name="max"/> for a range wider than 64 bits: a draw for the high 64 bits
    /// and one for the low 64 bits, drawn again while the two are above <paramref name="max"/>.
    /// </summary>
    private UInt128 Draw128(UInt128 max)
    {
        if (max <= ulong.MaxValue)
        {
            return Draw((ulong)max);
        }

        var highMax = (ulong)(max >> 64);
        while (true)
        {
            var value = ((UInt128)Draw(highMax) << 64) | Draw(ulong.MaxValue);
            if (value <= max)
            {
                return value;
            }
        }
    }

    /// <summary>A uniform number from 0 to <paramref name="max"/> by Lemire's method, with whole-number arithmetic only.</summary>
    private static ulong Bounded(SplitMix64 random, ulong max)
    {
        if (max == ulong.MaxValue)
        {
            return random.Next64();
        }

        if (max < uint.MaxValue)
        {
            var range32 = (uint)max + 1;
            var product32 = (ulong)random.Next32() * range32;
            if ((uint)product32 < range32)
            {
                var threshold32 = (0u - range32) % range32;
                while ((uint)product32 < threshold32)
                {
                    product32 = (ulong)random.Next32() * range32;
                }
            }

            return product32 >> 32;
        }

        var range = max + 1;
        var high = Math.BigMul(random.Next64(), range, out var low);
        if (low < range)
        {
            var threshold = (0UL - range) % range;
            while (low < threshold)
            {
                high = Math.BigMul(random.Next64(), range, out low);
            }
        }

        return high;
    }

    /// <summary>
    /// <paramref name="value"/> as a whole number of units of 10 to the power of minus <paramref name="scale"/>,
    /// rounded up or down to a whole unit.
    /// </summary>
    private static Int128 Units(decimal value, int scale, bool roundUp, string parameter)
    {
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(value, bits);
        var mantissa = (UInt128)(uint)bits[0] | ((UInt128)(uint)bits[1] << 32) | ((UInt128)(uint)bits[2] << 64);
        var negative = bits[3] < 0;
        var valueScale = (bits[3] >> 16) & 0xFF;

        UInt128 magnitude;
        var remainder = false;
        if (scale >= valueScale)
        {
            var factor = PowerOfTen(scale - valueScale);
            if (mantissa > MaxDecimalMantissa / factor)
            {
                throw new ArgumentOutOfRangeException(parameter, value, $"{value} with {scale} digits after the decimal point does not fit in a decimal.");
            }

            magnitude = mantissa * factor;
        }
        else
        {
            var divisor = PowerOfTen(valueScale - scale);
            magnitude = mantissa / divisor;
            remainder = mantissa % divisor != 0;
        }

        // Rounding away from zero is rounding up for a positive number and down for a negative one.
        if (remainder && roundUp != negative)
        {
            magnitude++;
        }

        return negative ? -(Int128)magnitude : (Int128)magnitude;
    }

    private static UInt128 PowerOfTen(int exponent)
    {
        UInt128 result = 1;
        for (var i = 0; i < exponent; i++)
        {
            result *= 10;
        }

        return result;
    }

    private static void ThrowIfReversed<T>(T min, T max)
        where T : IComparable<T>
    {
        if (min.CompareTo(max) > 0)
        {
            throw new ArgumentOutOfRangeException(nameof(min), min, $"The lower bound is above the upper bound, {max}.");
        }
    }
}
