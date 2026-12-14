using System;
using System.Collections.Generic;

namespace VerificationGlue.Tests;

/// <summary>
/// Decides how <see cref="AllocationTestAttribute{TPolicy}"/> measures a test's body and whether the bytes pass. The
/// attribute creates the policy with <c>new TPolicy()</c> for each run of the test, so the policy can keep what
/// <see cref="Configure"/> read for <see cref="Check"/>. Both receive the attribute's <c>args</c> and the test's
/// <see cref="TestContext"/>.
/// </summary>
/// <example>
/// A policy that passes when the fewest bytes are at most the limit that limits.json gives for the key in
/// <c>args[0]</c>. A fixed ceiling needs no policy: <c>[AllocationTest(1024, Mode = AllocationMode.AtMost)]</c>.
/// <code>
/// public sealed class FileLimit : IAllocationPolicy
/// {
///     private long _limit;
///
///     public AllocationSettings Configure(IReadOnlyList&lt;string&gt; args, TestContext context, AllocationSettings settings)
///     {
///         using var limits = JsonDocument.Parse(File.ReadAllText("limits.json"));
///         _limit = limits.RootElement.GetProperty(args[0]).GetInt64();
///         return settings;
///     }
///
///     public AllocationVerdict Check(IReadOnlyList&lt;string&gt; args, TestContext context, AllocationMeasurement measurement) =&gt;
///         measurement.Least &lt;= _limit
///             ? AllocationVerdict.Pass
///             : AllocationVerdict.Fail($"at most {_limit} bytes", $"{measurement.Least - _limit} more than the limit");
/// }
///
/// [AllocationTest&lt;FileLimit&gt;("parse-order")]
/// public void Parses() =&gt; Parser.Parse("{}");
/// </code>
/// </example>
public interface IAllocationPolicy
{
    /// <summary>
    /// The settings to measure with, called before the runner calls the body. The default returns
    /// <paramref name="settings"/> unchanged.
    /// </summary>
    /// <param name="args">The attribute's <c>args</c>.</param>
    /// <param name="context">The test's context.</param>
    /// <param name="settings">
    /// The settings that the attribute's <see cref="AllocationTestAttribute{TPolicy}.WarmUp"/>,
    /// <see cref="AllocationTestAttribute{TPolicy}.UntilStable"/>, <see cref="AllocationTestAttribute{TPolicy}.Operations"/>,
    /// <see cref="AllocationTestAttribute{TPolicy}.Runs"/> and <see cref="AllocationTestAttribute{TPolicy}.MeasureAfterGen0"/>
    /// set.
    /// </param>
    AllocationSettings Configure(IReadOnlyList<string> args, TestContext context, AllocationSettings settings) => settings;

    /// <summary>
    /// Whether <paramref name="measurement"/> passes. The runner calls it only when
    /// <see cref="AllocationMeasurement.IsMeasured"/> is true. When a gen2 collection discarded every try of a run,
    /// the test fails with no count and the policy is not asked.
    /// </summary>
    /// <param name="args">The attribute's <c>args</c>.</param>
    /// <param name="context">The test's context.</param>
    /// <param name="measurement">The bytes of each run and what the runner saw while it measured them.</param>
    AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement);
}

/// <summary>
/// What <see cref="IAllocationPolicy.Check"/> decided: <see cref="Pass"/>, or a failure from <see cref="Fail"/> that
/// the runner reports with the measurement.
/// </summary>
public sealed class AllocationVerdict
{
    private AllocationVerdict(bool passed, string? expected, string? reason, long? actual)
    {
        Passed = passed;
        Expected = expected;
        Reason = reason;
        Actual = actual;
    }

    /// <summary>The verdict that the bytes pass.</summary>
    public static AllocationVerdict Pass { get; } = new(true, null, null, null);

    /// <summary>True when the bytes pass.</summary>
    public bool Passed { get; }

    /// <summary>What the policy expected, as the failure's <c>expected</c> line writes it. Null when <see cref="Passed"/> is true.</summary>
    public string? Expected { get; }

    /// <summary>Why the bytes fail, the failure's first <c>detail</c> line. Null when <see cref="Passed"/> is true.</summary>
    public string? Reason { get; }

    /// <summary>The bytes the failure's <c>actual</c> line gives, or null for <see cref="AllocationMeasurement.Least"/>.</summary>
    public long? Actual { get; }

    /// <summary>A failure.</summary>
    /// <param name="expected">What the policy expected, such as <c>at most 1024 bytes</c>.</param>
    /// <param name="reason">Why the bytes fail, such as <c>8 more than the ceiling</c>.</param>
    /// <param name="actual">
    /// The bytes the failure's <c>actual</c> line gives, such as <see cref="AllocationMeasurement.AfterGen0"/>, or
    /// null for <see cref="AllocationMeasurement.Least"/>.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="expected"/> or <paramref name="reason"/> is null or empty.</exception>
    public static AllocationVerdict Fail(string expected, string reason, long? actual = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(expected);
        ArgumentException.ThrowIfNullOrEmpty(reason);
        return new AllocationVerdict(false, expected, reason, actual);
    }
}
