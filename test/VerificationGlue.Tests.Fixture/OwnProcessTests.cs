using VerificationGlue.Fluent;
using VerificationGlue.Tests;

[assembly: EnvironmentVariable("VG_FIXTURE_ENV_LEVEL", "assembly")]
[assembly: EnvironmentVariable("VG_FIXTURE_ENV_CLASS", "assembly")]
[assembly: EnvironmentVariable("VG_FIXTURE_ENV_ASSEMBLY", "assembly")]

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
        total.Should().Be(3);
    }

    [VerifyTest]
    public void Fails_a_check_in_the_runner()
    {
        var total = 2;
        total.Should().Be(3);
    }

    [VerifyTest]
    [OwnProcess]
    [Retry(1)]
    public void Fails_on_its_first_attempt(TestContext context)
    {
        Log.Write($"attempt {context.Attempt} of {context.MaxAttempts} ran in process {Environment.ProcessId}");
        context.Attempt.Should().Be(2);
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
        variable.Should().BeNull();
        field.Should().BeNull();
    }
}

/// <summary>
/// The class scope of the child process hangs while it is disposed, after the test passed. The time limit
/// is long enough that a loaded CI machine does not fail the test itself before the hang.
/// </summary>
[Explicit]
[OwnProcess]
[HangOnClassDisposing]
[LogChild]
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
[LogChild]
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

/// <summary>
/// Reads environment variables that <c>[EnvironmentVariable]</c> sets on the assembly, the class and the method.
/// OwnProcessSpecs runs the fixture with <c>VG_FIXTURE_ENV_UNSET</c> set.
/// </summary>
[Explicit]
[OwnProcess]
[EnvironmentVariable("VG_FIXTURE_ENV_LEVEL", "class")]
[EnvironmentVariable("VG_FIXTURE_ENV_CLASS", "class")]
public partial class OwnProcessEnvironmentTests
{
    [VerifyTest]
    [EnvironmentVariable("VG_FIXTURE_ENV_REGION", "eu-west")]
    public void Reads_a_variable_in_a_static_field()
    {
        Log.Write($"Reads_a_variable_in_a_static_field ran in process {Environment.ProcessId}: {EnvironmentRegion.Value ?? "unset"}");
        EnvironmentRegion.Value.Should().Be("eu-west");
    }

    [VerifyTest]
    [EnvironmentVariable("VG_FIXTURE_ENV_LEVEL", "method")]
    public void Reads_the_narrowest_value()
    {
        Log.Write($"Reads_the_narrowest_value read level {Read("VG_FIXTURE_ENV_LEVEL")}, class {Read("VG_FIXTURE_ENV_CLASS")}, assembly {Read("VG_FIXTURE_ENV_ASSEMBLY")}, runner {Read("VG_FIXTURE_ENV_UNSET")}");
        Read("VG_FIXTURE_ENV_LEVEL").Should().Be("method");
        Read("VG_FIXTURE_ENV_CLASS").Should().Be("class");
        Read("VG_FIXTURE_ENV_ASSEMBLY").Should().Be("assembly");
    }

    [VerifyTest]
    [EnvironmentVariable("VG_FIXTURE_ENV_UNSET", null)]
    public void Does_not_see_a_removed_variable()
    {
        Log.Write($"Does_not_see_a_removed_variable read {Read("VG_FIXTURE_ENV_UNSET")}");
        Environment.GetEnvironmentVariable("VG_FIXTURE_ENV_UNSET").Should().BeNull();
    }

    private static string Read(string name) => Environment.GetEnvironmentVariable(name) ?? "unset";
}

/// <summary>Reads <c>VG_FIXTURE_ENV_REGION</c> once, when the field is first read.</summary>
public static class EnvironmentRegion
{
    public static readonly string? Value = Environment.GetEnvironmentVariable("VG_FIXTURE_ENV_REGION");
}

/// <summary>
/// Tests whose child process runs inside <see cref="LogChildAttribute"/>, which logs in the runner's process
/// before and after each child and hands the child <c>VG_FIXTURE_MIDDLEWARE</c>.
/// </summary>
[Explicit]
[OwnProcess]
[LogChild]
public partial class OwnProcessMiddlewareTests
{
    [VerifyTest]
    public void Reads_a_value_from_its_middleware(TestContext context)
    {
        var value = Environment.GetEnvironmentVariable("VG_FIXTURE_MIDDLEWARE");
        Log.Write($"Reads_a_value_from_its_middleware ran in process {Environment.ProcessId}: {value ?? "unset"}");
        context.Output.WriteLine("written by the child");
        value.Should().NotBeNull();
    }

    [VerifyTest]
    public void Crashes_inside_its_middleware()
    {
        Log.Write($"Crashes_inside_its_middleware ran in process {Environment.ProcessId}");
        Environment.FailFast("The fixture ended its own process inside middleware.");
    }

    [VerifyTest]
    [Retry(1)]
    public void Fails_its_first_attempt_inside_middleware(TestContext context)
    {
        Log.Write($"Fails_its_first_attempt_inside_middleware attempt {context.Attempt} ran in process {Environment.ProcessId}");
        context.Attempt.Should().Be(2);
    }

    [VerifyTest]
    [ThrowBeforeChild]
    public void Never_starts_its_child() => Log.Write("Never_starts_its_child ran");

    [VerifyTest]
    [ThrowAfterChild]
    public void Passes_before_its_middleware_fails() => Log.Write("Passes_before_its_middleware_fails ran");

    [VerifyTest]
    [ReturnWithoutChild]
    public void Has_middleware_that_does_not_call_next() => Log.Write("Has_middleware_that_does_not_call_next ran");
}

/// <summary>
/// Logs in the runner's process before and after each child, also when the child crashes or the middleware
/// inside it throws. Writes a line to the test's output at each point, and sets <c>VG_FIXTURE_MIDDLEWARE</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class LogChildAttribute : Attribute, IOwnProcessMiddleware
{
    public async ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next)
    {
        Log.Write($"middleware setup for {context.DisplayName} attempt {context.Attempt} of {context.MaxAttempts} in process {Environment.ProcessId}");
        context.Environment["VG_FIXTURE_MIDDLEWARE"] = $"set by process {Environment.ProcessId}";
        context.Output.WriteLine("middleware wrote this before the child");
        try
        {
            await next();
        }
        finally
        {
            Log.Write($"middleware teardown for {context.DisplayName} attempt {context.Attempt} in process {Environment.ProcessId}");
            context.Output.WriteLine("middleware wrote this after the child");
        }
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class ThrowBeforeChildAttribute : Attribute, IOwnProcessMiddleware
{
    public ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next)
    {
        Log.Write($"ThrowBeforeChild ran in process {Environment.ProcessId}");
        throw new InvalidOperationException("The middleware failed before the child started.");
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class ThrowAfterChildAttribute : Attribute, IOwnProcessMiddleware
{
    public async ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next)
    {
        await next();
        throw new InvalidOperationException("The middleware failed after the child exited.");
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class ReturnWithoutChildAttribute : Attribute, IOwnProcessMiddleware
{
    public ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next) => default;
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
