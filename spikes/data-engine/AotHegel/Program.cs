using System.Runtime.InteropServices;
using DataEngine;
using Hegel;

Console.WriteLine($"{RuntimeInformation.OSDescription.Trim()}, {RuntimeInformation.ProcessArchitecture}, Hegel engine {Property.EngineVersion}");
var settings = new Settings { TestCases = 1_000, Seed = 81723, Database = Database.Disabled, PrintBlob = true };

// The same property as the other apps, each number one call into libhegel.
List<int>? last = null;
var report = Property.Run(
    testCase =>
    {
        var list = Lists.Build(max => (ulong)testCase.GenerateInteger(0, (long)max));
        if (Lists.Fails(list))
        {
            last = list;
            throw new InvalidOperationException("two equal numbers of at least 10");
        }
    },
    settings,
    Reporter.Silent);
Console.WriteLine($"GenerateInteger through Lists.Build: {(report.Passed ? "no failure found" : Lists.Show(last!))}, {report.Statistics}");
var blob = report.Failures.FirstOrDefault()?.ReproduceBlob;
Console.WriteLine($"reproduce blob {blob}");

// The same property with Hegel's own generators.
List<int>? drawn = null;
var own = Property.Run(
    testCase =>
    {
        var list = testCase.Draw(Generators.Lists(Generators.Integers().Min(0).Max(999)).MaxSize(8), "list");
        if (Lists.Fails(list))
        {
            drawn = list;
            throw new InvalidOperationException("two equal numbers of at least 10");
        }
    },
    settings,
    Reporter.Silent);
Console.WriteLine($"Generators.Lists(Generators.Integers()): {(own.Passed ? "no failure found" : Lists.Show(drawn!))}, {own.Statistics}");

if (blob is not null)
{
    List<int>? replayed = null;
    Property.Run(
        testCase =>
        {
            replayed ??= Lists.Build(max => (ulong)testCase.GenerateInteger(0, (long)max));
            throw new InvalidOperationException("replayed");
        },
        new Settings { Database = Database.Disabled, ReproduceFailure = [blob] },
        Reporter.Silent);
    Console.WriteLine($"The blob replays to {(replayed is null ? "nothing" : Lists.Show(replayed))}");
}
