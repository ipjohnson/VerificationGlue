using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CsCheck;
using DataEngine;
using Hardening.Specs.Mocks;
using Hegel;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var command = args.FirstOrDefault() ?? "help";
var rest = args.Skip(1).ToArray();
ModelFault[] faults = [ModelFault.FirstSetupWins, ModelFault.CheckConsumesSequences];

Engine[] AllEngines() => [new BaselineEngine(), OwnEngine.SplitMix, OwnEngine.Pcg, new CsCheckEngine(2_000), new CsCheckEngine(20_000), new HegelEngine()];

Engine[] SavedEngines() => [new BaselineEngine(), OwnEngine.SplitMix, OwnEngine.Pcg, new CsCheckEngine(2_000), new HegelEngine()];

Engine[] Pick(IEnumerable<string> names)
{
    var all = AllEngines();
    var picked = names.Select(name => all.Where(engine => engine.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase))).SelectMany(found => found).ToArray();
    return picked.Length > 0 ? picked : all;
}

Console.WriteLine($"{RuntimeInformation.OSDescription.Trim()}, {RuntimeInformation.ProcessArchitecture}, .NET {Environment.Version}");
switch (command)
{
    case "reduce":
        Reduce(int.Parse(rest.ElementAtOrDefault(0) ?? "10"), int.Parse(rest.ElementAtOrDefault(1) ?? "2000"), Pick(rest.Skip(2)));
        break;
    case "hashes":
        Hashes(int.Parse(rest.ElementAtOrDefault(0) ?? "10"), int.Parse(rest.ElementAtOrDefault(1) ?? "200"));
        break;
    case "save":
        Save(rest[0]);
        break;
    case "replay":
        Replay(rest[0]);
        break;
    case "draws":
        Draws();
        break;
    default:
        Console.WriteLine("Engines reduce [seeds] [budget] [engine...] | hashes [seeds] [cases] | save <dir> | replay <dir> | draws");
        break;
}

void Reduce(int seeds, int budget, Engine[] engines)
{
    Console.WriteLine($"Each engine searches up to {budget:N0} cases of seeds 1 to {seeds} for each fault, then reduces the first failing case.");
    Console.WriteLine();
    Console.WriteLine("engine | fault | seed | found at run | reduction runs | ops | size | JSON chars | search ms | reduction ms | replays");
    var summary = new List<Outcome>();
    foreach (var engine in engines)
    {
        foreach (var fault in faults)
        {
            for (var seed = 1UL; seed <= (ulong)seeds; seed++)
            {
                var outcome = engine.FindAndReduce(seed, fault, budget);
                summary.Add(outcome);
                var replays = outcome.Replay is { } replay && Harness.Fails(Harness.Run(engine.Replay(replay), fault)) ? "yes" : "no";
                Console.WriteLine(outcome.Found
                    ? $"{engine.Name} | {fault} | {seed} | {outcome.SearchRuns} | {outcome.ReduceRuns} | {outcome.Minimal!.Ops.Count} | {outcome.Minimal.Size} | {outcome.Minimal.Json().Length} | {outcome.SearchMs:F0} | {outcome.ReduceMs:F0} | {replays}"
                    : $"{engine.Name} | {fault} | {seed} | not found | | | | | {outcome.SearchMs:F0} | |");
            }
        }
    }

    Console.WriteLine();
    Console.WriteLine("engine | fault | found | ops, median and max | at most 3 ops | reduction runs, median | reduction ms, median | search runs, median");
    foreach (var group in summary.GroupBy(outcome => (outcome.Engine, outcome.Fault)))
    {
        var found = group.Where(outcome => outcome.Found).ToList();
        var ops = found.Select(outcome => outcome.Minimal!.Ops.Count).ToList();
        Console.WriteLine($"{group.Key.Engine} | {group.Key.Fault} | {found.Count} of {group.Count()} | {Median(ops)}, {(ops.Count > 0 ? ops.Max() : 0)} | {ops.Count(count => count <= 3)} of {group.Count()} | {Median(found.Select(outcome => outcome.ReduceRuns))} | {Median(found.Select(outcome => (int)outcome.ReduceMs))} | {Median(found.Select(outcome => outcome.SearchRuns))}");
    }

    foreach (var outcome in summary.Where(outcome => outcome.Found && outcome.Seed == 1))
    {
        Console.WriteLine();
        Console.WriteLine($"{outcome.Engine}, {outcome.Fault}, seed 1, reduced to:");
        Console.WriteLine(outcome.Minimal);
    }
}

void Hashes(int seeds, int cases)
{
    Console.WriteLine($"FNV-1a of the numbers drawn and of the JSON of each sequence, for {cases} cases of each of seeds 1 to {seeds}.");
    foreach (var engine in (Engine[])[new BaselineEngine(), OwnEngine.SplitMix, OwnEngine.Pcg, new CsCheckEngine(0), new HegelEngine()])
    {
        var draws = 14695981039346656037UL;
        var json = 14695981039346656037UL;
        var count = 0L;
        for (var seed = 1UL; seed <= (ulong)seeds; seed++)
        {
            foreach (var (numbers, sequence) in engine.Generate(seed, cases))
            {
                draws = Harness.Hash(numbers, draws);
                json = Harness.Hash(sequence.Json(), json);
                count += numbers.Count;
            }
        }

        Console.WriteLine($"{(engine is CsCheckEngine ? "CsCheck" : engine.Name)}: draws {draws:x16} ({count:N0} numbers), sequences {json:x16}");
    }
}

