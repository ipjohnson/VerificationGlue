using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// How <see cref="AllocationTestAttribute"/> compares the fewest bytes of its measured runs with
/// <see cref="AllocationTestAttribute.Bytes"/>.
/// </summary>
public enum AllocationMode
{
    /// <summary>
    /// The bytes pass when they are within <see cref="AllocationTestAttribute.Tolerance"/> of
    /// <see cref="AllocationTestAttribute.Bytes"/>, which is equality at the default tolerance of 0.
    /// </summary>
    Exact,

    /// <summary>The bytes pass when they are less than or equal to <see cref="AllocationTestAttribute.Bytes"/>.</summary>
    AtMost,

    /// <summary>The bytes pass when they are greater than or equal to <see cref="AllocationTestAttribute.Bytes"/>.</summary>
    AtLeast,
}

/// <summary>
/// Marks a test that checks the bytes its body allocates, such as <c>[AllocationTest(0)]</c> or
/// <c>[AllocationTest(1024, Mode = AllocationMode.AtMost)]</c>. A method with only this attribute is a test. The test
/// runs in the exclusive schedule group <c>allocations</c> with <see cref="ScheduleGroupAttribute.MaxParallel"/> 1, so
/// no other test runs beside it. After the runner creates the test class and awaits <see cref="IAsyncInitializer"/>, it
/// collects garbage, resolves the test's arguments once and calls its body <see cref="WarmUp"/> times, or in batches
/// until its bytes settle when <see cref="UntilStable"/> is true. Then it measures <see cref="Runs"/> runs of
/// <see cref="Operations"/> calls of the body, sync or async, on every thread its execution context flows to, and keeps
/// the fewest bytes for one call. It discards a run in which a gen2 collection happened and runs it again, up to
/// <see cref="Tries"/> tries a run. The test passes when the fewest bytes compare with <see cref="Bytes"/> as
/// <see cref="Mode"/> and <see cref="Tolerance"/> say. With <see cref="MeasureAfterGen0"/>, the run after a gen0
/// collection must pass the same comparison. Otherwise the test fails with the expected and measured bytes, each run,
/// the gen0, gen1 and gen2 collection counts, the tries, the warm-up, the operations, and whether the test assembly was
/// built without optimization. A check in the body runs in each call and counts in the bytes.
/// </summary>
/// <remarks>
/// Every mode compares the fewest bytes of the measured runs. The fewest bytes leave out one-time costs, such as a
/// pool thread's first use, so a single cold run does not set the ceiling.
/// </remarks>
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
    private AllocationMode _mode;
    private long _tolerance;

    /// <param name="bytes">The bytes that one warm call of the test's body allocates.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is negative.</exception>
    public AllocationTestAttribute(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        Bytes = bytes;
    }

    /// <summary>
    /// The bytes that one warm call of the test's body allocates, or its ceiling or floor as <see cref="Mode"/> says.
    /// With more than one <see cref="Operations"/>, the bytes of a run divided by them and rounded to even.
    /// </summary>
    public long Bytes { get; }

    /// <summary>
    /// How the fewest bytes of the measured runs compare with <see cref="Bytes"/>. The default is
    /// <see cref="AllocationMode.Exact"/>. <c>[AllocationTest(1024, Mode = AllocationMode.AtMost)]</c> passes at 1024
    /// bytes or fewer, and <c>[AllocationTest(64, Mode = AllocationMode.AtLeast)]</c> at 64 bytes or more.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not an <see cref="AllocationMode"/> member.</exception>
    public AllocationMode Mode
    {
        get => _mode;
        set
        {
            if (value is not (AllocationMode.Exact or AllocationMode.AtMost or AllocationMode.AtLeast))
            {
                throw new ArgumentOutOfRangeException(nameof(Mode), "Mode is AllocationMode.Exact, AllocationMode.AtMost or AllocationMode.AtLeast.");
            }

            _mode = value;
        }
    }

    /// <summary>
    /// The bytes by which the fewest bytes may differ from <see cref="Bytes"/>, more or less, under
    /// <see cref="AllocationMode.Exact"/>. The default is 0, so the bytes must equal <see cref="Bytes"/>.
    /// <c>[AllocationTest(300, Tolerance = 150)]</c> passes from 150 to 450 bytes. It suits an async body whose awaits
    /// suspend, whose bytes vary by tens of bytes. A test that sets it above 0 with <see cref="AllocationMode.AtMost"/>
    /// or <see cref="AllocationMode.AtLeast"/> fails before its body runs, because they do not combine.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long Tolerance
    {
        get => _tolerance;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Tolerance), "Tolerance is the bytes that the count may differ from Bytes by, 0 or more.");
            }

            _tolerance = value;
        }
    }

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

    /// <inheritdoc cref="AllocationSettings.Runs"/>
    public int Runs
    {
        get => _settings.Runs;
        set => _settings = _settings with { Runs = value };
    }

    /// <inheritdoc cref="AllocationSettings.MeasureAfterGen0"/>
    public bool MeasureAfterGen0
    {
        get => _settings.MeasureAfterGen0;
        set => _settings = _settings with { MeasureAfterGen0 = value };
    }

    ValueTask ITestBodyRunner.RunBodyAsync(TestContext context, Func<ValueTask> body)
    {
        if (Tolerance > 0 && Mode != AllocationMode.Exact)
        {
            throw new InvalidOperationException(
                $"Tolerance does not combine with Mode = AllocationMode.{Mode}. Tolerance widens an AllocationMode.Exact count only.");
        }

        var named = new List<string>();
        if (Mode != AllocationMode.Exact)
        {
            named.Add("Mode = AllocationMode." + Mode);
        }

        if (Tolerance != 0)
        {
            named.Add("Tolerance = " + Number(Tolerance));
        }

        named.AddRange(_settings.NamedArguments());
        var expected = Mode switch
        {
            AllocationMode.AtMost => "at most " + AllocationMeasurement.Bytes(Bytes),
            AllocationMode.AtLeast => "at least " + AllocationMeasurement.Bytes(Bytes),
            _ when Tolerance == 0 => AllocationMeasurement.Bytes(Bytes),
            _ => AllocationMeasurement.Bytes(Bytes) + " within " + Number(Tolerance),
        };

        return AllocationMeasurement.CheckAsync(
            context,
            body,
            _settings,
            "[AllocationTest(" + string.Join(", ", named.Prepend(Number(Bytes))) + ")]",
            expected,
            measurement =>
            {
                if (Outside(measurement.Least) is { } reason)
                {
                    return AllocationVerdict.Fail(expected, measurement.Settings.MeasureAfterGen0 ? "the fewest of the runs: " + reason : reason);
                }

                return measurement.AfterGen0 is { } afterGen0 && Outside(afterGen0) is { } afterReason
                    ? AllocationVerdict.Fail(expected, "the run after a gen0 collection: " + afterReason, afterGen0)
                    : AllocationVerdict.Pass;
            });
    }

    /// <summary>How far <paramref name="bytes"/> are outside what <see cref="Mode"/> and <see cref="Tolerance"/> pass, or null when they pass.</summary>
    private string? Outside(long bytes) => Mode switch
    {
        AllocationMode.AtMost => bytes > Bytes ? Number(bytes - Bytes) + " more than the ceiling" : null,
        AllocationMode.AtLeast => bytes < Bytes ? Number(Bytes - bytes) + " less than the floor" : null,
        _ when Tolerance == 0 => bytes > Bytes ? Number(bytes - Bytes) + " more than expected"
            : bytes < Bytes ? Number(Bytes - bytes) + " less than expected"
            : null,
        _ => bytes - Bytes > Tolerance ? Number(bytes - Bytes - Tolerance) + " more than the tolerance allows"
            : Bytes - bytes > Tolerance ? Number(Bytes - bytes - Tolerance) + " less than the tolerance allows"
            : null,
    };

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Marks a test whose allocations the policy <typeparamref name="TPolicy"/> checks, such as
/// <c>[AllocationTest&lt;FileLimit&gt;("parse-order")]</c>. Use it for a decision that the properties of
/// <see cref="AllocationTestAttribute"/> cannot express, such as a limit read from a file. A method with only this
/// attribute is a test. Like <see cref="AllocationTestAttribute"/>, the test runs in the exclusive schedule group
/// <c>allocations</c> with <see cref="ScheduleGroupAttribute.MaxParallel"/> 1, so no other test runs beside it. For
/// each run of the test, the attribute creates the policy with <c>new TPolicy()</c>, so no reflection runs under
/// Native AOT. <see cref="IAllocationPolicy.Configure"/> receives <see cref="Args"/>, the test's context and the
/// settings of <see cref="WarmUp"/>, <see cref="UntilStable"/>, <see cref="Operations"/>, <see cref="Runs"/> and
/// <see cref="MeasureAfterGen0"/>, and returns the settings to measure with. The runner measures the body as
/// <see cref="AllocationTestAttribute"/> describes, and <see cref="IAllocationPolicy.Check"/> decides whether the
/// measurement passes. A failure's check is the attribute with the policy's name, its args and each property that
/// differs from its default, such as <c>[AllocationTest&lt;FileLimit&gt;("parse-order", Runs = 5)]</c>, and its detail
/// gives the policy's reason, each run, the collections, the tries, the settings and whether the build was optimized.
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

    /// <inheritdoc cref="AllocationSettings.Runs"/>
    public int Runs
    {
        get => _settings.Runs;
        set => _settings = _settings with { Runs = value };
    }

    /// <inheritdoc cref="AllocationSettings.MeasureAfterGen0"/>
    public bool MeasureAfterGen0
    {
        get => _settings.MeasureAfterGen0;
        set => _settings = _settings with { MeasureAfterGen0 = value };
    }

    ValueTask ITestBodyRunner.RunBodyAsync(TestContext context, Func<ValueTask> body)
    {
        var name = CaptureKey.CSharpName(typeof(TPolicy));
        var policy = new TPolicy();
        var settings = policy.Configure(Args, context, _settings)
            ?? throw new InvalidOperationException(name + ".Configure returned null in place of the settings.");
        var arguments = Args.Select(Literal).Concat(_settings.NamedArguments()).ToList();
        return AllocationMeasurement.CheckAsync(
            context,
            body,
            settings,
            "[AllocationTest<" + name + ">" + (arguments.Count == 0 ? "" : "(" + string.Join(", ", arguments) + ")") + "]",
            "a count for " + name + " to check",
            measurement => policy.Check(Args, context, measurement)
                ?? throw new InvalidOperationException(name + ".Check returned null in place of a verdict."));
    }

    private static string Literal(string? text) =>
        text is null ? "null" : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
