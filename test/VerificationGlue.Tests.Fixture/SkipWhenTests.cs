using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>Tests with <c>[Skip]</c> and <c>[SkipWhen&lt;T&gt;]</c> on the method, and tests that skip with a condition type in their body.</summary>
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

        Verify(failure is InvalidOperationException);
        Verify(failure!.Message.StartsWith("Skip.When<T> reads TestContext.Current, and no test is running on this flow.", StringComparison.Ordinal));
    }
}

/// <summary>Each shipped condition in an attribute and negated, and one in a test body.</summary>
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
