using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

[Container<FixtureBootstrap>]
public partial class TestContainerTests
{
    [VerifyTest]
    public void Mock_reaches_the_test_scoped_service([Mock] IClock clock, OrderService service, Database database)
    {
        Log.Write($"Mock_reaches_the_test_scoped_service used database {database.Id}");
        clock.Now.Returns(new DateTime(2026, 11, 17));
        service.Clock.Should().BeSameAs(clock);
        service.Clock.Now.Year.Should().Be(2026);
    }

    [VerifyTest]
    public void Service_without_a_mock_gets_the_registered_clock(OrderService service, Database database)
    {
        Log.Write($"Service_without_a_mock_gets_the_registered_clock used database {database.Id}");
        service.Clock.Should().BeOfType<SystemClock>();
    }
}

[Container<FixtureBootstrap>(Scope = ContainerScope.Class)]
[LogScopes]
public partial class ClassContainerTests
{
    [VerifyTest]
    public void Mock_reaches_the_class_scoped_service([Mock] IClock clock, OrderService service, Database database)
    {
        Log.Write($"Mock_reaches_the_class_scoped_service used database {database.Id}");
        service.Clock.Should().BeSameAs(clock);
    }

    [VerifyTest]
    public void Next_test_shares_the_class_database(OrderService service, Database database)
    {
        Log.Write($"Next_test_shares_the_class_database used database {database.Id}");
        service.Clock.Should().BeOfType<SystemClock>();
    }
}

[Container<FixtureBootstrap>(Scope = ContainerScope.Assembly)]
public partial class AssemblyContainerTests
{
    [VerifyTest]
    public void Mock_reaches_the_assembly_scoped_service([Mock] IClock clock, OrderService service, Database database)
    {
        Log.Write($"Mock_reaches_the_assembly_scoped_service used database {database.Id}");
        service.Clock.Should().BeSameAs(clock);
    }
}

[Container<FixtureBootstrap>(Scope = ContainerScope.Assembly)]
public partial class OtherAssemblyContainerTests
{
    [VerifyTest]
    public void Other_class_shares_the_assembly_database(OrderService service, Database database)
    {
        Log.Write($"Other_class_shares_the_assembly_database used database {database.Id}");
        service.Clock.Should().BeOfType<SystemClock>();
    }
}

[Container<FixtureBootstrap>]
[FixedClock]
public partial class ListenerOverrideTests
{
    [VerifyTest]
    public void Listener_override_reaches_the_service(OrderService service) => service.Clock.Should().BeOfType<FixedClock>();
}

[Container<PlainBootstrap>(Scope = ContainerScope.Class)]
[FixedClock]
public partial class SharedContainerWithoutChildOverridesTests
{
    [VerifyTest]
    public void Fails_before_the_test_runs(OrderService service) => Log.Write("Fails_before_the_test_runs ran");
}

[Provide("class")]
public partial class ParameterTests
{
    [VerifyTest]
    [Provide("method")]
    public void Narrowest_provider_wins(string fromMethod, [Provide("parameter")] string fromParameter, int count = 7)
    {
        fromMethod.Should().Be("method");
        fromParameter.Should().Be("parameter");
        count.Should().Be(7);
    }

    [VerifyTest]
    public void Class_provider_supplies_the_parameter(string fromClass) => fromClass.Should().Be("class");
}

/// <summary>The runner creates this class, with constructor arguments from the container and a mock.</summary>
[Container<FixtureBootstrap>]
public sealed partial class RunnerOwnedTests([Mock] IClock clock, OrderService service) : IDisposable
{
    [VerifyTest]
    public void Constructor_gets_the_mock_and_the_service([Mock] IClock sameClock)
    {
        service.Clock.Should().BeSameAs(clock);
        sameClock.Should().BeSameAs(clock);
    }

    public void Dispose() => Log.Write("runner-owned instance disposed");
}

/// <summary>The container creates this class, so the container disposes it and the runner does not.</summary>
[Container<FixtureBootstrap>]
public sealed partial class ContainerOwnedTests(Database database) : IDisposable
{
    [VerifyTest]
    public void Is_created_by_the_container() => database.Id.Should().BePositive();

    public void Dispose() => Log.Write("container-owned instance disposed");
}

/// <summary>
/// The runner awaits the setup after it creates the class and before the test runs. When
/// <c>VG_FIXTURE_HANG</c> is set, the setup waits on the test's token until the run is cancelled.
/// </summary>
[Container<FixtureBootstrap>]
[Use<LogMiddleware>]
public sealed partial class AsyncSetupTests : IAsyncInitializer, IAsyncDisposable
{
    private readonly CancellationToken _token;
    private bool _initialized;

    public AsyncSetupTests(CancellationToken token)
    {
        _token = token;
        Log.Write("async setup class created");
    }

