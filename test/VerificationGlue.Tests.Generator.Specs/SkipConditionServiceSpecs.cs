using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[SkipWhen&lt;T&gt;]</c> whose <c>T</c> takes a service from the test's container: each shape, the level the
/// registration asks it at, the container the test keeps for it, the disposal of the instance the runner
/// creates, and the reasons it is VGT0013.
/// </summary>
public class SkipConditionServiceSpecs
{
    private const string Uid = "OrderTests.M()";

    /// <summary>
    /// A container that resolves <c>IClock</c> and, when <c>Register</c> holds it, a condition instance. A test
    /// class that the runner creates throws, so a skip shows that the class was not created.
    /// </summary>
    private const string Container = """
        using VerificationGlue.Tests;

        public interface IClock { bool Offline { get; } }
        public interface IMissing;
        public sealed class Clock : IClock { public bool Offline => ANSWER; }

        public sealed class SpecContainer : ITestContainer, IServiceProvider
        {
            public static object? Register;

            public IServiceProvider Services => this;

            public object? GetService(Type type) => type == typeof(IClock) ? new Clock() : Register is { } registered && registered.GetType() == type ? registered : null;

            public bool TryResolve(TestParameter parameter, out object? value)
            {
                value = GetService(parameter.Type);
                return value is not null;
            }

            public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context) => new(new SpecContainer());

            public ValueTask DisposeAsync() => default;
        }

        public sealed class Boot : ITestContainerBootstrap
        {
            public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => new(new SpecContainer());
        }
        """;

    /// <summary>Each shape that takes a service. <c>ANSWER</c> is what the container's clock says.</summary>
    public static IEnumerable<(string Shape, string Condition, string Reason)> Shapes() =>
    [
        ("a service in the constructor", "public sealed class C(IClock clock) { public bool Skip => clock.Offline; }", "Skipped because C is true."),
        ("a service in a static Skip method", "public sealed class C { public static bool Skip(IClock clock) => clock.Offline; }", "Skipped because C is true."),
        ("a service in an async SkipAsync", "public sealed class C(IClock clock) { public async ValueTask<bool> SkipAsync(TestContext context) { await Task.Yield(); return clock.Offline && context.Services is not null; } }", "Skipped because C is true."),
        ("built-in values and services together", "public sealed class C(TestContext context) { public bool Skip(IClock clock, CancellationToken token) => clock.Offline && !token.IsCancellationRequested; public string Description(ITestOutput output) => \"mixed \" + context.DisplayName; }", "mixed M"),
        ("a service in the description", "public sealed class C { public static bool Skip(IClock clock) => clock.Offline; public static string Description(IClock clock) => \"described by \" + clock.GetType().Name; }", "described by Clock"),
        ("a service the container lacks with a default value", "public sealed class C(IClock clock, IMissing? missing = null) { public bool Skip => clock.Offline && missing is null; }", "Skipped because C is true."),
        ("IAsyncSkipCondition with a service", "public sealed class C(IClock clock) : IAsyncSkipCondition { public ValueTask<bool> SkipAsync(TestContext context) => new(clock.Offline); }", "M is skipped because C is true."),
    ];

    private static string Source(string condition, string attribute, bool answer, string container = "[Container<Boot>]") => $$"""
        {{Container.Replace("ANSWER", answer ? "true" : "false", StringComparison.Ordinal)}}

        {{condition}}

        {{container}}
        public partial class OrderTests
        {
            public OrderTests() => throw new InvalidOperationException("The test class was created.");

            [VerifyTest]
            {{attribute}}
            public void M() { }
        }
        """;

    [VerifyTest]
    [RowSource(nameof(Shapes))]
    public async Task Each_shape_skips_with_a_service_from_the_container_before_the_test_class_is_created(string shape, string condition, string reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<C>]", answer: true))[Uid]();

