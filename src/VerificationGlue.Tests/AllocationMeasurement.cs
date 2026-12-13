using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// An attribute that runs the test method's body in place of the runner's one call, such as
/// <see cref="AllocationTestAttribute"/>. The runner calls it after it created the test class and awaited
/// <see cref="IAsyncInitializer"/>, while the test's checks are counted, and disposes the instance after it.
/// Each call of <c>body</c> after the first reuses the arguments the first call resolved.
/// </summary>
internal interface ITestBodyRunner
{
    ValueTask RunBodyAsync(TestContext context, Func<ValueTask> body);
}

/// <summary>
/// The bytes that the body of an allocation test allocates in each measured run, and what the runner saw while it
/// measured them. <see cref="MeasureAsync"/> makes one.
/// </summary>
internal sealed class AllocationMeasurement
{
    private readonly List<long> _runs = [];

    private AllocationMeasurement(int warmUp) => WarmUp = warmUp;

    /// <summary>The bytes of each measured run that no gen2 collection discarded, in order.</summary>
    public IReadOnlyList<long> Runs => _runs;

    /// <summary>True when every one of the <see cref="VerifySyntax.AllocatedRuns"/> runs has a count.</summary>
    public bool IsMeasured => _runs.Count == VerifySyntax.AllocatedRuns;

    /// <summary>The fewest bytes of <see cref="Runs"/>. Read it only when <see cref="IsMeasured"/> is true.</summary>
    public long Least { get; private set; } = long.MaxValue;

    /// <summary>The calls of the body before the first measured run.</summary>
    public int WarmUp { get; }

    /// <summary>The measured calls of the body, with those discarded for a gen2 collection.</summary>
    public int Tries { get; private set; }

    /// <summary>The tries discarded because the gen2 collection count changed during them.</summary>
    public int Discarded { get; private set; }

    /// <summary>The gen0 collections during the tries.</summary>
    public int Gen0 { get; private set; }

    /// <summary>The gen1 collections during the tries.</summary>
    public int Gen1 { get; private set; }

    /// <summary>The gen2 collections during the tries.</summary>
    public int Gen2 { get; private set; }

    /// <summary>
    /// Measures <paramref name="body"/> through <see cref="AllocationRun.MeasureAsync"/>, which counts every thread its
    /// flow runs on. It collects garbage and waits for finalizers, calls the body <paramref name="warmUp"/> times, then
    /// measures <see cref="VerifySyntax.AllocatedRuns"/> runs. It discards a run in which the gen2 collection count
    /// changed and tries it again, up to <see cref="AllocationTestAttribute.Tries"/> tries a run. A gen0 or gen1
    /// collection does not discard a run. Returns null when a call of the body recorded a failed check in the
    /// test's scope, because each further call would record it again.
    /// </summary>
    public static async ValueTask<AllocationMeasurement?> MeasureAsync(TestContext context, Func<ValueTask> body, int warmUp)
    {
        var measurement = new AllocationMeasurement(warmUp);
        var failures = VerifyScope.Current?.Failures.Count ?? 0;
        Func<Task> call = () => body().AsTask();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        for (var i = 0; i < warmUp; i++)
        {
            ThrowIfCancelled(context);
            await body();
            if (Failed())
            {
                return null;
            }
        }

        for (var run = 0; run < VerifySyntax.AllocatedRuns; run++)
        {
            var kept = false;
            for (var attempt = 0; attempt < AllocationTestAttribute.Tries && !kept; attempt++)
            {
                ThrowIfCancelled(context);
                var gen0 = GC.CollectionCount(0);
                var gen1 = GC.CollectionCount(1);
                var gen2 = GC.CollectionCount(2);
                var bytes = await AllocationRun.MeasureAsync(call);
                var gen2After = GC.CollectionCount(2);
                measurement.Tries++;
                measurement.Gen0 += GC.CollectionCount(0) - gen0;
                measurement.Gen1 += GC.CollectionCount(1) - gen1;
                measurement.Gen2 += gen2After - gen2;
                if (Failed())
                {
                    return null;
                }

                if (gen2After != gen2)
                {
                    // A gen2 collection queues the callbacks that trim ArrayPool<T>.Shared, so let them finish first.
                    measurement.Discarded++;
                    GC.WaitForPendingFinalizers();
                    continue;
                }

                measurement._runs.Add(bytes);
                measurement.Least = Math.Min(measurement.Least, bytes);
                kept = true;
            }

            if (!kept)
            {
                break;
            }
        }

        return measurement;

        bool Failed() => VerifyScope.Current is { } scope && scope.Failures.Count > failures;
    }

    /// <summary>
    /// The failure of <paramref name="check"/> on <paramref name="test"/>, which expected <paramref name="expected"/>.
    /// Its detail gives each run, the tries, the collections, the warm-up and how the test assembly was compiled.
    /// </summary>
    public VerifyException Failure(TestDescriptor test, string check, long expected)
    {
        var detail = new List<string>();
        string actual;
        if (IsMeasured)
        {
            actual = Bytes(Least);
            detail.Add(Least > expected
                ? Number(Least - expected) + " more than expected"
                : Number(expected - Least) + " less than expected");
        }
        else
        {
            actual = "no count";
            detail.Add($"each of the {AllocationTestAttribute.Tries} tries of run {_runs.Count + 1} saw a gen2 collection, so the runner gives no count");
        }

        detail.Add("runs: " + (_runs.Count == 0 ? "none" : string.Join(", ", _runs.ConvertAll(Number)) + " bytes"));
        detail.Add($"tries: {Tries}, {Discarded} discarded because a gen2 collection ran, at most {AllocationTestAttribute.Tries} a run");
        detail.Add($"collections during the tries: gen0 {Gen0}, gen1 {Gen1}, gen2 {Gen2}");
        detail.Add($"warm-up: {WarmUp} {(WarmUp == 1 ? "call" : "calls")}");
        detail.Add("build: " + Build(test.TestClass.Assembly));
        return VerifyFailure.Labelled(check, test.FilePath, test.Line, actual, Bytes(expected), detail);
    }

    /// <summary>Whether the JIT optimized <paramref name="assembly"/>, from its <see cref="DebuggableAttribute"/>.</summary>
    internal static string Build(Assembly assembly)
    {
        if (NativeAot.Skip)
        {
            return "Native AOT compiled the code ahead of time";
        }

        var name = assembly.GetName().Name;
        return assembly.GetCustomAttribute<DebuggableAttribute>() is { IsJITOptimizerDisabled: true }
            ? $"{name} was built with the JIT optimizer disabled, so the body ran without optimization"
            : $"{name} was built with the JIT optimizer enabled";
    }

    private static void ThrowIfCancelled(TestContext context) => context.CancellationToken.ThrowIfCancellationRequested();

    private static string Bytes(long bytes) => Number(bytes) + (bytes == 1 ? " byte" : " bytes");

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