    public async ValueTask InitializeAsync()
    {
        await Task.Yield();
        if (Environment.GetEnvironmentVariable("VG_FIXTURE_HANG") is not null)
        {
            Log.Write("async setup waits on its token");
            await Task.Delay(Timeout.Infinite, _token);
        }

        _initialized = true;
        Log.Write("async setup ran");
    }

    [VerifyTest]
    public void Runs_after_its_async_setup(OrderService service)
    {
        Log.Write("Runs_after_its_async_setup ran");
        _initialized.Should().BeTrue();
    }

    public ValueTask DisposeAsync()
    {
        Log.Write("async setup class disposed");
        return default;
    }
}

/// <summary>A setup that throws fails the test, and every cleanup step still runs.</summary>
[Container<FixtureBootstrap>]
[Use<LogMiddleware>]
[LogScopes]
public sealed partial class FailingSetupTests : IAsyncInitializer, IDisposable
{
    public async ValueTask InitializeAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("The async setup failed.");
    }

    [VerifyTest]
    public void Fails_in_its_async_setup(OrderService service) => Log.Write("Fails_in_its_async_setup ran");

    public void Dispose() => Log.Write("failed setup instance disposed");
}

[Container<FixtureBootstrap>]
[Use<LogMiddleware>]
public partial class OutputTests
{
    [VerifyTest]
    public void Writes_its_output_in_order(ITestOutput output, OrderService service) => output.WriteLine("the test ran");
}

[Container<FixtureBootstrap>]
[MiddlewareAndListener]
public partial class AttributeMiddlewareTests
{
    [VerifyTest]
    public void Runs_inside_an_attribute_that_is_middleware(ITestOutput output, OrderService service) => output.WriteLine("the test ran");

    [VerifyTest]
    public void Tells_the_disposing_listener_that_a_check_failed(ITestOutput output, OrderService service)
    {
        output.WriteLine("the test ran");
        1.Should().Be(2);
    }

    [VerifyTest]
    public void Tells_the_disposing_listener_that_a_skipped_test_did_not_fail(OrderService service) => Skip.Test("skipped on purpose");
}

public partial class CheckTests
{
    [VerifyTest]
    public void Reports_every_failed_check()
    {
        using var scope = VerifyScope.Begin();
        var total = 2;
        total.Should().Be(3);
        total.Should().BeGreaterThan(5);
    }

    [VerifyTest]
    public void Throws_after_a_failure_in_its_own_scope()
    {
        using var scope = VerifyScope.Begin();
        1.Should().Be(2);
        throw new InvalidOperationException("The test threw after a failed check in its own scope.");
    }

    [VerifyTest]
    public void Starts_with_no_failed_checks() => VerifyScope.Current!.Failures.Should().BeEmpty();
}

[Container<ThrowingDisposeBootstrap>]
[Use<ThrowOnLeaveMiddleware>]
public sealed partial class MultipleFailuresTests : IDisposable
{
    [VerifyTest]
    public void Keeps_every_failure(OrderService service)
    {
        var total = 2;
        CheckEquivalent(total, 3);
        throw new InvalidOperationException("The test threw after a failed check.");
    }

    public void Dispose() => throw new InvalidOperationException("The test instance failed to dispose.");
}

[Container<ThrowingDisposeBootstrap>(Scope = ContainerScope.Class)]
public partial class FailingClassDisposalTests
{
    [VerifyTest]
    public void Passes_before_its_class_container_fails_to_dispose(OrderService service) => service.Clock.Should().BeOfType<SystemClock>();
}

[ThrowingClass]
public partial class BrokenClassTests
{
    [VerifyTest]
    public void Broken_class_first()
    {
    }

    [VerifyTest]
    public void Broken_class_second()
    {
    }
}

[Container<HangingChildBootstrap>(Scope = ContainerScope.Class)]
[LogScopes]
public partial class CancelledSetupTests
{
    [VerifyTest]
    public void Is_cancelled_while_its_container_is_created(OrderService service) => Log.Write("Is_cancelled_while_its_container_is_created ran");
}

[Container<FixtureBootstrap>]
public partial class RetryTests
{
    private static int s_runs;

    /// <summary>When <c>VG_FIXTURE_RETRY</c> is set, fails on the first attempt and passes on the next.</summary>
    [VerifyTest]
    public void Passes_on_the_second_attempt(Database database)
    {
        s_runs++;
        var attempt = Log.Lines.Count(line => line.StartsWith("retry attempt", StringComparison.Ordinal)) + 1;
        Log.Write($"retry attempt {attempt}: runs in this process {s_runs}, database {database.Id}");
        s_runs.Should().Be(1);
        (Environment.GetEnvironmentVariable("VG_FIXTURE_RETRY") is null || attempt > 1).Should().BeTrue();
    }
}
