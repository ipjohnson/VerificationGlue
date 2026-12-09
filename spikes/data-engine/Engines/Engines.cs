using System.Diagnostics;
using System.Text.RegularExpressions;
using CsCheck;
using Hardening.Specs;
using Hardening.Specs.Mocks;
using Hegel;

namespace DataEngine;

/// <summary>
/// One engine's search for a seeded defect and its reduction. <see cref="SearchRuns"/> counts the runs up to and
/// including the first failure, and <see cref="ReduceRuns"/> the runs after it. <see cref="Replay"/> is the
/// engine's own form of the reduced case.
/// </summary>
public sealed record Outcome(string Engine, ModelFault Fault, ulong Seed, int SearchRuns, int ReduceRuns, Sequence? Minimal, double SearchMs, double ReduceMs, string? Replay)
{
    public bool Found => Minimal is not null;
}

public abstract class Engine
{
    public abstract string Name { get; }

    public abstract Outcome FindAndReduce(ulong seed, ModelFault fault, int budget);

    public abstract Sequence Replay(string replay);

    /// <summary>The numbers drawn and the sequence built for each of the first <paramref name="cases"/> cases of a seed.</summary>
    public abstract IEnumerable<(IReadOnlyList<ulong> Draws, Sequence Sequence)> Generate(ulong seed, int cases);
}

/// <summary>Records what another source gives, for the replay hashes.</summary>
public sealed class Recording(IChoices inner) : IChoices
{
    public List<ulong> Draws { get; } = [];

    public ulong Draw(ulong max)
    {
        var value = inner.Draw(max);
        Draws.Add(value);
        return value;
    }
}

/// <summary>Our recorded source with one generator. Case <c>i</c> of a seed gets its own generator, as each value gets its own stream in the design.</summary>
public sealed class OwnEngine(string name, Func<ulong, int, IBits> bits) : Engine
{
    public override string Name => name;

    public static OwnEngine SplitMix => new("ours, SplitMix64", (seed, index) => new SplitMix64(unchecked((seed * 0x9E3779B97F4A7C15UL) + (ulong)index)));

    public static OwnEngine Pcg => new("ours, PCG32", (seed, index) => new Pcg32(seed, (ulong)index));

    public override Outcome FindAndReduce(ulong seed, ModelFault fault, int budget)
    {
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < budget; i++)
        {
            var source = new ChoiceSource(bits(seed, i));
            if (!Harness.Fails(Harness.Run(Harness.Build(source), fault)))
            {
                continue;
            }

            var searchMs = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            var reduction = Reducer.Reduce(source, candidate => Harness.Fails(Harness.Run(Harness.Build(candidate), fault)));
            var reduceMs = clock.Elapsed.TotalMilliseconds;
            return new Outcome(Name, fault, seed, i + 1, reduction.Runs, Harness.Build(new ChoiceSource(reduction.Choices)), searchMs, reduceMs, string.Join(',', reduction.Choices));
        }

        return new Outcome(Name, fault, seed, budget, 0, null, clock.Elapsed.TotalMilliseconds, 0, null);
    }

    public override Sequence Replay(string replay) =>
        Harness.Build(new ChoiceSource(replay.Length == 0 ? [] : [.. replay.Split(',').Select(ulong.Parse)]));

    public override IEnumerable<(IReadOnlyList<ulong>, Sequence)> Generate(ulong seed, int cases)
    {
        for (var i = 0; i < cases; i++)
        {
            var source = new ChoiceSource(bits(seed, i));
            var sequence = Harness.Build(source);
            yield return (source.Choices, sequence);
        }
    }
}

/// <summary>The hand-written generator and <see cref="Shrinker"/> of test/Hardening.Specs, as the baseline.</summary>
public sealed class BaselineEngine : Engine
{
    public override string Name => "baseline, Shrinker";

    public override Outcome FindAndReduce(ulong seed, ModelFault fault, int budget)
    {
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < budget; i++)
        {
            var result = Harness.Run(SequenceGenerator.Generate((int)seed, i, budget), fault);
            if (!Harness.Fails(result))
            {
                continue;
            }

            var searchMs = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            var runs = 0;
            var minimal = Shrinker.ShrinkAsync(
                result,
                current => SequenceGenerator.Reductions(current.Sequence),
                candidates =>
                {
                    runs += candidates.Count;
                    return Task.FromResult<IReadOnlyList<SequenceResult>>([.. candidates.Select(candidate => Harness.Run(candidate, fault))]);
                },
                Harness.Fails,
                current => (current.Sequence.Size, current.Sequence.Json().Length)).GetAwaiter().GetResult();
            return new Outcome(Name, fault, seed, i + 1, runs, minimal.Sequence, searchMs, clock.Elapsed.TotalMilliseconds, minimal.Sequence.Json());
        }

        return new Outcome(Name, fault, seed, budget, 0, null, clock.Elapsed.TotalMilliseconds, 0, null);
    }

    public override Sequence Replay(string replay) => Sequence.FromJson("Case", replay);

    public override IEnumerable<(IReadOnlyList<ulong>, Sequence)> Generate(ulong seed, int cases)
    {
        for (var i = 0; i < cases; i++)
        {
            yield return ([], SequenceGenerator.Generate((int)seed, i, cases));
        }
    }
}

/// <summary>CsCheck: a <see cref="Gen{T}"/> that hands the builder the numbers of CsCheck's <see cref="PCG"/>.</summary>
public sealed partial class CsCheckEngine(long iterations) : Engine
{
    public override string Name => $"CsCheck, {iterations:N0} runs";