        Assert.Empty(failures);
        Assert.Equal(reason, skipped);
        _ = shape;
    }

    [VerifyTest]
    [RowSource(nameof(Shapes))]
    public async Task Each_shape_lets_the_test_run_when_the_service_says_so(string shape, string condition, string reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<C>]", answer: false))[Uid]();

        Assert.Equal("The test class was created.", Assert.Single(failures).Message);
        Assert.Null(skipped);
        _ = (shape, reason);
    }

    [VerifyTest]
    [RowSource(nameof(Shapes))]
    public async Task Not_negates_each_shape(string shape, string condition, string reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<Not<C>>]", answer: false))[Uid]();
        var (ran, notSkipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<Not<C>>]", answer: true))[Uid]();

        Assert.Empty(failures);
        Assert.Equal("Skipped because C is false.", skipped);
        Assert.Equal("The test class was created.", Assert.Single(ran).Message);
        Assert.Null(notSkipped);
        _ = (shape, reason);
    }

    [VerifyTest]
    [Row("public sealed class C(IClock clock) { public bool Skip => clock.Offline; }", "[SkipWhen<C>]", "Services")]
    [Row("public sealed class C { public static bool Skip(IClock clock) => clock.Offline; }", "[SkipWhen<C>]", "Services")]
    [Row("public sealed class C { public static bool Skip => true; public static string Description(IClock clock) => \"\"; }", "[SkipWhen<C>]", "Services")]
    [Row("public sealed class C { public static bool Skip => true; public static string Description(IClock clock) => \"\"; }", "[SkipWhen<Not<C>>]", "None")]
    [Row("public sealed class C(IClock clock) { public static bool Skip => true; }", "[SkipWhen<C>]", "None")]
    public void The_registration_asks_a_condition_that_takes_a_service_after_the_container(string condition, string attribute, string level)
    {
        var generated = Generated(Source(condition, attribute, true));

        Assert.Contains($"global::VerificationGlue.Tests.SkipConditionLevel.{level}, static context => ", generated["OrderTests.Tests.g.cs"]);
    }

    [VerifyTest]
    public void The_cheaper_levels_come_first_whatever_the_attribute_order()
    {
        var generated = Generated(Source(
            """
            public sealed class Services(IClock clock) { public bool Skip => clock.Offline; }
            public sealed class Context { public static bool Skip(TestContext context) => false; }
            public sealed class Nothing { public static bool Skip => false; }
            """,
            "[SkipWhen<Services>] [SkipWhen<Context>] [SkipWhen<Nothing>]",
            true))["OrderTests.Tests.g.cs"];

        var none = generated.IndexOf("SkipConditionLevel.None", StringComparison.Ordinal);
        var context = generated.IndexOf("SkipConditionLevel.Context", StringComparison.Ordinal);
        var services = generated.IndexOf("SkipConditionLevel.Services", StringComparison.Ordinal);
        Assert.True(none >= 0 && none < context && context < services, generated);
    }

    [VerifyTest]
    public void A_condition_that_takes_a_service_keeps_the_container_of_a_test_that_takes_nothing_else()
    {
        var services = Generated(Source("public sealed class C(IClock clock) { public bool Skip => clock.Offline; }", "[SkipWhen<C>]", true))["OrderTests.Tests.g.cs"];
        var context = Generated(Source("public sealed class C(TestContext context) { public bool Skip => false; }", "[SkipWhen<C>]", true))["OrderTests.Tests.g.cs"];
        var nothing = Generated(Source("public sealed class C { public bool Skip => false; }", "[SkipWhen<C>]", true))["OrderTests.Tests.g.cs"];

        Assert.Contains("container: new global::VerificationGlue.Tests.TestContainerBinding(", services);
        Assert.DoesNotContain("takesNoContainer: true", services);
        Assert.Contains("takesNoContainer: true", context);
        Assert.Contains("takesNoContainer: true", nothing);
    }

    [VerifyTest]
    public void The_invoker_asks_the_container_for_the_condition_and_for_each_service()
    {
        var generated = Generated(Source("public sealed class C(IClock clock) { public bool Skip => clock.Offline; }", "[SkipWhen<C>]", true));
        var invoker = generated.Single(file => file.Key.StartsWith("SkipCondition_C_", StringComparison.Ordinal)).Value;

        Assert.Contains("var resolved = context!.Services?.GetService(typeof(global::C)) as global::C;", invoker);
        Assert.Contains(
            "var condition = resolved ?? new global::C(((global::IClock)global::VerificationGlue.Tests.TestRuntime.SkipConditionArgument(context!, \"C\", \"clock\", typeof(global::IClock), \"IClock\", null, false, null)!));",
            invoker);
        Assert.DoesNotContain("async", invoker);
        Assert.DoesNotContain("finally", invoker);
    }

    [VerifyTest]
    public void The_invoker_disposes_only_an_instance_the_container_did_not_resolve()
    {
        var generated = Generated(Source(
            "public sealed class C(IClock clock) : IDisposable { public bool Skip => clock.Offline; public void Dispose() { } }",
            "[SkipWhen<C>]",
            true));
        var invoker = generated.Single(file => file.Key.StartsWith("SkipCondition_C_", StringComparison.Ordinal)).Value;

        Assert.Contains("public static async global::System.Threading.Tasks.ValueTask<string?> When(", invoker);
        Assert.Matches(@"finally\s*\{\s*if \(resolved is null\)\s*\{\s*\(\(global::System.IDisposable\)condition\).Dispose\(\);", invoker);
    }

    [VerifyTest]
    [Row("IDisposable", "public void Dispose() => throw new InvalidOperationException(\"The condition failed to dispose.\");")]
    [Row("IAsyncDisposable", "public ValueTask DisposeAsync() => throw new InvalidOperationException(\"The condition failed to dispose.\");")]
    public async Task The_runner_disposes_a_condition_it_created_and_a_failure_there_fails_the_test(string contract, string dispose)
    {
        string[] conditions =
        [
            $"public sealed class C : {contract} {{ public bool Skip => true; {dispose} }}",
            $"public sealed class C(TestContext context) : {contract} {{ public bool Skip => context is not null; {dispose} }}",
            $"public sealed class C(IClock clock) : {contract} {{ public bool Skip => clock.Offline; {dispose} }}",
            $"public struct C : {contract} {{ public bool Skip => true; {dispose} }}",
        ];

        foreach (var condition in conditions)
        {
            var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<C>]", answer: true))[Uid]();

            Assert.Equal("The condition failed to dispose.", Assert.Single(failures).Message);
            Assert.Null(skipped);
        }
    }

    [VerifyTest]
    public async Task The_runner_disposes_a_condition_after_asking_it_when_the_test_runs()
    {
        var (failures, _) = await Registrations.LoadSkips(Source(
            "public sealed class C(IClock clock) : IDisposable { public bool Skip => clock.Offline; public void Dispose() => throw new InvalidOperationException(\"Disposed after asking.\"); }",
            "[SkipWhen<C>]",
            answer: false))[Uid]();

        Assert.Equal("Disposed after asking.", Assert.Single(failures).Message);
    }

    [VerifyTest]
    public async Task A_condition_the_container_resolves_belongs_to_the_container()
    {
        var source = Source(
            """
            public sealed class C(IClock clock) : IDisposable
            {
                public bool Skip => clock.Offline;
                public string Description => "From the container.";
                public void Dispose() => throw new InvalidOperationException("The runner disposed the container's instance.");
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class RegisterAttribute : Attribute, ITestScopeListener
            {
                public ValueTask OnCreatedAsync(TestScope scope)
                {
                    SpecContainer.Register = new C(new Clock());
                    return default;
                }

                public ValueTask OnDisposingAsync(TestScope scope) => default;
            }
            """,
            "[Register] [SkipWhen<C>]",
            answer: true);

        var (failures, skipped) = await Registrations.LoadSkips(source)[Uid]();

        Assert.Empty(failures);
        Assert.Equal("From the container.", skipped);
    }

    [VerifyTest]
    public async Task A_service_the_container_does_not_resolve_fails_the_test_with_the_condition_and_the_parameter()
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source("public sealed class C(IMissing missing) { public bool Skip => true; }", "[SkipWhen<C>]", true))[Uid]();

        Assert.Equal(
            "The skip condition 'C' takes the parameter 'missing' of type IMissing, and the test's container (SpecContainer) does not resolve it.",
            Assert.Single(failures).Message);
        Assert.Null(skipped);
    }

    [VerifyTest]
    public async Task A_test_whose_container_the_generator_cannot_see_fails_at_run_time_without_one()
    {
        var source = Source("public sealed class C(IClock clock) { public bool Skip => clock.Offline; }", "[SkipWhen<C>]", true, "[Generated.Marker]");
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        GeneratorHarness.Driver(rewrite: false, new MarkerGenerator(), new TestGenerator()).RunGeneratorsAndUpdateCompilation(input, out _, out var diagnostics);
        var tests = Registrations.Load(source, false, new MarkerGenerator(), new TestGenerator());

        Assert.Empty(diagnostics);
        Assert.Equal(
            "The skip condition 'C' takes the parameter 'clock' of type IClock from the test's container, and the test has no container. " +
            "Name one with [Container<T>] on the test, its class or the assembly.",
            Assert.Single(await tests[Uid]()).Message);
    }

    [VerifyTest]
    [Row("public sealed class C(IClock clock) { public bool Skip => clock.Offline; }", "[SkipWhen<C>]", "takes the parameter 'clock' of type IClock from the test's container, and the test has no container. Name one with [Container<T>] on the test, its class or the assembly")]
    [Row("public sealed class C { public static bool Skip(IClock clock) => true; }", "[SkipWhen<Not<C>>]", "takes the parameter 'clock' of type IClock from the test's container, and the test has no container. Name one with [Container<T>] on the test, its class or the assembly")]
    public async Task A_condition_that_takes_a_service_on_a_test_without_a_container_reports_VGT0013(string condition, string attribute, string reason, CancellationToken cancellationToken)
    {
        var source = Source(condition, attribute, true, container: "");
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        var diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);
        var (failures, _) = await Registrations.LoadSkips(source)[Uid]();

        Assert.Equal($"The skip condition '{attribute[10..^2]}' {reason}", Assert.Single(diagnostics, candidate => candidate.Id == "VGT0013").GetMessage());
        Assert.Equal($"VGT0013: The skip condition '{attribute[10..^2]}' {reason}.", Assert.Single(failures).Message);
    }

    [VerifyTest]
    public async Task Conditions_that_take_services_on_a_test_with_a_container_report_nothing(CancellationToken cancellationToken)
    {
        var conditions = Shapes().Select((row, i) => row.Condition.Replace("class C", "class C" + i, StringComparison.Ordinal));
        var attributes = Shapes().Select((_, i) => $"[SkipWhen<C{i}>] [SkipWhen<Not<C{i}>>]");
        var source = Source(string.Join("\n", conditions), string.Join(" ", attributes), true);
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);

        Assert.Empty(compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        Assert.Empty(await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken));
    }

    /// <summary>The generated files of <paramref name="source"/> by hint name, after the compilation builds without errors.</summary>
    private static Dictionary<string, string> Generated(string source)
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        GeneratorHarness.Driver(rewrite: false, new TestGenerator()).RunGeneratorsAndUpdateCompilation(input, out var output, out _);
        Assert.Empty(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        return output.SyntaxTrees.Except(input.SyntaxTrees).ToDictionary(tree => Path.GetFileName(tree.FilePath), tree => tree.ToString());
    }

    /// <summary>Writes an attribute that <see cref="TestGenerator"/> cannot see, so it cannot know the test has no container.</summary>
    private sealed class MarkerGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context) =>
            context.RegisterSourceOutput(context.CompilationProvider, static (output, _) => output.AddSource("Marker.g.cs", """
                namespace Generated
                {
                    public sealed class MarkerAttribute : System.Attribute;
                }
                """));
    }
}
