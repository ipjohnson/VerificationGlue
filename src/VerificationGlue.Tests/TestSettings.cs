using System.Collections.Generic;
using System.ComponentModel;

namespace VerificationGlue.Tests;

/// <summary>
/// The settings of the tests that share them. The generator writes each distinct set once, and each
/// <see cref="TestMethodInfo"/> names one.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestSettings
{
    /// <summary>Creates settings. Generated code calls this.</summary>
    /// <param name="traits">The <c>[Trait]</c> names and values of the class and the method, class first.</param>
    /// <param name="isExplicit">True when <c>[Explicit]</c> is on the method or the class, so the test runs only when a filter names it.</param>
    /// <param name="ownProcess">True when <c>[OwnProcess]</c> is on the method or the class, so the test runs in a child process.</param>
    /// <param name="container">Builds the test's container, or is null when the test has none.</param>
    /// <param name="takesNoContainer">
    /// True when a container applies to the test's class or assembly but the test takes nothing from it, so
    /// the runner builds none.
    /// </param>
    /// <param name="skipConditions">
    /// The <c>[Skip]</c> and <c>[SkipWhen&lt;T&gt;]</c> attributes of the class and the method, in the order the
    /// runner asks them: the cheapest first.
    /// </param>
    /// <param name="schedule">The schedule group, its limits, the resources and the leases, or null for the default group.</param>
    /// <param name="attempts">The time limit, <c>[Retry]</c> and <c>[Repeat]</c>, or null for none of them.</param>
    /// <param name="allowNoChecks">
    /// The <c>Allow</c> of the nearest <c>[AllowNoChecks]</c>, or true with none when the assembly references another
    /// check library. It is also true when the test checks only through calls that the runner cannot count, such as a
    /// <c>[CountsAsCheck]</c> method.
    /// </param>
    public TestSettings(
        KeyValuePair<string, string>[]? traits = null,
        bool isExplicit = false,
        bool ownProcess = false,
        TestContainerBinding? container = null,
        bool takesNoContainer = false,
        TestSkipCondition[]? skipConditions = null,
        TestSchedule? schedule = null,
        TestAttempts? attempts = null,
        bool allowNoChecks = false)
    {
        AllowNoChecks = allowNoChecks;
        Traits = traits ?? [];
        IsExplicit = isExplicit;
        OwnProcess = ownProcess;
        Container = container;
        TakesNoContainer = takesNoContainer;
        SkipConditions = skipConditions ?? [];
        Schedule = schedule ?? TestSchedule.Default;
        Attempts = attempts ?? TestAttempts.None;
    }

    /// <summary>The <c>[Trait]</c> names and values of the class and the method, class first.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Traits { get; }

    /// <summary>True when <c>[Explicit]</c> is on the method or the class.</summary>
    public bool IsExplicit { get; }

    /// <summary>True when <c>[OwnProcess]</c> is on the method or the class.</summary>
    public bool OwnProcess { get; }

    /// <summary>Builds the test's container, or is null when the test has none.</summary>
    public TestContainerBinding? Container { get; }

    /// <summary>True when the test takes nothing from the container of its class or assembly.</summary>
    public bool TakesNoContainer { get; }

    /// <summary>The <c>[Skip]</c> and <c>[SkipWhen&lt;T&gt;]</c> conditions, cheapest first.</summary>
    public IReadOnlyList<TestSkipCondition> SkipConditions { get; }

    /// <summary>The schedule group, its limits, the resources and the leases.</summary>
    public TestSchedule Schedule { get; }

    /// <summary>The time limit, <c>[Retry]</c> and <c>[Repeat]</c>.</summary>
    public TestAttempts Attempts { get; }

    /// <summary>True when the tests may pass with no check.</summary>
    public bool AllowNoChecks { get; }
}

