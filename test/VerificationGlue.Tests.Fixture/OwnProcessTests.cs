using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>
/// Tests with <c>[OwnProcess]</c> for OwnProcessSpecs. They are explicit, because some crash or hang on
/// purpose, so a run with no filter leaves them out. Each logs its process ID, so the specs can tell
/// which process ran it.
/// </summary>
[Explicit]
[ScheduleGroup("own-process")]
public partial class OwnProcessTests
{
    /// <summary>The field that <see cref="Sets_the_region"/> changes and <see cref="OwnProcessAfterTests"/> reads.</summary>
    public static string? Region { get; set; }

    [VerifyTest]
    [OwnProcess]
    public void Sets_the_region(TestContext context)
    {
        Environment.SetEnvironmentVariable("VG_FIXTURE_REGION", "eu-west");
        Region = "eu-west";
        Log.Write($"Sets_the_region ran in process {Environment.ProcessId}");
        Console.WriteLine("region set to eu-west");
        Console.Error.WriteLine("written to standard error");
        context.Output.WriteLine("written through the test output");
    }

    [VerifyTest]
    [OwnProcess]
    public void Fails_fast()
    {
        Log.Write($"Fails_fast ran in process {Environment.ProcessId}");
        Console.WriteLine("written before the crash");
        Environment.FailFast("The fixture ended its own process.");
    }

    [VerifyTest]
    [OwnProcess]
    public void Fails_a_check_in_its_own_process()
    {
        var total = 2;
        Verify(total == 3);
    }

    [VerifyTest]
    public void Fails_a_check_in_the_runner()
    {
        var total = 2;
        Verify(total == 3);
    }

    [VerifyTest]
    [OwnProcess]
    [Retry(1)]
    public void Fails_on_its_first_attempt(TestContext context)
    {
        Log.Write($"attempt {context.Attempt} of {context.MaxAttempts} ran in process {Environment.ProcessId}");
        Verify(context.Attempt == 2);
    }

    [VerifyTest]
    [OwnProcess]
    public void Leaves_a_foreground_thread()
    {
        Log.Write($"Leaves_a_foreground_thread ran in process {Environment.ProcessId}");
        new Thread(() => Thread.Sleep(Timeout.Infinite)) { IsBackground = false }.Start();
    }

    [VerifyTest]
    [OwnProcess]
    [Skip("Skipped before a child process starts.")]
    public void Is_skipped_in_the_runner() => Log.Write("Is_skipped_in_the_runner ran");

    [VerifyTest]
    [OwnProcess]
    [RowSource(nameof(Regions))]
    public void Runs_each_row_in_its_own_process(string region) => Log.Write($"row {region} ran in process {Environment.ProcessId}");

    [VerifyTest]
    [OwnProcess]
    [RowSource(nameof(ProcessRows))]
    public void Gets_a_row_that_a_new_process_does_not_return(int process) => Log.Write($"row of process {process} ran");

    /// <summary>Logs each read when <c>VG_FIXTURE_PROCESS_ROWS</c> is set, because the lifecycle specs compare the whole log.</summary>
    public static IEnumerable<string> Regions()
    {
        if (Environment.GetEnvironmentVariable("VG_FIXTURE_PROCESS_ROWS") is not null)
        {
            Log.Write($"regions read in process {Environment.ProcessId}");
        }

        return ["us", "eu"];
    }

    /// <summary>The ID of the reading process when <c>VG_FIXTURE_PROCESS_ROWS</c> is set, so each process reads another row, or else 0.</summary>
    public static IEnumerable<int> ProcessRows() =>
        [Environment.GetEnvironmentVariable("VG_FIXTURE_PROCESS_ROWS") is null ? 0 : Environment.ProcessId];
}

/// <summary>
/// Runs after <see cref="OwnProcessTests"/> in the runner's process, and reads the state those tests changed.
/// Its own group keeps the <c>[RunAfter]</c> from linking every class of the default group into one partition unit.
/// </summary>
[Explicit]
[ScheduleGroup("own-process-after")]
[RunAfter("own-process")]
public partial class OwnProcessAfterTests
{
    [VerifyTest]
    public void Sees_neither_change()
    {
        var variable = Environment.GetEnvironmentVariable("VG_FIXTURE_REGION");
        var field = OwnProcessTests.Region;
        Log.Write($"Sees_neither_change ran in process {Environment.ProcessId}: variable {variable ?? "unset"}, field {field ?? "unset"}");
        Verify(variable == null);
        Verify(field == null);
    }
}

/// <summary>
/// The class scope of the child process hangs while it is disposed, after the test passed. The time limit
/// is long enough that a loaded CI machine does not fail the test itself before the hang.
/// </summary>
[Explicit]
[OwnProcess]
[HangOnClassDisposing]
public partial class OwnProcessDeadlineTests
{
    [VerifyTest]
    [TimeLimit(2000)]
    public void Hangs_after_its_result() => Log.Write($"Hangs_after_its_result ran in process {Environment.ProcessId}");
}

/// <summary>The class scope of the child process fails to dispose, after the test passed.</summary>
[Explicit]
[OwnProcess]
[ThrowOnClassDisposing]
public partial class OwnProcessScopeTests
{
    [VerifyTest]
    public void Passes_before_its_class_scope_fails() => Log.Write("Passes_before_its_class_scope_fails ran");
}

/// <summary>Waits in a child process until the run is cancelled, and logs each scope the child disposes.</summary>
[Explicit]
[OwnProcess]
[LogScopes]
public partial class OwnProcessCancelTests
{
    [VerifyTest]
    public async Task Waits_in_its_own_process_for_the_run_to_be_cancelled(CancellationToken token)
    {
        Log.Write($"child waits in process {Environment.ProcessId}");
        try
        {
            await Task.Delay(Timeout.Infinite, token);
        }
        finally
        {
            Log.Write($"child token cancelled: {token.IsCancellationRequested}");
        }
    }
}

[AttributeUsage(AttributeTargets.Class)]
public sealed class HangOnClassDisposingAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope) => default;

    public ValueTask OnDisposingAsync(TestScope scope) =>
        scope.Kind == TestScopeKind.Class ? new ValueTask(Task.Delay(Timeout.Infinite)) : default;
}

[AttributeUsage(AttributeTargets.Class)]
public sealed class ThrowOnClassDisposingAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope) => default;

    public ValueTask OnDisposingAsync(TestScope scope) =>
        scope.Kind == TestScopeKind.Class ? throw new InvalidOperationException("The class scope failed to dispose.") : default;
}
