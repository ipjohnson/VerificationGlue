using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using CsCheck;
using DataEngine;

Console.WriteLine($"{RuntimeInformation.OSDescription.Trim()}, {RuntimeInformation.ProcessArchitecture}");

// The same property as the other apps, drawn from CsCheck's PCG.
Report("PCG through Lists.Build", () => new ListGen().Sample(list => !Lists.Fails(list), iter: 10_000, threads: 1, print: Lists.Show));

// The same property with CsCheck's own generators.
Report("Gen.Int[0, 999].List[0, 8]", () => Gen.Int[0, 999].List[0, 8].Sample(list => !Lists.Fails(list), iter: 10_000, threads: 1, print: Lists.Show));

var replayed = new ListGen().Generate(PCG.Parse(LastSeed!), null, out _);
Console.WriteLine($"The seed {LastSeed} replays to {Lists.Show(replayed)}");

static void Report(string name, Action sample)
{
    try
    {
        sample();
        Console.WriteLine($"{name}: no failure found");
    }
    catch (Exception failure)
    {
        var seed = Regex.Match(failure.Message, "seed[^\"]*\"([^\"]+)\"", RegexOptions.IgnoreCase).Groups[1].Value;
        LastSeed ??= seed;
        Console.WriteLine($"{name}: {failure.Message.Split('\n').FirstOrDefault(line => line.Contains('[', StringComparison.Ordinal))?.Trim()}, seed {seed}");
    }
}

internal partial class Program
{
    private static string? LastSeed { get; set; }
}

internal sealed class ListGen : Gen<List<int>>
{
    public override List<int> Generate(PCG pcg, Size? min, out Size size)
    {
        var list = Lists.Build(max => pcg.Next((uint)max + 1));
        size = new Size((ulong)list.Count << 32 | (uint)list.Sum());
        return list;
    }
}
