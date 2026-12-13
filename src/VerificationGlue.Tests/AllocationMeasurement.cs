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
/// The bytes that the body of an allocation test allocated in each measured run, and what the runner saw while it
/// measured them. <see cref="IAllocationPolicy.Check"/> reads it to decide whether the bytes pass.
/// </summary>
public sealed class AllocationMeasurement
{
    /// <summary>The calls of the body in one batch of <see cref="AllocationSettings.UntilStable"/>.</summary>
    internal const int BatchCalls = 50;

    /// <summary>The pause after each batch of <see cref="AllocationSettings.UntilStable"/>.</summary>
    internal const int BatchPauseMilliseconds = 200;

    /// <summary>The most batches of <see cref="AllocationSettings.UntilStable"/>.</summary>
    internal const int MaxBatches = 10;

    // The first batch whose bytes are compared with the batch before it.
    private const int FirstComparedBatch = 3;

    private readonly List<long> _runs = [];
    private readonly List<long?> _batches = [];

    private AllocationMeasurement(AllocationSettings settings, bool optimized)
    {
        Settings = settings;
        Optimized = optimized;
    }

    /// <summary>The settings the body was measured with.</summary>
    public AllocationSettings Settings { get; }

    /// <summary>
    /// The bytes of each measured run that no gen2 collection discarded, in order. With more than one
    /// <see cref="AllocationSettings.Operations"/>, each is the run's bytes divided by them and rounded to even.
    /// </summary>
    public IReadOnlyList<long> Runs => _runs;

    /// <summary>
    /// True when each of the <see cref="AllocationSettings.Runs"/> has a count, and so does the run after a gen0
    /// collection when <see cref="AllocationSettings.MeasureAfterGen0"/> is true.
    /// </summary>
    public bool IsMeasured =>
        _runs.Count == Settings.Runs && (!Settings.MeasureAfterGen0 || AfterGen0 is not null);

    /// <summary>The fewest bytes of <see cref="Runs"/>. Read it only when <see cref="IsMeasured"/> is true.</summary>
    public long Least { get; private set; } = long.MaxValue;

    /// <summary>
    /// The bytes of the run right after <c>GC.Collect(0)</c>, for one operation as <see cref="Runs"/> gives them. Null
    /// when <see cref="AllocationSettings.MeasureAfterGen0"/> is false, or when a gen2 collection discarded each try.
    /// </summary>
    public long? AfterGen0 { get; private set; }

    /// <summary>
    /// The bytes measured after each batch of <see cref="AllocationSettings.UntilStable"/>, in order, or null for a
    /// batch whose measurement saw a gen2 collection. Empty when it is false.
    /// </summary>
    public IReadOnlyList<long?> Batches => _batches;

    /// <summary>True when two batches in a row measured the same bytes before <see cref="MaxBatches"/>.</summary>
    public bool Settled { get; private set; }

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
    /// True when the body ran as optimized code could: the test assembly was built with the JIT optimizer enabled, or
    /// Native AOT compiled it. A Debug build gives false.
    /// </summary>
    public bool Optimized { get; }

    /// <summary>
    /// Measures <paramref name="body"/> with <paramref name="settings"/> and fails the test when a gen2 collection
    /// discarded each try of a run, or when <paramref name="check"/> does not pass the measurement. A failure counts
    /// as a check. Returns without a check when a call of the body recorded a failed check in the test's scope.
    /// </summary>
    /// <param name="context">The test's context.</param>
    /// <param name="body">The test method's body.</param>
    /// <param name="settings">The settings to measure with.</param>
    /// <param name="text">The check's text in the failure, such as <c>[AllocationTest(0)]</c>.</param>
    /// <param name="expected">The failure's <c>expected</c> line when the measurement has no count.</param>
    /// <param name="check">Decides whether a measurement with a count passes.</param>
    internal static async ValueTask CheckAsync(
        TestContext context, Func<ValueTask> body, AllocationSettings settings, string text, string expected, Func<AllocationMeasurement, AllocationVerdict> check)
    {
        if (await MeasureAsync(context, body, settings) is not { } measurement)
        {
            return;
        }

        var test = context.Test;
        CheckReports.Listener?.CheckRan(test.FilePath, test.Line);
        if (!measurement.IsMeasured)
        {
            throw measurement.Failure(test, text, expected, null);
        }

        if (check(measurement) is { Passed: false } verdict)
        {
            throw measurement.Failure(test, text, verdict.Expected!, verdict);
        }
    }

