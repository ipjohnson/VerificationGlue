using System.Text.RegularExpressions;
using BenchmarkDotNet.Attributes;

namespace TestsBenchmarks;

#region benchmarks-parser-class
/// <summary>Two parsers that sum the numbers of a comma-separated line.</summary>
public class ParserBenchmarks
{
    private const string Line = "12345,67890,13579,24680";

    [Benchmark]
    public int Parse() => LineParser.Sum(Line);

    [Benchmark(Baseline = true)]
    public int ParseLegacy() => LineParser.SumLegacy(Line);
}
#endregion

#region benchmarks-line-class
/// <summary>The same parsers on lines of two lengths: a case of each method for each value of <see cref="Count"/>.</summary>
public class LineBenchmarks
{
    private string _line = "";

    [Params(4, 64)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup() => _line = string.Join(",", Enumerable.Range(10_000, Count));

    [Benchmark]
    public int Parse() => LineParser.Sum(_line);

    [Benchmark(Baseline = true)]
    public int ParseLegacy() => LineParser.SumLegacy(_line);
}
#endregion

/// <summary>The code under test.</summary>
public static class LineParser
{
    /// <summary>Sums the numbers of the line in place, with no allocation.</summary>
    public static int Sum(string line)
    {
        var sum = 0;
        var rest = line.AsSpan();
        while (!rest.IsEmpty)
        {
            var comma = rest.IndexOf(',');
            sum += int.Parse(comma < 0 ? rest : rest[..comma]);
            rest = comma < 0 ? default : rest[(comma + 1)..];
        }

        return sum;
    }

    /// <summary>The old parser, which builds a <see cref="Regex"/> and a string for each number on each call.</summary>
    public static int SumLegacy(string line)
    {
        var sum = 0;
        foreach (var part in new Regex(",").Split(line))
        {
            sum += int.Parse(part);
        }

        return sum;
    }
}