/// <summary>Where a test runs in the schedule, and what it holds while it runs.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestSchedule
{
    internal static readonly TestSchedule Default = new();

    /// <summary>Creates a schedule. Generated code calls this.</summary>
    /// <param name="group">The schedule group, from the narrowest <c>[ScheduleGroup]</c>.</param>
    /// <param name="maxParallel">The <c>MaxParallel</c> of that <c>[ScheduleGroup]</c>, where 0 means the processor count.</param>
    /// <param name="exclusive">The <c>Exclusive</c> of that <c>[ScheduleGroup]</c>.</param>
    /// <param name="runAfter">The groups in the <c>[RunAfter]</c> attributes of the class.</param>
    /// <param name="resources">The <c>[Resource]</c> keys of the class and the method.</param>
    /// <param name="leases">
    /// The pools the test leases from: each <c>[Lease&lt;T&gt;]</c> of the method, then each of the class that the
    /// method does not replace, then a lease of 1 for each parameter whose type has a <c>[Pool&lt;T&gt;]</c>.
    /// </param>
    public TestSchedule(
        string group = ScheduleGroupAttribute.DefaultName,
        int maxParallel = 0,
        bool exclusive = false,
        string[]? runAfter = null,
        string[]? resources = null,
        TestLease[]? leases = null)
    {
        Group = group;
        MaxParallel = maxParallel;
        Exclusive = exclusive;
        RunAfter = runAfter ?? [];
        Resources = resources ?? [];
        Leases = leases ?? [];
    }

    /// <summary>The schedule group.</summary>
    public string Group { get; }

    /// <summary>The group's <c>MaxParallel</c>, where 0 means the processor count.</summary>
    public int MaxParallel { get; }

    /// <summary>True when the group runs alone.</summary>
    public bool Exclusive { get; }

    /// <summary>The groups that must finish before this test's group starts.</summary>
    public IReadOnlyList<string> RunAfter { get; }

    /// <summary>The <c>[Resource]</c> keys, widest first.</summary>
    public IReadOnlyList<string> Resources { get; }

    /// <summary>The pools the test leases from.</summary>
    public IReadOnlyList<TestLease> Leases { get; }
}

/// <summary>How long one attempt of a test may run, and how many attempts it has.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestAttempts
{
    internal static readonly TestAttempts None = new();

    /// <summary>Creates the attempt settings. Generated code calls this.</summary>
    /// <param name="timeLimit">The milliseconds of the narrowest <c>[TimeLimit]</c>, or 0 for no limit.</param>
    /// <param name="timeLimitSource">Where that <c>[TimeLimit]</c> is, as the timeout's message names it.</param>
    /// <param name="retry">The count of the narrowest <c>[Retry]</c>, or 0 when a <c>[Repeat]</c> or neither applies.</param>
    /// <param name="retryDelay">The <c>Delay</c> of that <c>[Retry]</c> in milliseconds.</param>
    /// <param name="repeat">The count of the narrowest <c>[Repeat]</c>, or 0 when a <c>[Retry]</c> or neither applies.</param>
    public TestAttempts(int timeLimit = 0, string? timeLimitSource = null, int retry = 0, int retryDelay = 0, int repeat = 0)
    {
        TimeLimit = timeLimit;
        TimeLimitSource = timeLimitSource;
        Retry = retry;
        RetryDelay = retryDelay;
        Repeat = repeat;
    }

    /// <summary>The milliseconds of the narrowest <c>[TimeLimit]</c>, or 0 for no limit.</summary>
    public int TimeLimit { get; }

    /// <summary>Where the narrowest <c>[TimeLimit]</c> is, or null.</summary>
    public string? TimeLimitSource { get; }

    /// <summary>The count of the narrowest <c>[Retry]</c>.</summary>
    public int Retry { get; }

    /// <summary>The milliseconds that the narrowest <c>[Retry]</c> waits between attempts.</summary>
    public int RetryDelay { get; }

    /// <summary>The count of the narrowest <c>[Repeat]</c>.</summary>
    public int Repeat { get; }
}
