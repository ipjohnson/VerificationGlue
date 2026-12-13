using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>Tests with <c>[Skip]</c>, <c>[SkipWhen&lt;T&gt;]</c> and <c>[RunWhen&lt;T&gt;]</c> on the method, and tests that skip with a condition type in their body.</summary>
public partial class SkipWhenTests
{
    [VerifyTest]
    [SkipWhen<AlwaysSkips>("Attribute: the sandbox is offline.")]
    public void Skips_with_the_attribute_reason() => Log.Write("Skips_with_the_attribute_reason ran");

    [VerifyTest]
    [SkipWhen<DescribedCondition>]
    public void Skips_with_the_condition_description() => Log.Write("Skips_with_the_condition_description ran");

    [VerifyTest]
    [SkipWhen<AlwaysSkips>]
    public void Skips_with_a_sentence_that_names_the_condition() => Log.Write("Skips_with_a_sentence_that_names_the_condition ran");

    [VerifyTest]
    [SkipWhen<Not<NeverSkips>>]
    public void Skips_when_a_negated_condition_is_false() => Log.Write("Skips_when_a_negated_condition_is_false ran");

    [VerifyTest]
    [SkipWhen<Not<DescribedNever>>("Negated: the service is missing.")]
    public void Skips_with_the_reason_of_a_negated_condition() => Log.Write("Skips_with_the_reason_of_a_negated_condition ran");

    [VerifyTest]
    [SkipWhen<Not<AlwaysSkips>>]
    public void Runs_when_a_negated_condition_is_true() => Log.Write("Runs_when_a_negated_condition_is_true ran");

    [VerifyTest]
    [SkipWhen<NeverSkips>]
    public void Runs_when_the_attribute_condition_is_false() => Log.Write("Runs_when_the_attribute_condition_is_false ran");

    [VerifyTest]
    [RunWhen<NeverSkips>]
    public void Skips_when_a_run_when_condition_is_false() => Log.Write("Skips_when_a_run_when_condition_is_false ran");

    [VerifyTest]
    [RunWhen<DescribedNever>("RunWhen: the service is missing.")]
    public void Skips_with_the_reason_of_a_run_when_condition() => Log.Write("Skips_with_the_reason_of_a_run_when_condition ran");

    [VerifyTest]
    [RunWhen<AlwaysSkips>]
    [SkipWhen<NeverSkips>]
    public void Runs_when_each_run_when_holds_and_no_skip_when_does() => Log.Write("Runs_when_each_run_when_holds_and_no_skip_when_does ran");

    [VerifyTest]
    [Skip("Skip: the feature is turned off.")]
    public void Skips_with_the_skip_attribute() => Log.Write("Skips_with_the_skip_attribute ran");

    [VerifyTest]
    [SkipAlways]
    public void Skips_with_a_derived_attribute() => Log.Write("Skips_with_a_derived_attribute ran");

    [VerifyTest]
    [SkipWhen<AsyncCondition>]
    public void Skips_with_an_async_condition() => Log.Write("Skips_with_an_async_condition ran");

    [VerifyTest]
    [SkipWhen<ContextCondition>("Context: asked last.")]
    [SkipWhen<LoggedFalse>]
    [SkipWhen<AlwaysSkips>("None: asked first.")]
    public void Asks_the_cheapest_condition_first() => Log.Write("Asks_the_cheapest_condition_first ran");

    [VerifyTest]
    [SkipWhen<ThrowingCondition>]
    public void Fails_when_the_condition_throws() => Log.Write("Fails_when_the_condition_throws ran");

    [VerifyTest]
    [SkipWhen<AlwaysSkips>("Rows: every row skips.")]
    [Row(1)]
    [Row(2)]
    public void Skips_every_row(int qty) => Log.Write($"Skips_every_row({qty}) ran");

    [VerifyTest]
    [SkipWhen<FixtureSkipSet>]
    public void Skips_when_the_variable_is_set() => Log.Write("Skips_when_the_variable_is_set ran");

    [VerifyTest]
    [SkipWhen<Not<FixtureSkipSet>>]
    public void Skips_unless_the_variable_is_set() => Log.Write("Skips_unless_the_variable_is_set ran");

    [VerifyTest]
    [SkipWhen<FixtureModeIsFast>]
    public void Skips_when_the_variable_has_the_value() => Log.Write("Skips_when_the_variable_has_the_value ran");