void Save(string directory)
{
    Directory.CreateDirectory(directory);
    foreach (var engine in SavedEngines())
    {
        foreach (var fault in faults)
        {
            var outcome = engine.FindAndReduce(1, fault, 2_000);
            var file = Path.Combine(directory, $"{File(engine)}.{fault}.txt");
            System.IO.File.WriteAllLines(file, [outcome.Replay!, Harness.Hash(outcome.Minimal!.Json()).ToString("x16", CultureInfo.InvariantCulture)]);
            Console.WriteLine($"{engine.Name} | {fault} | saved {outcome.Minimal.Ops.Count} ops, sequence {Harness.Hash(outcome.Minimal.Json()):x16}");
        }
    }
}

void Replay(string directory)
{
    foreach (var engine in SavedEngines())
    {
        foreach (var fault in faults)
        {
            var lines = System.IO.File.ReadAllLines(Path.Combine(directory, $"{File(engine)}.{fault}.txt"));
            var sequence = engine.Replay(lines[0]);
            var hash = Harness.Hash(sequence.Json()).ToString("x16", CultureInfo.InvariantCulture);
            var result = Harness.Run(sequence, fault);
            Console.WriteLine($"{engine.Name} | {fault} | sequence {hash} | {(hash == lines[1] ? "same sequence" : "different sequence, saved " + lines[1])} | {(Harness.Fails(result) ? "fails the same way" : "does not fail: " + result.MismatchKind)}");
        }
    }
}

static string File(Engine engine) => new([.. engine.Name.Where(char.IsLetterOrDigit)]);

void Draws()
{
    const int Count = 10_000_000;
    Console.WriteLine($"Nanoseconds for one whole number from 0 to 99, median of 5 runs of {Count:N0} draws, Release, JIT.");
    Measure("ours, SplitMix64, recorded", () =>
    {
        var source = new ChoiceSource(new SplitMix64(1));
        var sum = 0UL;
        for (var i = 0; i < Count; i++)
        {
            sum += source.Draw(99);
            if (source.Choices.Count == 100)
            {
                source.Choices.Clear();
            }
        }

        return sum;
    });
    Measure("ours, PCG32, recorded", () =>
    {
        var source = new ChoiceSource(new Pcg32(1));
        var sum = 0UL;
        for (var i = 0; i < Count; i++)
        {
            sum += source.Draw(99);
            if (source.Choices.Count == 100)
            {
                source.Choices.Clear();
            }
        }

        return sum;
    });
    Measure("CsCheck, PCG.Next(100)", () =>
    {
        var pcg = new PCG(1);
        var sum = 0UL;
        for (var i = 0; i < Count; i++)
        {
            sum += pcg.Next(100);
        }

        return sum;
    });
    Measure("CsCheck, Gen.Int[0, 99]", () =>
    {
        var pcg = new PCG(1);
        var gen = Gen.Int[0, 99];
        var sum = 0UL;
        for (var i = 0; i < Count; i++)
        {
            sum += (ulong)gen.Generate(pcg, null, out _);
        }

        return sum;
    });
    Measure("System.Random.Next(100), for scale", () =>
    {
        var random = new Random(1);
        var sum = 0UL;
        for (var i = 0; i < Count; i++)
        {
            sum += (ulong)random.Next(100);
        }

        return sum;
    });

    const int PerCase = 100;
    const int Cases = 2_000;
    var hegel = new List<double>();
    for (var run = 0; run < 5; run++)
    {
        var inside = new Stopwatch();
        Property.Run(
            testCase =>
            {
                inside.Start();
                for (var i = 0; i < PerCase; i++)
                {
                    testCase.GenerateInteger(0, 99);
                }

                inside.Stop();
            },
            new Settings { TestCases = Cases, Seed = 1, Database = Database.Disabled, Phases = Phase.Generate },
            Reporter.Silent);
        hegel.Add(inside.Elapsed.TotalNanoseconds / (PerCase * Cases));
    }

    hegel.Sort();
    Console.WriteLine($"Hegel, TestCase.GenerateInteger(0, 99), {Cases:N0} cases of {PerCase} draws: {hegel[2]:F1} ns");

    static void Measure(string name, Func<ulong> loop)
    {
        loop();
        var times = new List<double>();
        for (var run = 0; run < 5; run++)
        {
            var clock = Stopwatch.StartNew();
            GC.KeepAlive(loop());
            times.Add(clock.Elapsed.TotalNanoseconds / Count);
        }

        times.Sort();
        Console.WriteLine($"{name}: {times[2]:F1} ns");
    }
}

static int Median(IEnumerable<int> values)
{
    var sorted = values.OrderBy(value => value).ToList();
    return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
}