    public override Outcome FindAndReduce(ulong seed, ModelFault fault, int budget)
    {
        var runs = 0;
        var found = 0;
        var searchMs = 0.0;
        var clock = Stopwatch.StartNew();
        Action<Sequence> check = sequence =>
        {
            runs++;
            if (Harness.Fails(Harness.Run(sequence, fault)))
            {
                if (found == 0)
                {
                    found = runs;
                    searchMs = clock.Elapsed.TotalMilliseconds;
                }

                throw new InvalidOperationException("mismatch");
            }
        };

        string? replay = null;
        try
        {
            // CsCheck takes a seed for one case only, so the search itself is not repeatable from the seed of this run.
            new SequenceGen().Sample(check, iter: iterations, threads: 1);
        }
        catch (Exception failure)
        {
            replay = SeedText().Match(failure.Message) is { Success: true } match ? match.Groups[1].Value : throw new InvalidOperationException("No seed in: " + failure.Message);
        }

        var total = clock.Elapsed.TotalMilliseconds;
        return replay is null
            ? new Outcome(Name, fault, seed, runs, 0, null, total, 0, null)
            : new Outcome(Name, fault, seed, found, runs - found, Replay(replay), searchMs, total - searchMs, replay);
    }

    public override Sequence Replay(string replay) => new SequenceGen().Generate(PCG.Parse(replay), null, out _);

    public override IEnumerable<(IReadOnlyList<ulong>, Sequence)> Generate(ulong seed, int cases)
    {
        var pcg = new PCG(1, seed);
        for (var i = 0; i < cases; i++)
        {
            var recording = new Recording(new PcgChoices(pcg));
            var sequence = Harness.Build(recording);
            yield return (recording.Draws, sequence);
        }
    }

    [GeneratedRegex("seed[^\"]*\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex SeedText();

    private sealed class PcgChoices(PCG pcg) : IChoices
    {
        public ulong Draw(ulong max) => max < uint.MaxValue ? pcg.Next((uint)max + 1) : pcg.Next64(max + 1);
    }

    /// <summary>The size CsCheck shrinks by: the weighted op count first, then the length of the JSON.</summary>
    private sealed class SequenceGen : Gen<Sequence>
    {
        public override Sequence Generate(PCG pcg, Size? min, out Size size)
        {
            var sequence = Harness.Build(new PcgChoices(pcg));
            size = new Size(((ulong)sequence.Size << 24) | (uint)Math.Min(sequence.Json().Length, 0xFFFFFF));
            return sequence;
        }
    }
}

/// <summary>Hegel: each draw of the builder is one <see cref="TestCase.GenerateInteger"/> call into libhegel.</summary>
public sealed class HegelEngine : Engine
{
    public override string Name => "Hegel";

    public override Outcome FindAndReduce(ulong seed, ModelFault fault, int budget)
    {
        var runs = 0;
        var found = 0;
        var searchMs = 0.0;
        Sequence? last = null;
        var clock = Stopwatch.StartNew();
        var report = Property.Run(
            testCase =>
            {
                runs++;
                var sequence = Harness.Build(new HegelChoices(testCase));
                if (Harness.Fails(Harness.Run(sequence, fault)))
                {
                    if (found == 0)
                    {
                        found = runs;
                        searchMs = clock.Elapsed.TotalMilliseconds;
                    }

                    last = sequence;
                    throw new InvalidOperationException("mismatch");
                }
            },
            Settings(seed, budget),
            Reporter.Silent);
        var total = clock.Elapsed.TotalMilliseconds;
        if (report.Passed)
        {
            return new Outcome(Name, fault, seed, runs, 0, null, total, 0, null);
        }

        var replay = report.Failures[0].ReproduceBlob;
        if (report.Failures[0] is { Nondeterministic: true } or { Caveat.Length: > 0 })
        {
            Console.Error.WriteLine($"Hegel, {fault}, seed {seed}: nondeterministic {report.Failures[0].Nondeterministic}, caveat {report.Failures[0].Caveat}");
        }

        if (replay is not null && Replay(replay).Json() != last!.Json())
        {
            Console.Error.WriteLine($"Hegel, {fault}, seed {seed}: the blob replays to {Replay(replay).Ops.Count} ops, and the last failing case had {last.Ops.Count}");
        }

        return new Outcome(Name, fault, seed, found, runs - found, last, searchMs, total - searchMs, replay);
    }

    public override Sequence Replay(string replay)
    {
        Sequence? replayed = null;
        Property.Run(
            testCase =>
            {
                var sequence = Harness.Build(new HegelChoices(testCase));
                replayed ??= sequence;
                throw new InvalidOperationException("replayed");
            },
            new Settings { Database = Database.Disabled, ReproduceFailure = [replay] },
            Reporter.Silent);
        return replayed ?? throw new InvalidOperationException("Hegel did not run the saved case.");
    }

    public override IEnumerable<(IReadOnlyList<ulong>, Sequence)> Generate(ulong seed, int cases)
    {
        var made = new List<(IReadOnlyList<ulong>, Sequence)>();
        Property.Run(
            testCase =>
            {
                var recording = new Recording(new HegelChoices(testCase));
                made.Add((recording.Draws, Harness.Build(recording)));
            },
            Settings(seed, cases) with { Phases = Phase.Generate },
            Reporter.Silent);
        return made;
    }

    private static Settings Settings(ulong seed, int cases) =>
        new() { TestCases = cases, Seed = seed, Database = Database.Disabled, PrintBlob = true };

    private sealed class HegelChoices(TestCase testCase) : IChoices
    {
        public ulong Draw(ulong max) => (ulong)testCase.GenerateInteger(0, (long)max);
    }
}
