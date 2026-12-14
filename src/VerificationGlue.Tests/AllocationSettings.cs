using System;
using System.Collections.Generic;
using System.Globalization;

namespace VerificationGlue.Tests;

/// <summary>
/// How an allocation test measures its body: the calls before the measurement, the calls in one measured run, the
/// measured runs, and whether one more run follows a gen0 collection. <see cref="AllocationTestAttribute"/> and
/// <see cref="AllocationTestAttribute{TPolicy}"/> set each of them with a property of the same name, such as
/// <c>[AllocationTest(0, Runs = 5)]</c>. <see cref="IAllocationPolicy.Configure"/> can change any of them with
/// <c>with</c>, such as <c>settings with { Runs = 5 }</c>.
/// </summary>
public sealed record AllocationSettings
{
    private readonly int _warmUp = 1;
    private readonly int _operations = 1;
    private readonly int _runs = VerifySyntax.AllocatedRuns;

    /// <summary>
    /// The calls of the test's body before the measured calls. The default is 1. The runner ignores it when
    /// <see cref="UntilStable"/> is true. A Debug build is not optimized however many calls it makes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int WarmUp
    {
        get => _warmUp;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(WarmUp), "WarmUp is the calls of the body before the measured runs, 0 or more.");
            }

            _warmUp = value;
        }
    }

    /// <summary>
    /// True to warm up the test's body until its bytes settle, in place of the <see cref="WarmUp"/> calls, so the
    /// runner measures the code that the JIT optimized. The default is false. The runner calls the body 50 times,
    /// pauses for 200 ms and measures one run. It repeats that batch until two batches in a row measure the same
    /// bytes, from the second batch on, up to 10 batches. When the bytes do not settle in 10 batches, the runner
    /// measures anyway. A failure gives the bytes of each batch, and says whether they settled.
    /// </summary>
    /// <remarks>
    /// A count of calls alone does not reach optimized code. Tiered compilation promotes a method after 30 calls. It
    /// starts counting calls and compiles the promoted method on a background thread only after about 100 ms in which
    /// the runtime compiled no new code. Tiered PGO adds an instrumented tier between the first tier and the optimized
    /// one. So a batch makes 50 calls, which is more than 30, and its pause of 200 ms is twice the delay. Each batch
    /// and its pause leave time for one promotion. The bytes after the first batch are those of the first tier, so the
    /// runner does not compare them, and an instrumented batch that measures the same bytes does not end the warm-up
    /// before the optimized code runs. Ten batches leave room for both promotions and for a body whose bytes change in
    /// its first calls, and their pauses take at most 2 seconds. A Debug build is not optimized however many batches it
    /// runs. Under Native AOT, a body whose bytes do not change settles after 3 batches.
    /// </remarks>
    public bool UntilStable { get; init; }

    /// <summary>
    /// The calls of the test's body in one measured run. The default is 1, the exact bytes of one call. The runner
    /// divides the bytes of a run by <see cref="Operations"/> and rounds to even, and keeps the fewest of the
    /// <see cref="Runs"/>. A gen2 collection during a run discards the whole run. A larger value suits a body that
    /// allocates now and then, such as a cache that refills or a list that grows: a body that allocates 8,216 bytes
    /// once in 1,000 calls measures 8 bytes with <c>Operations = 1000</c>. With 1, it measures 0 bytes, because at
    /// most one of the single-call runs allocates.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int Operations
    {
        get => _operations;
        init
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(Operations), "Operations is the calls of the body in one measured run, 1 or more.");
            }

            _operations = value;
        }
    }

    /// <summary>
    /// The measured runs of <see cref="Operations"/> calls each. The default is <see cref="VerifySyntax.AllocatedRuns"/>.
    /// The runner keeps the fewest bytes of them as <see cref="AllocationMeasurement.Least"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int Runs
    {
        get => _runs;
        init
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(Runs), "Runs is the measured runs of the body, 1 or more.");
            }

            _runs = value;
        }
    }

    /// <summary>
    /// True to measure one more run right after <c>GC.Collect(0)</c>, after the <see cref="Runs"/>, and keep its bytes
    /// as <see cref="AllocationMeasurement.AfterGen0"/>. The default is false. The run shows code that rebuilds a cache
    /// the collector dropped, such as one held by a <see cref="WeakReference{T}"/>, which the warm runs do not show.
    /// <see cref="AllocationTestAttribute"/> compares that run with its bytes as it compares the fewest bytes, and a
    /// policy reads <see cref="AllocationMeasurement.AfterGen0"/>.
    /// </summary>
    public bool MeasureAfterGen0 { get; init; }

    /// <summary>
    /// The settings that differ from their defaults, as the named arguments of an attribute, such as
    /// <c>WarmUp = 3</c>, in the order of the properties.
    /// </summary>
    internal IEnumerable<string> NamedArguments()
    {
        if (WarmUp != 1)
        {
            yield return "WarmUp = " + WarmUp.ToString(CultureInfo.InvariantCulture);
        }

        if (UntilStable)
        {
            yield return "UntilStable = true";
        }

        if (Operations != 1)
        {
            yield return "Operations = " + Operations.ToString(CultureInfo.InvariantCulture);
        }

        if (Runs != VerifySyntax.AllocatedRuns)
        {
            yield return "Runs = " + Runs.ToString(CultureInfo.InvariantCulture);
        }

        if (MeasureAfterGen0)
        {
            yield return "MeasureAfterGen0 = true";
        }
    }
}
