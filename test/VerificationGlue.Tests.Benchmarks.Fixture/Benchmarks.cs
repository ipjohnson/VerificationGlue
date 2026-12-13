using BenchmarkDotNet.Attributes;

namespace Fixture;

/// <summary>Two parsers of one comma-separated line. <see cref="Parse"/> allocates nothing.</summary>
public class ParserBenchmarks
{
    private const string Line = "12345,67890";

    [Benchmark]
    public int Parse()
    {
        var sum = 0;
        var rest = Line.AsSpan();
        while (!rest.IsEmpty)
        {
            var comma = rest.IndexOf(',');
            sum += int.Parse(comma < 0 ? rest : rest[..comma]);
            rest = comma < 0 ? default : rest[(comma + 1)..];
        }

        return sum;
    }

    [Benchmark(Baseline = true)]
    public int ParseLegacy()
    {
        var sum = 0;
        foreach (var part in Line.Split(','))
        {
            sum += int.Parse(part);
        }

        return sum;
    }
}

/// <summary>
/// Two [Params] cases on the class. <see cref="Allocate"/> has one case for each, and <see cref="Repeat"/>, with two
/// [Arguments] cases, has one for each pair: six cases.
/// </summary>
public class CaseBenchmarks
{
    [Params(16, 32)]
    public int Size { get; set; }

    [Benchmark]
    public int[] Allocate() => new int[Size];

    [Benchmark]
    [Arguments(10)]
    [Arguments(20)]
    public string Repeat(int count) => new('x', count);
}

/// <summary>
/// Two baselines in one class, which BenchmarkDotNet's validator rejects before it runs anything. Its analyzer
/// rejects them too, so the fixture turns that rule off to reach the validator.
/// </summary>
#pragma warning disable BDN1107
public class TwoBaselineBenchmarks
{
    [Benchmark(Baseline = true)]
    public int First() => 1;

    [Benchmark(Baseline = true)]
    public int Second() => 2;
}
#pragma warning restore BDN1107

/// <summary>A benchmark that throws, so its case does not succeed.</summary>
public class ThrowingBenchmarks
{
    [Benchmark]
    public int Throw() => throw new InvalidOperationException("The benchmark failed on purpose.");
}

/// <summary>
/// The same loop, one 100 times longer than the other, so the statistical test finds <see cref="Fast"/> faster on
/// any machine. The difference is far more than twice, where the test answers from the shift alone.
/// </summary>
public class SpeedBenchmarks
{
    [Benchmark(Baseline = true)]
    public double Slow() => Sum(2_000);

    [Benchmark]
    public double Fast() => Sum(20);

    private static double Sum(int count)
    {
        var sum = 0.0;
        for (var i = 1; i <= count; i++)
        {
            sum += Math.Sqrt(i);
        }

        return sum;
    }
}