    [VerifyTest]
    public void Skips_with_skip_when_of_a_condition()
    {
        Skip.When<SandboxOffline>();
        Log.Write("Skips_with_skip_when_of_a_condition ran");
    }

    [VerifyTest]
    public void Skips_with_skip_unless_of_a_condition()
    {
        Skip.Unless<SandboxNeverOffline>();
        Log.Write("Skips_with_skip_unless_of_a_condition ran");
    }

    [VerifyTest]
    public async Task Skips_with_skip_when_async_of_a_condition()
    {
        await Skip.WhenAsync<AsyncCondition>("Body: the async condition skipped the test.");
        Log.Write("Skips_with_skip_when_async_of_a_condition ran");
    }

    [VerifyTest]
    public async Task Skips_with_skip_unless_async_of_a_condition()
    {
        await Skip.UnlessAsync<AsyncNever>();
        Log.Write("Skips_with_skip_unless_async_of_a_condition ran");
    }

    [VerifyTest]
    public void Runs_past_skip_when_and_skip_unless_of_conditions_that_let_it_run()
    {
        Skip.When<SandboxNeverOffline>();
        Skip.Unless<SandboxOffline>();
        Skip.When<FixtureSkipSet>();
        Log.Write("Runs_past_skip_when_and_skip_unless_of_conditions_that_let_it_run ran");
    }

    [VerifyTest]
    public void Skip_when_of_a_condition_throws_outside_a_test()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Skip.When<SandboxOffline>();
            }
            catch (Exception thrown)
            {
                failure = thrown;
            }
        });

        // UnsafeStart does not flow the test's ExecutionContext, so the thread has no TestContext.Current.
        thread.UnsafeStart();
        thread.Join();

        failure.Should().BeAssignableTo<InvalidOperationException>()
            .Which.Message.Should().StartWith("Skip.When<T> reads TestContext.Current, and no test is running on this flow.");
    }
}

/// <summary>Each shipped condition in an attribute, negated and in <c>[RunWhen&lt;T&gt;]</c>, and one in a test body.</summary>
public partial class ShippedConditionTests
{
    [VerifyTest]
    [SkipWhen<OnWindows>]
    public void Skips_on_windows() => Log.Write("Skips_on_windows ran");

    [VerifyTest]
    [SkipWhen<Not<OnWindows>>]
    public void Runs_only_on_windows() => Log.Write("Runs_only_on_windows ran");

    [VerifyTest]
    [SkipWhen<OnLinux>]
    public void Skips_on_linux() => Log.Write("Skips_on_linux ran");

    [VerifyTest]
    [SkipWhen<Not<OnLinux>>]
    public void Runs_only_on_linux() => Log.Write("Runs_only_on_linux ran");

    [VerifyTest]
    [SkipWhen<OnMacOS>]
    public void Skips_on_macos() => Log.Write("Skips_on_macos ran");

    [VerifyTest]
    [SkipWhen<Not<OnMacOS>>]
    public void Runs_only_on_macos() => Log.Write("Runs_only_on_macos ran");

    [VerifyTest]
    [RunWhen<OnWindows>]
    public void Runs_when_on_windows() => Log.Write("Runs_when_on_windows ran");

    [VerifyTest]
    [RunWhen<OnLinux>]
    public void Runs_when_on_linux() => Log.Write("Runs_when_on_linux ran");

    [VerifyTest]
    [RunWhen<OnMacOS>]
    public void Runs_when_on_macos() => Log.Write("Runs_when_on_macos ran");

    [VerifyTest]
    [SkipWhen<NativeAot>]
    public void Skips_under_native_aot() => Log.Write("Skips_under_native_aot ran");

    [VerifyTest]
    [SkipWhen<Not<NativeAot>>]
    public void Runs_only_under_native_aot() => Log.Write("Runs_only_under_native_aot ran");

    [VerifyTest]
    public void Skips_in_its_body_unless_under_native_aot()
    {
        Skip.Unless<NativeAot>();
        Log.Write("Skips_in_its_body_unless_under_native_aot ran");
    }
}

/// <summary>A class attribute skips every test of the class, and is asked before the method's.</summary>
[SkipWhen<AlwaysSkips>("Class: asked before the method.")]
public partial class SkipWhenClassTests
{
    [VerifyTest]
    public void Class_condition_skips_first() => Log.Write("Class_condition_skips_first ran");

    [VerifyTest]
    [SkipWhen<AlwaysSkips>("Method: asked after the class.")]
    public void Class_condition_skips_second() => Log.Write("Class_condition_skips_second ran");
}

