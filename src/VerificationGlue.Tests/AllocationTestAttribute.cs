using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Marks a test that checks the bytes its body allocates, such as <c>[AllocationTest(0)]</c>. A method with only
/// this attribute is a test. The test runs in the exclusive schedule group <c>allocations</c> with
/// <see cref="ScheduleGroupAttribute.MaxParallel"/> 1, so no other test runs beside it. After the runner creates the
/// test class and awaits <see cref="IAsyncInitializer"/>, it collects garbage, resolves the test's arguments once and
/// calls its body <see cref="WarmUp"/> times, or in batches until its bytes settle when <see cref="UntilStable"/> is
/// true. Then it measures <see cref="VerifySyntax.AllocatedRuns"/> runs of <see cref="Operations"/> calls of the body,
/// sync or async, on every thread its execution context flows to, and keeps the fewest bytes for one call. It
/// discards a run in which a gen2 collection happened and runs it again, up to <see cref="Tries"/> tries a run. The
/// test passes when the fewest bytes equal <see cref="Bytes"/>. Otherwise it fails with the expected and measured
/// bytes, each run, the gen0, gen1 and gen2 collection counts, the tries, the warm-up, the operations, and whether
/// the test assembly was built without optimization. A check in the body runs in each call and counts in the bytes.
/// </summary>
[ScheduleGroup("allocations", Exclusive = true, MaxParallel = 1)]
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class AllocationTestAttribute : Attribute, ITestAttribute, ITestBodyRunner
{
    /// <summary>
    /// The tries of each measured run. A try in which a gen2 collection happened is discarded. When every try of a
    /// run is discarded, the test fails and gives no count.
    /// </summary>
    public const int Tries = 5;

    private AllocationSettings _settings = new();

    /// <param name="bytes">The bytes that one warm call of the test's body allocates.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is negative.</exception>
    public AllocationTestAttribute(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        Bytes = bytes;
    }

    /// <summary>
    /// The bytes that one warm call of the test's body allocates. With more than one <see cref="Operations"/>, the
    /// bytes of a run divided by them and rounded to even.
    /// </summary>
    public long Bytes { get; }

    /// <inheritdoc cref="AllocationSettings.WarmUp"/>
    public int WarmUp
    {
        get => _settings.WarmUp;
        set => _settings = _settings with { WarmUp = value };
    }

    /// <inheritdoc cref="AllocationSettings.UntilStable"/>
    public bool UntilStable
    {
        get => _settings.UntilStable;
        set => _settings = _settings with { UntilStable = value };
    }

    /// <inheritdoc cref="AllocationSettings.Operations"/>
    public int Operations
    {
        get => _settings.Operations;
        set => _settings = _settings with { Operations = value };
    }

    ValueTask ITestBodyRunner.RunBodyAsync(TestContext context, Func<ValueTask> body)
    {
        var expected = AllocationMeasurement.Bytes(Bytes);
        return AllocationMeasurement.CheckAsync(
            context,
            body,
            _settings,
            "[AllocationTest(" + Bytes.ToString(CultureInfo.InvariantCulture) + ")]",
            expected,
            measurement => measurement.Least == Bytes
                ? AllocationVerdict.Pass
                : AllocationVerdict.Fail(expected, measurement.Least > Bytes
                    ? (measurement.Least - Bytes).ToString(CultureInfo.InvariantCulture) + " more than expected"
                    : (Bytes - measurement.Least).ToString(CultureInfo.InvariantCulture) + " less than expected"));
    }
}

/// <summary>
/// Marks a test whose allocations the policy <typeparamref name="TPolicy"/> checks, such as
/// <c>[AllocationTest&lt;Ceiling&gt;("1024")]</c>. A method with only this attribute is a test. Like
/// <see cref="AllocationTestAttribute"/>, the test runs in the exclusive schedule group <c>allocations</c> with
/// <see cref="ScheduleGroupAttribute.MaxParallel"/> 1, so no other test runs beside it. For each run of the test, the
/// attribute creates the policy with <c>new TPolicy()</c>, so no reflection runs under Native AOT.
/// <see cref="IAllocationPolicy.Configure"/> receives <see cref="Args"/>, the test's context and the settings of
/// <see cref="WarmUp"/>, <see cref="UntilStable"/> and <see cref="Operations"/>, and returns the settings to measure
/// with. The runner measures the body as <see cref="AllocationTestAttribute"/> describes, and
/// <see cref="IAllocationPolicy.Check"/> decides whether the measurement passes. A failure's check is the attribute
/// with the policy's name and its args, such as <c>[AllocationTest&lt;Ceiling&gt;("1024")]</c>, and its detail gives
/// the policy's reason, each run, the collections, the tries, the settings and whether the build was optimized.
/// </summary>
/// <typeparam name="TPolicy">The policy that sets how the body is measured and decides whether its bytes pass.</typeparam>
[ScheduleGroup("allocations", Exclusive = true, MaxParallel = 1)]
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class AllocationTestAttribute<TPolicy> : Attribute, ITestAttribute, ITestBodyRunner
    where TPolicy : IAllocationPolicy, new()
{
    private AllocationSettings _settings = new();

    /// <param name="args">The arguments that the policy receives, such as a limit or the key of one in a file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="args"/> is null.</exception>
    public AllocationTestAttribute(params string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        Args = Array.AsReadOnly(args);
    }

    /// <summary>The arguments that the policy receives.</summary>
    public IReadOnlyList<string> Args { get; }

    /// <inheritdoc cref="AllocationSettings.WarmUp"/>
    public int WarmUp
    {
        get => _settings.WarmUp;
        set => _settings = _settings with { WarmUp = value };
    }

    /// <inheritdoc cref="AllocationSettings.UntilStable"/>
    public bool UntilStable
    {
        get => _settings.UntilStable;
        set => _settings = _settings with { UntilStable = value };
    }

    /// <inheritdoc cref="AllocationSettings.Operations"/>
    public int Operations
    {
        get => _settings.Operations;
        set => _settings = _settings with { Operations = value };
    }

    ValueTask ITestBodyRunner.RunBodyAsync(TestContext context, Func<ValueTask> body)
    {
        var name = CaptureKey.CSharpName(typeof(TPolicy));
        var policy = new TPolicy();
        var settings = policy.Configure(Args, context, _settings)
            ?? throw new InvalidOperationException(name + ".Configure returned null in place of the settings.");
        return AllocationMeasurement.CheckAsync(
            context,
            body,
            settings,
            "[AllocationTest<" + name + ">" + (Args.Count == 0 ? "" : "(" + string.Join(", ", Args.Select(Literal)) + ")") + "]",
            "a count for " + name + " to check",
            measurement => policy.Check(Args, context, measurement)
                ?? throw new InvalidOperationException(name + ".Check returned null in place of a verdict."));
    }

    private static string Literal(string? text) =>
        text is null ? "null" : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