    /// <summary>
    /// Measures <paramref name="body"/> through <see cref="AllocationRun.MeasureAsync"/>, which counts every thread its
    /// flow runs on. It collects garbage and waits for finalizers, and warms up: it calls the body
    /// <see cref="AllocationSettings.WarmUp"/> times, or runs batches until two in a row measure the same bytes when
    /// <see cref="AllocationSettings.UntilStable"/> is true. Then it measures <see cref="AllocationSettings.Runs"/>
    /// runs of <see cref="AllocationSettings.Operations"/> calls each, and one more right after <c>GC.Collect(0)</c>
    /// when <see cref="AllocationSettings.MeasureAfterGen0"/> is true. It discards a run in which the gen2 collection
    /// count changed and tries it again, up to <see cref="AllocationTestAttribute.Tries"/> tries a run. A gen0 or gen1
    /// collection does not discard a run. Returns null when a call of the body recorded a failed check in the
    /// test's scope, because each further call would record it again.
    /// </summary>
    internal static async ValueTask<AllocationMeasurement?> MeasureAsync(TestContext context, Func<ValueTask> body, AllocationSettings settings)
    {
        var measurement = new AllocationMeasurement(settings, IsOptimized(context.Test.TestClass.Assembly));
        var failures = VerifyScope.Current?.Failures.Count ?? 0;
        Func<Task> call = settings.Operations == 1
            ? () => body().AsTask()
            : () => CallAsync(body, settings.Operations);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        if (settings.UntilStable)
        {
            for (var batch = 1; batch <= MaxBatches && !measurement.Settled; batch++)
            {
                for (var i = 0; i < BatchCalls; i++)
                {
                    ThrowIfCancelled(context);
                    await body();
                    if (Failed())
                    {
                        return null;
                    }
                }

                await Task.Delay(BatchPauseMilliseconds, context.CancellationToken);
                ThrowIfCancelled(context);
                var (bytes, _, _, gen2) = await measurement.RunAsync(call);
                if (Failed())
                {
                    return null;
                }

                long? kept = gen2 == 0 ? bytes : null;
                if (kept is null)
                {
                    GC.WaitForPendingFinalizers();
                }

                measurement._batches.Add(kept);
                measurement.Settled = batch >= FirstComparedBatch && kept is not null && measurement._batches[^2] == kept;
            }
        }
        else
        {
            for (var i = 0; i < settings.WarmUp; i++)
            {
                ThrowIfCancelled(context);
                await body();
                if (Failed())
                {
                    return null;
                }
            }
        }

        for (var run = 0; run < settings.Runs; run++)
        {
            var (failed, bytes) = await measurement.TryRunAsync(context, call, afterGen0: false, Failed);
            if (failed)
            {
                return null;
            }

            if (bytes is not { } kept)
            {
                return measurement;
            }

            measurement._runs.Add(kept);
            measurement.Least = Math.Min(measurement.Least, kept);
        }

        if (settings.MeasureAfterGen0)
        {
            var (failed, bytes) = await measurement.TryRunAsync(context, call, afterGen0: true, Failed);
            if (failed)
            {
                return null;
            }

            measurement.AfterGen0 = bytes;
        }

        return measurement;

        bool Failed() => VerifyScope.Current is { } scope && scope.Failures.Count > failures;
    }

    /// <summary>
    /// The failure of <paramref name="check"/> on <paramref name="test"/>. Its detail gives the reason of
    /// <paramref name="verdict"/>, or why the measurement has no count when it is null, then each run, the tries, the
    /// collections, the warm-up, the operations and how the test assembly was compiled.
    /// </summary>
    internal VerifyException Failure(TestDescriptor test, string check, string expected, AllocationVerdict? verdict)
    {
        var detail = new List<string>();
        string actual;
        if (verdict is not null)
        {
            actual = Bytes(verdict.Actual ?? Least);
            detail.Add(verdict.Reason!);
        }
        else
        {
            actual = "no count";
            var run = _runs.Count < Settings.Runs ? "run " + (_runs.Count + 1) : "the run after a gen0 collection";
            detail.Add($"each of the {AllocationTestAttribute.Tries} tries of {run} saw a gen2 collection, so the runner gives no count");
        }

        detail.Add("runs: " + (_runs.Count == 0 ? "none" : string.Join(", ", _runs.ConvertAll(Number)) + " bytes"));
        if (Settings.MeasureAfterGen0)
        {
            detail.Add("after a gen0 collection: " + (AfterGen0 is { } afterGen0 ? Bytes(afterGen0) : "no count"));
        }

        detail.Add($"tries: {Tries}, {Discarded} discarded because a gen2 collection ran, at most {AllocationTestAttribute.Tries} a run");
        detail.Add($"collections during the tries: gen0 {Gen0}, gen1 {Gen1}, gen2 {Gen2}");
        if (Settings.UntilStable)
        {
            var batches = Counted(_batches.Count, "batch", "batches");
            detail.Add(Settled
                ? $"warm-up: UntilStable, the bytes settled after {batches} of {BatchCalls} calls with a {BatchPauseMilliseconds} ms pause after each"
                : $"warm-up: UntilStable, the bytes did not settle in {batches} of {BatchCalls} calls with a {BatchPauseMilliseconds} ms pause after each");
            detail.Add("batches: " + string.Join(", ", _batches.ConvertAll(bytes => bytes is { } value ? Number(value) : "discarded")) + " bytes");
        }
        else
        {
            detail.Add("warm-up: " + Counted(Settings.WarmUp, "call", "calls"));
        }

        detail.Add(Settings.Operations == 1
            ? "Operations: 1 call a run"
            : $"Operations: {Number(Settings.Operations)} calls a run, so each run is its bytes divided by {Number(Settings.Operations)} and rounded to even");
        detail.Add("build: " + Build(test.TestClass.Assembly));
        return VerifyFailure.Labelled(check, test.FilePath, test.Line, actual, expected, detail);
    }

