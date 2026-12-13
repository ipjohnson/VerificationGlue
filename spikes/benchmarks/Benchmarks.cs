using BenchmarkDotNet.Attributes;

namespace BenchmarkSpike;

/// <summary>Two parsers of one comma-separated line. <see cref="Parse"/> allocates nothing.</summary>
[MemoryDiagnoser]
public class ParserBenchmarks
{
    private const string Line = "12345,67890,13579,24680";

    [Benchmark]
    public int Parse()
    {
        var sum = 0;
        var rest = Line.AsSpan();
        while (!rest.IsEmpty)
        {
            var comma = rest.IndexOf(',');
            var part = comma < 0 ? rest : rest[..comma];
            sum += int.Parse(part);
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

/// <summary>Two methods that do the same work, for a statistical test that should find no difference.</summary>
public class SameBenchmarks
{
    private readonly int[] _values = Enumerable.Range(0, 256).ToArray();

    [Benchmark]
    public int SumA()
    {
        var sum = 0;
        foreach (var value in _values)
        {
            sum += value;
        }

        return sum;
    }

    [Benchmark]
    public int SumB()
    {
        var sum = 0;
        foreach (var value in _values)
        {
            sum += value;
        }

        return sum;
    }
}

/// <summary>Two [Params] cases on the class and two [Arguments] cases on <see cref="Repeat"/>, which runs for each pair: six cases.</summary>
[MemoryDiagnoser]
public class CaseBenchmarks
{
    [Params(16, 1024)]
    public int Size { get; set; }

    [Benchmark]
    public int[] Allocate() => new int[Size];

    [Benchmark]
    [Arguments(10)]
    [Arguments(100)]
    public string Repeat(int count) => new string('x', count);
}