[Skip("Class: skipped by [Skip].")]
public partial class SkipAttributeClassTests
{
    [VerifyTest]
    public void Class_skip_attribute_skips() => Log.Write("Class_skip_attribute_skips ran");
}

/// <summary>
/// Every test of the class skips with a condition that takes nothing, so the runner creates no scope and
/// builds no class container.
/// </summary>
[LogScopes]
[Container<FixtureBootstrap>(Scope = ContainerScope.Class)]
[SkipWhen<AlwaysSkips>("Nothing: no scope is created.")]
public partial class NothingConditionTests
{
    public NothingConditionTests() => Log.Write("NothingConditionTests created");

    [VerifyTest]
    public void Creates_no_scope_first(OrderService service) => Log.Write("Creates_no_scope_first ran");

    [VerifyTest]
    public void Creates_no_scope_second(OrderService service) => Log.Write("Creates_no_scope_second ran");
}

/// <summary>A condition that takes <see cref="TestContext"/> is asked in the test's scope, before its container and its class.</summary>
[LogScopes]
public partial class ContextConditionTests
{
    public ContextConditionTests() => Log.Write("ContextConditionTests created");

    [VerifyTest]
    [Container<FixtureBootstrap>]
    [SkipWhen<ContextCondition>("Context: no container is built.")]
    public void Builds_no_container(OrderService service) => Log.Write("Builds_no_container ran");
}

/// <summary>
/// Conditions that take a service from the test's container. The runner asks them after it builds the
/// container, before it creates the class. No test here takes a service itself, except the one that runs.
/// </summary>
[LogScopes]
[Container<FixtureBootstrap>]
public partial class ServiceConditionTests
{
    public ServiceConditionTests() => Log.Write("ServiceConditionTests created");

    [VerifyTest]
    [SkipWhen<ClockInConstructor>]
    public void Skips_with_a_service_in_the_constructor() => Log.Write("Skips_with_a_service_in_the_constructor ran");

    [VerifyTest]
    [SkipWhen<ServiceInSkip>]
    public void Skips_with_a_service_in_the_method() => Log.Write("Skips_with_a_service_in_the_method ran");

    [VerifyTest]
    [SkipWhen<AsyncServiceCondition>]
    public void Skips_with_an_async_service_condition() => Log.Write("Skips_with_an_async_service_condition ran");

    [VerifyTest]
    [SkipWhen<Not<ClockIsFixed>>]
    public void Skips_when_a_negated_service_condition_is_false() => Log.Write("Skips_when_a_negated_service_condition_is_false ran");

    [VerifyTest]
    [SkipWhen<MixedCondition>]
    public void Skips_with_built_in_values_and_services() => Log.Write("Skips_with_built_in_values_and_services ran");

    [VerifyTest]
    [SkipWhen<ClockIsFixed>]
    public void Runs_when_the_service_condition_is_false(OrderService service) =>
        Log.Write($"Runs_when_the_service_condition_is_false ran with {service.Clock.GetType().Name}");

    [VerifyTest]
    [SkipWhen<NeedsUnregisteredService>]
    public void Fails_when_the_container_lacks_the_service() => Log.Write("Fails_when_the_container_lacks_the_service ran");

    [VerifyTest]
    [SkipWhen<DisposableServiceCondition>]
    public void Disposes_the_condition_after_asking_it() => Log.Write("Disposes_the_condition_after_asking_it ran");

    [VerifyTest]
    [SkipWhen<FailingDisposeCondition>]
    public void Fails_when_the_condition_fails_to_dispose() => Log.Write("Fails_when_the_condition_fails_to_dispose ran");

    [VerifyTest]
    [SkipWhen<ClockInConstructor>("Services: not asked.")]
    [SkipWhen<ContextCondition>("Context: asked before the services.")]
    public void Asks_the_service_condition_last() => Log.Write("Asks_the_service_condition_last ran");
}

/// <summary>A class attribute whose condition takes a service from the child of a class container.</summary>
[LogScopes]
[Container<FixtureBootstrap>(Scope = ContainerScope.Class)]
[SkipWhen<SharedDatabaseCondition>]
public partial class ClassServiceConditionTests
{
    [VerifyTest]
    public void Shared_condition_first() => Log.Write("Shared_condition_first ran");

    [VerifyTest]
    public void Shared_condition_second() => Log.Write("Shared_condition_second ran");
}