    /// <summary>Whether the JIT optimized <paramref name="assembly"/>, from its <see cref="DebuggableAttribute"/>.</summary>
    internal static string Build(Assembly assembly)
    {
        if (NativeAot.Skip)
        {
            return "Native AOT compiled the code ahead of time";
        }

        var name = assembly.GetName().Name;
        return IsOptimized(assembly)
            ? $"{name} was built with the JIT optimizer enabled"
            : $"{name} was built with the JIT optimizer disabled, so the body ran without optimization";
    }

    /// <summary><paramref name="bytes"/> as a failure writes them, such as <c>1024 bytes</c>.</summary>
    internal static string Bytes(long bytes) => Number(bytes) + (bytes == 1 ? " byte" : " bytes");

    private static bool IsOptimized(Assembly assembly) =>
        NativeAot.Skip || assembly.GetCustomAttribute<DebuggableAttribute>() is not { IsJITOptimizerDisabled: true };

    /// <summary>
    /// Measures one run of <paramref name="call"/>, right after <c>GC.Collect(0)</c> when <paramref name="afterGen0"/>
    /// is true, and tries again after a gen2 collection, up to <see cref="AllocationTestAttribute.Tries"/> tries.
    /// Returns its bytes for one operation, or null when each try saw a gen2 collection. Failed is true when a call
    /// recorded a failed check.
    /// </summary>
    private async ValueTask<(bool Failed, long? Bytes)> TryRunAsync(TestContext context, Func<Task> call, bool afterGen0, Func<bool> failed)
    {
        for (var attempt = 0; attempt < AllocationTestAttribute.Tries; attempt++)
        {
            ThrowIfCancelled(context);
            if (afterGen0)
            {
                GC.Collect(0);
            }

            var (bytes, gen0, gen1, gen2) = await RunAsync(call);
            Tries++;
            Gen0 += gen0;
            Gen1 += gen1;
            Gen2 += gen2;
            if (failed())
            {
                return (true, null);
            }

            if (gen2 == 0)
            {
                return (false, bytes);
            }

            // A gen2 collection queues the callbacks that trim ArrayPool<T>.Shared, so let them finish first.
            Discarded++;
            GC.WaitForPendingFinalizers();
        }

        return (false, null);
    }

    /// <summary>
    /// Measures one run of <paramref name="call"/>. Returns its bytes for one operation and the collections of each
    /// generation during it.
    /// </summary>
    private async ValueTask<(long Bytes, int Gen0, int Gen1, int Gen2)> RunAsync(Func<Task> call)
    {
        var gen0 = GC.CollectionCount(0);
        var gen1 = GC.CollectionCount(1);
        var gen2 = GC.CollectionCount(2);
        var bytes = await AllocationRun.MeasureAsync(call);
        return (PerOperation(bytes), GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2);
    }

    /// <summary><paramref name="total"/> divided by <see cref="AllocationSettings.Operations"/>, rounded to even.</summary>
    private long PerOperation(long total)
    {
        var operations = Settings.Operations;
        var quotient = Math.DivRem(total, operations, out var remainder);
        var twice = remainder * 2;
        return twice > operations || (twice == operations && quotient % 2 == 1) ? quotient + 1 : quotient;
    }

    /// <summary>
    /// Calls <paramref name="body"/> <paramref name="operations"/> times. It is not an async method, so a body that
    /// completes synchronously adds no state machine to the run's bytes. When the body suspends, the state machine of
    /// <see cref="CallRestAsync"/> counts in the run once.
    /// </summary>
    private static Task CallAsync(Func<ValueTask> body, int operations)
    {
        for (var i = 0; i < operations; i++)
        {
            var pending = body();
            if (!pending.IsCompletedSuccessfully)
            {
                return CallRestAsync(pending, body, operations - i - 1);
            }

            pending.GetAwaiter().GetResult();
        }

        return Task.CompletedTask;
    }

    private static async Task CallRestAsync(ValueTask pending, Func<ValueTask> body, int remaining)
    {
        await pending;
        for (var i = 0; i < remaining; i++)
        {
            await body();
        }
    }

    private static string Counted(int count, string one, string many) => Number(count) + " " + (count == 1 ? one : many);

    private static void ThrowIfCancelled(TestContext context) => context.CancellationToken.ThrowIfCancellationRequested();

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
