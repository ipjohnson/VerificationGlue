using VerificationGlue.Fluent;
using VerificationGlue.Tests;

[assembly: Fixture.SkipAssemblyWhenSet]

namespace Fixture;

/// <summary>Tests that call <see cref="Skip"/>, and tests whose conditions do not skip.</summary>
public partial class SkipTests
{
    [VerifyTest]
    public void Skips_when_the_condition_is_true()
    {
        Skip.When(true, "Skip.When: the sandbox is offline.");
        Log.Write("Skips_when_the_condition_is_true ran on");
    }

    [VerifyTest]
    public void Skips_unless_the_condition_is_true()
    {
        Skip.Unless(false, "Skip.Unless: the test needs Linux.");
        Log.Write("Skips_unless_the_condition_is_true ran on");
    }

    [VerifyTest]
    public void Skips_the_test()
    {
        Log.Write("Skips_the_test started");
        Skip.Test("Skip.Test: the feature is turned off.");
        Log.Write("Skips_the_test ran on");
    }

    [VerifyTest]
    public void Runs_when_the_condition_is_false()
    {
        Skip.When(false, "not used");
        Log.Write("Runs_when_the_condition_is_false ran on");
    }

    [VerifyTest]
    public void Runs_unless_the_condition_is_false()
    {
        Skip.Unless(true, "not used");
        Log.Write("Runs_unless_the_condition_is_false ran on");
    }

    [VerifyTest]
    public async Task Keeps_its_output_and_timing_when_skipped(ITestOutput output)
    {
        output.WriteLine("written before the skip");
        await Task.Delay(100);
        Skip.Test("Skipped after writing output.");
    }

    [VerifyTest]
    [Row(1)]
    [Row(2)]
    [Row(3)]
    public void Skips_one_literal_row(int qty)
    {
        Skip.When(qty == 2, "Row 2 is skipped.");
        qty.Should().NotBe(2);
    }

    public static IEnumerable<string> Regions() => ["us", "eu", "ap"];

    [VerifyTest]
    [RowSource(nameof(Regions))]
    public void Skips_one_source_row(string region)
    {
        Skip.When(region == "eu", "The eu region is skipped.");
        region.Should().NotBe("eu");
    }
}

/// <summary>Tests that skip and also fail. Each is reported as failed.</summary>
public partial class SkipAndFailTests
{
    [VerifyTest]
    public void Check_failed_before_the_skip()
    {
        var total = 2;
        total.Should().Be(3);
        Skip.Test("Skipped after a failed check.");
    }

    [VerifyTest]
    [Use<ThrowOnLeaveMiddleware>]
    public void Middleware_throws_after_the_skip() => Skip.Test("Skipped before the middleware threw.");

    [VerifyTest]
    [Use<WrappingMiddleware>]
    public void Middleware_replaces_the_skip() => Skip.Test("Skipped before the middleware wrapped it.");

    [VerifyTest]
    [Container<ThrowingDisposeBootstrap>]
    public void Container_fails_to_dispose_after_the_skip(OrderService service) => Skip.Test("Skipped before the container failed to dispose.");

    [VerifyTest]
    [ThrowOnDisposing]
    public void Scope_fails_to_dispose_after_the_skip() => Skip.Test("Skipped before the scope failed to dispose.");
}

/// <summary>The runner creates this class and fails to dispose it after the test skips.</summary>
public sealed partial class SkipAndFailToDisposeTests : IDisposable
{
    [VerifyTest]
    public void Instance_fails_to_dispose_after_the_skip() => Skip.Test("Skipped before the instance failed to dispose.");

    public void Dispose() => throw new InvalidOperationException("The skipped test's instance failed to dispose.");
}

/// <summary>Skips from the test class constructor.</summary>
public sealed partial class SkippingConstructorTests
{
    public SkippingConstructorTests() => Skip.Test("The constructor skipped the test.");

    [VerifyTest]
    public void Skips_from_the_constructor() => Log.Write("Skips_from_the_constructor ran");
}

/// <summary>Skips from <see cref="IAsyncInitializer.InitializeAsync"/>.</summary>
public sealed partial class SkippingSetupTests : IAsyncInitializer
{
    public ValueTask InitializeAsync()
    {
        Skip.Test("The async setup skipped the test.");
        return default;
    }

    [VerifyTest]
    public void Skips_from_its_async_setup() => Log.Write("Skips_from_its_async_setup ran");
}

/// <summary>Skips from middleware, a parameter provider and the test's own container.</summary>
public partial class SkipBeforeTheTestTests
{
    [VerifyTest]
    [Use<SkippingMiddleware>]
    public void Skips_from_middleware() => Log.Write("Skips_from_middleware ran");

    [VerifyTest]
    public void Skips_from_a_parameter_provider([SkippingProvider] string name) => Log.Write("Skips_from_a_parameter_provider ran");

    [VerifyTest]
    [Container<SkippingBootstrap>]
    public void Skips_while_its_container_is_built(OrderService service) => Log.Write("Skips_while_its_container_is_built ran");
}

/// <summary>A class container that skips while it is built, like one that finds no Docker daemon.</summary>
[Container<SkippingBootstrap>(Scope = ContainerScope.Class)]
public partial class SkippedClassContainerTests
{
    [VerifyTest]
    public void Class_container_skips_first(OrderService service) => Log.Write("Class_container_skips_first ran");

    [VerifyTest]
    public void Class_container_skips_second(OrderService service) => Log.Write("Class_container_skips_second ran");
}

public sealed class SkippingMiddleware : ITestMiddleware
{
    public ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        Skip.Test("The middleware skipped the test.");
        return next();
    }
}

/// <summary>Catches every exception and throws its own in its place, which a middleware should not do with a skip.</summary>
public sealed class WrappingMiddleware : ITestMiddleware
{
    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        try
        {
            await next();
        }
        catch (Exception failure)
        {
            throw new InvalidOperationException("The middleware wrapped the exception.", failure);
        }
    }
}

[AttributeUsage(AttributeTargets.Parameter)]
public sealed class SkippingProviderAttribute : Attribute, ITestParameterProvider
{
    public bool TryProvide(TestContext context, TestParameter parameter, out object? provided)
    {
        Skip.Test("The parameter provider skipped the test.");
        provided = null;
        return false;
    }
}

public sealed class SkippingBootstrap : ITestContainerBootstrap
{
    public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
    {
        Log.Write($"{context.Scope.Kind} container skips");
        Skip.Test("No Docker daemon is running.");
        return default;
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class ThrowOnDisposingAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope) => default;

    public ValueTask OnDisposingAsync(TestScope scope) => throw new InvalidOperationException("The test scope failed to dispose.");
}

/// <summary>
/// Skips the assembly scope, and so every test, when <c>VG_FIXTURE_SKIP_ASSEMBLY</c> is set. Logs that the
/// assembly scope was created when <c>VG_FIXTURE_LOG_ASSEMBLY_SCOPE</c> is set.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class SkipAssemblyWhenSetAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Assembly)
        {
            if (Environment.GetEnvironmentVariable("VG_FIXTURE_LOG_ASSEMBLY_SCOPE") is not null)
            {
                Log.Write("Assembly scope created");
            }

            Skip.When(Environment.GetEnvironmentVariable("VG_FIXTURE_SKIP_ASSEMBLY") is not null, "The assembly scope skipped every test.");
        }

        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope) => default;
}