public sealed class ClockInConstructor(IClock clock)
{
    public bool Skip
    {
        get
        {
            Log.Write($"ClockInConstructor asked with {clock.GetType().Name}");
            return true;
        }
    }

    public string Description => $"Constructor: the clock is {clock.GetType().Name}.";
}

public sealed class ServiceInSkip
{
    public static bool Skip(OrderService service) => service.Clock is SystemClock;

    public static string Description(OrderService service) => $"Method: the order service has a {service.Clock.GetType().Name}.";
}

public sealed class AsyncServiceCondition(OrderService service) : IAsyncSkipCondition
{
    public async ValueTask<bool> SkipAsync(TestContext context)
    {
        await Task.Yield();
        return context.Services?.GetService(typeof(OrderService)) is not null && service.Clock is not null;
    }

    public string Description(TestContext context) => $"Async: {context.DisplayName} has its container.";
}

public sealed class ClockIsFixed(IClock clock)
{
    public bool Skip => clock is FixedClock;
}

public sealed class MixedCondition(TestContext context, IClock clock)
{
    public bool Skip(CancellationToken cancellationToken, OrderService service) =>
        !cancellationToken.IsCancellationRequested && service.Clock.GetType() == clock.GetType();

    public string Description(ITestOutput output)
    {
        output.WriteLine("MixedCondition described");
        return $"Mixed: {context.DisplayName} took built-in values and services.";
    }
}

public interface IUnregistered;

public sealed class NeedsUnregisteredService(IUnregistered unregistered)
{
    public bool Skip => unregistered is not null;
}

public sealed class DisposableServiceCondition(IClock clock) : IDisposable
{
    public bool Skip
    {
        get
        {
            Log.Write("DisposableServiceCondition asked");
            return clock is not null;
        }
    }

    public string Description => "Disposal: the condition is disposed after it is asked.";

    public void Dispose() => Log.Write("DisposableServiceCondition disposed");
}

public sealed class FailingDisposeCondition(IClock clock) : IAsyncDisposable
{
    public bool Skip => clock is not null;

    public ValueTask DisposeAsync() => throw new InvalidOperationException("The condition failed to dispose.");
}

public sealed class SharedDatabaseCondition(Database database, TestContext context)
{
    public bool Skip
    {
        get
        {
            Log.Write($"SharedDatabaseCondition asked for {context.DisplayName} with database {database.Id}");
            return true;
        }
    }

    public string Description => "Class: the class container's database is up.";
}

public sealed class AlwaysSkips
{
    public static bool Skip => true;
}

public abstract class NeverSkips
{
    public static bool Skip() => false;
}

public sealed class DescribedCondition
{
    public bool Skip => true;

    public string Description => "Described: the sandbox is down.";
}

public sealed class DescribedNever
{
    public static bool Skip => false;

    public static string Description() => "Not used, because the condition is negated.";
}

public sealed class ContextCondition
{
    public static bool Skip(TestContext context, CancellationToken cancellationToken)
    {
        Log.Write($"ContextCondition asked for {context.DisplayName}");
        return !cancellationToken.IsCancellationRequested;
    }
}

public sealed class LoggedFalse
{
    public static bool Skip
    {
        get
        {
            Log.Write("LoggedFalse asked");
            return false;
        }
    }
}

public sealed class ThrowingCondition
{
    public static bool Skip => throw new InvalidOperationException("The condition failed.");
}

public sealed class AsyncCondition : IAsyncSkipCondition
{
    public async ValueTask<bool> SkipAsync(TestContext context)
    {
        await Task.Yield();
        return true;
    }
}

public sealed class AsyncNever : IAsyncSkipCondition
{
    public ValueTask<bool> SkipAsync(TestContext context) => new(false);
}

public sealed class SandboxOffline : ISkipCondition
{
    public string Description(TestContext context) => $"Body: {context.DisplayName} needs the sandbox.";
}

public sealed class SandboxNeverOffline : ISkipCondition
{
    public bool Skip(TestContext context) => false;
}

public sealed class FixtureSkipSet() : EnvironmentVariableCondition("VG_FIXTURE_SKIP");

public sealed class FixtureModeIsFast() : EnvironmentVariableCondition("VG_FIXTURE_MODE", "fast");

public sealed class SkipAlwaysAttribute() : SkipWhenAttribute<AlwaysSkips>("Derived: skipped by SkipAlwaysAttribute.");
