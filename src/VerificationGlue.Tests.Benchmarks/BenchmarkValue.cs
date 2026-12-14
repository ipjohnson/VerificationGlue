using System;
using System.Globalization;
using System.Numerics;

namespace VerificationGlue.Tests.Benchmarks;

/// <summary>
/// A number that BenchmarkDotNet measured, such as <see cref="BenchmarkCaseResult.Allocated"/>, with the case it
/// came from. <c>Should()</c> gives it the checks of a number, and a failed check adds a <c>detail</c> line with the
/// case's mean and error, Gen0, iterations and report. It converts to <typeparamref name="T"/>, so a test can also
/// compare it by hand.
/// </summary>
/// <typeparam name="T">The type of the number.</typeparam>
public readonly struct BenchmarkValue<T>
    where T : struct, INumber<T>
{
    internal BenchmarkValue(T value, BenchmarkCaseResult source)
    {
        Value = value;
        Case = source;
    }

    /// <summary>The number.</summary>
    public T Value { get; }

    /// <summary>The case whose report holds the number.</summary>
    public BenchmarkCaseResult Case { get; }

    /// <summary>The number of <paramref name="value"/>.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator T(BenchmarkValue<T> value) => value.Value;

    /// <summary>The number of the value.</summary>
    public T ToNumber() => Value;

    /// <inheritdoc/>
    public override string ToString() => Value.ToString(null, CultureInfo.InvariantCulture);
}

/// <summary>How the benchmark checks write times and collections, close to BenchmarkDotNet's report.</summary>
internal static class BenchmarkFormat
{
    /// <summary>The mean and its error in the unit of the mean, such as <c>137.7 ns ± 2.1 ns</c>.</summary>
    public static string MeanAndError(double mean, double error)
    {
        var (unit, scale) = Math.Abs(mean) switch
        {
            < 1_000 => ("ns", 1.0),
            < 1_000_000 => ("μs", 1_000.0),
            < 1_000_000_000 => ("ms", 1_000_000.0),
            _ => ("s", 1_000_000_000.0),
        };
        var digits = Math.Abs(mean / scale) switch
        {
            >= 100 => "F1",
            >= 10 => "F2",
            _ => "F3",
        };
        return (mean / scale).ToString(digits, CultureInfo.InvariantCulture) + " " + unit + " ± " +
            (error / scale).ToString(digits, CultureInfo.InvariantCulture) + " " + unit;
    }

    /// <summary>Collections for each 1,000 operations with up to four decimals, as BenchmarkDotNet's Gen0 column shows them.</summary>
    public static string Collections(double perThousand) => perThousand.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>A count of bytes, such as <c>184 bytes</c> or <c>1 byte</c>.</summary>
    public static string Bytes(long bytes) =>
        bytes.ToString("N0", CultureInfo.InvariantCulture) + (bytes == 1 ? " byte" : " bytes");
}
