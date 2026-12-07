using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>
/// Tests for the time limit cases in LifecycleSpecs. They are explicit, because most of them time out on
/// purpose, so a run with no filter leaves them out.
/// </summary>
[Explicit]
public partial class TimeLimitTests
{
    [VerifyTest]
    [TimeLimit(300)]
    public async Task Is_cancelled_at_its_limit(TestContext context, CancellationToken token)
    {
        Log.Write($"limit {context.TimeLimit?.TotalMilliseconds} ms, same token {token == context.CancellationToken}");
        using var cancelled = token.Register(() => Log.Write("token cancelled"));
        await Task.Delay(Timeout.Infinite, token);
    }

    [VerifyTest]
    [TimeLimit(300)]
    public void Blocks_past_its_limit()
    {
        Thread.Sleep(3_000);
        Log.Write("blocked test woke");
        throw new InvalidOperationException("The blocked test threw after its result was published.");
    }

    [VerifyTest]
    [TimeLimit(300)]
    public void Never_stops() => Thread.Sleep(Timeout.Infinite);

    [VerifyTest]
    [TimeLimit(5_000)]
    public async Task Finishes_within_its_limit()
    {
        await Task.Delay(50);
        Log.Write("finished within its limit");
    }

    [VerifyTest]
    public async Task Runs_after_the_others_time_out()
    {
        await Task.Delay(1_000);
        Log.Write("next test ran");
    }
}

[Explicit]
[TimeLimit(300)]
public partial class TimeLimitClassTests
{
    [VerifyTest]
    public Task Uses_the_class_limit(CancellationToken token) => Task.Delay(Timeout.Infinite, token);

    [VerifyTest]
    [TimeLimit(0)]
    public async Task Turns_off_the_class_limit(TestContext context)
    {
        await Task.Delay(600);
        Log.Write($"no limit {context.TimeLimit is null}");
    }
}

/// <summary>Times out with a failure injected at each cleanup step, after a check that failed before the limit.</summary>
[Explicit]
[Container<ThrowingDisposeBootstrap>]
[LogAndThrowOnDisposing]
[Use<TimeoutMiddleware>]
public sealed partial class TimeLimitCleanupTests : IDisposable
{
    [VerifyTest]
    [TimeLimit(300)]
    public async Task Fails_at_its_limit_and_cleans_up(OrderService service, CancellationToken token)
    {
        var total = 2;
        CheckEquivalent(total, 3);
        Log.Write("cleanup test waits");
        await Task.Delay(Timeout.Infinite, token);
    }

    public void Dispose()
    {
        Log.Write("test class disposed");
        throw new InvalidOperationException("The test instance failed to dispose.");
    }
}

/// <summary>Times out, and its instance's disposal never ends, so the runner goes on to the next cleanup step.</summary>
[Explicit]
[Container<FixtureBootstrap>]
[LogScopes]
public sealed partial class TimeLimitHangingCleanupTests : IAsyncDisposable
{
    [VerifyTest]
    [TimeLimit(300)]
    public Task Hangs_in_its_cleanup(OrderService service, CancellationToken token) => Task.Delay(Timeout.Infinite, token);

    public async ValueTask DisposeAsync()
    {
        Log.Write("test class disposal hangs");
        await Task.Delay(Timeout.Infinite);
    }
}

/// <summary>Times out while its test container is built, so setup ends and the test scope is still disposed.</summary>
[Explicit]
[Container<WaitingBuildBootstrap>]
[LogScopes]
public partial class TimeLimitSetupTests
{
    [VerifyTest]
    [TimeLimit(300)]
    public void Times_out_in_its_setup(OrderService service) => Log.Write("Times_out_in_its_setup ran");
}

/// <summary>Builds a test container only once its token is cancelled.</summary>
public sealed class WaitingBuildBootstrap : ITestContainerBootstrap
{
    public static async ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
    {
        Log.Write("container build waits");
        await Task.Delay(Timeout.Infinite, context.CancellationToken);
        return new FixtureContainer(context.Uid, null, context.Overrides);
    }
}

/// <summary>Logs the test scope's lifecycle, and fails when the test scope is disposing.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class LogAndThrowOnDisposingAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        Log.Write($"{scope.Kind} scope created: {scope.Uid}");
        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope)
    {
        if (scope.Kind != TestScopeKind.Test)
        {
            return default;
        }

        Log.Write($"{scope.Kind} scope disposing: {scope.Uid}");
        throw new InvalidOperationException("The listener failed on disposing.");
    }
}

/// <summary>Logs what passes through it, and fails on leaving.</summary>
public sealed class TimeoutMiddleware : ITestMiddleware
{
    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        Log.Write("middleware entered");
        try
        {
            await next();
        }
        catch (Exception failure)
        {
            Log.Write("middleware saw " + failure.GetType().Name);
            throw;
        }
        finally
        {
            Log.Write("middleware left");
            Fail();
        }
    }

    private static void Fail() => throw new InvalidOperationException("The middleware failed on leaving.");
}
