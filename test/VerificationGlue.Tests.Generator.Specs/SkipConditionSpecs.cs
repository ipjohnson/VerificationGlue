using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[SkipWhen&lt;T&gt;]</c>, <c>[SkipWhen&lt;Not&lt;T&gt;&gt;]</c> and <c>[RunWhen&lt;T&gt;]</c>: each shape of <c>T</c> the generator
/// accepts, the level the registration asks it at, the invoker it shares, and each reason a shape is VGT0013.
/// </summary>
public class SkipConditionSpecs
{
    private const string Uid = "OrderTests.M()";

    /// <summary>Each accepted shape. <c>ANSWER</c> is what <c>Skip</c> or <c>SkipAsync</c> answers.</summary>
    public static IEnumerable<(string Shape, string Condition, string Reason)> Shapes() =>
    [
        ("a static property", "public sealed class C { public static bool Skip => ANSWER; }", "Skipped because C is true."),
        ("a static method", "public sealed class C { public static bool Skip() => ANSWER; }", "Skipped because C is true."),
        ("an instance property with a description", "public sealed class C { public bool Skip => ANSWER; public string Description => \"by property\"; }", "by property"),
        ("an instance method with a static description method", "public sealed class C { public bool Skip() => ANSWER; public static string Description() => \"by method\"; }", "by method"),
        ("a method that takes each built-in value", "public sealed class C { public static bool Skip(TestContext context, CancellationToken token, ITestOutput output) => ANSWER && context.DisplayName == \"M\" && !token.IsCancellationRequested && output is not null; }", "Skipped because C is true."),
        ("a constructor that takes the test context", "public sealed class C(TestContext context) { public bool Skip => ANSWER; public string Description => \"for \" + context.DisplayName; }", "for M"),
        ("a description that takes the test context", "public sealed class C { public static bool Skip => ANSWER; public static string Description(TestContext context) => \"described \" + context.DisplayName; }", "described M"),
        ("SkipAsync returning Task<bool>", "public sealed class C { public static async Task<bool> SkipAsync() { await Task.Yield(); return ANSWER; } }", "Skipped because C is true."),
        ("SkipAsync as a ValueTask<bool> property", "public sealed class C { public static ValueTask<bool> SkipAsync => new(ANSWER); }", "Skipped because C is true."),
        ("DescriptionAsync returning Task<string>", "public sealed class C { public static bool Skip => ANSWER; public static Task<string> DescriptionAsync() => Task.FromResult(\"async task\"); }", "async task"),
        ("DescriptionAsync returning ValueTask<string>", "public sealed class C { public static ValueTask<bool> SkipAsync() => new(ANSWER); public ValueTask<string> DescriptionAsync() => new(\"async value task\"); }", "async value task"),
        ("ISkipCondition with an implicit Skip and the default Description", "public sealed class C : ISkipCondition { public bool Skip(TestContext context) => ANSWER; }", "M is skipped because C is true."),
        ("ISkipCondition implemented explicitly", "public sealed class C : ISkipCondition { bool ISkipCondition.Skip(TestContext context) => ANSWER; string ISkipCondition.Description(TestContext context) => \"explicit\"; }", "explicit"),
        ("IAsyncSkipCondition", "public sealed class C : IAsyncSkipCondition { public ValueTask<bool> SkipAsync(TestContext context) => new(ANSWER); public string Description(TestContext context) => \"async interface\"; }", "async interface"),
        ("a static member of a base class", "public abstract class Base { public static bool Skip => ANSWER; } public sealed class C : Base;", "Skipped because C is true."),
        ("an overridden member of a base class", "public class Base { public virtual bool Skip => !ANSWER; public virtual string Description => \"base\"; } public sealed class C : Base { public override bool Skip => ANSWER; public override string Description => \"override\"; }", "override"),
        ("a struct", "public struct C { public bool Skip => ANSWER; }", "Skipped because C is true."),
    ];

    private static string Source(string condition, string attribute, bool answer) => $$"""
        using VerificationGlue.Tests;

        {{condition.Replace("ANSWER", answer ? "true" : "false", StringComparison.Ordinal)}}

        public partial class OrderTests
        {
            [VerifyTest]
            {{attribute}}
            public void M() => throw new InvalidOperationException("The test body ran.");
        }
        """;

    [VerifyTest]
    [RowSource(nameof(Shapes))]
    public async Task Each_shape_skips_with_its_description_or_a_sentence_that_names_it(string shape, string condition, string reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<C>]", answer: true))[Uid]();

        Assert.Empty(failures);
        Assert.Equal(reason, skipped);
        _ = shape;
    }

    [VerifyTest]
    [RowSource(nameof(Shapes))]
    public async Task Each_shape_lets_the_test_run_when_it_answers_false(string shape, string condition, string reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<C>]", answer: false))[Uid]();

        Assert.Equal("The test body ran.", Assert.Single(failures).Message);
        Assert.Null(skipped);
        _ = (shape, reason);
    }

    [VerifyTest]
    [RowSource(nameof(Shapes))]
    public async Task Not_skips_each_shape_that_answers_false_without_its_description(string shape, string condition, string reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<Not<C>>]", answer: false))[Uid]();
        var (_, withReason) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<Not<C>>(\"C is needed.\")]", answer: false))[Uid]();

        Assert.Empty(failures);
        Assert.Equal("Skipped because C is false.", skipped);
        Assert.Equal("C is needed.", withReason);
        _ = (shape, reason);
    }

    [VerifyTest]
    [RowSource(nameof(Shapes))]
    public async Task Not_lets_the_test_run_when_the_shape_answers_true(string shape, string condition, string reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[SkipWhen<Not<C>>]", answer: true))[Uid]();

        Assert.Equal("The test body ran.", Assert.Single(failures).Message);
        Assert.Null(skipped);
        _ = (shape, reason);
    }

    [VerifyTest]
    [RowSource(nameof(Shapes))]
    public async Task RunWhen_skips_each_shape_that_answers_false_with_a_sentence_that_says_when_it_runs(string shape, string condition, string reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips(Source(condition, "[RunWhen<C>]", answer: false))[Uid]();
        var (_, withReason) = await Registrations.LoadSkips(Source(condition, "[RunWhen<C>(\"C is needed.\")]", answer: false))[Uid]();
        var (ranFailures, ran) = await Registrations.LoadSkips(Source(condition, "[RunWhen<C>]", answer: true))[Uid]();

        Assert.Empty(failures);
        Assert.Equal("Runs only when C is true.", skipped);
        Assert.Equal("C is needed.", withReason);
        Assert.Equal("The test body ran.", Assert.Single(ranFailures).Message);
        Assert.Null(ran);
        _ = (shape, reason);
    }

    [VerifyTest]
    [Row("[RunWhen<Yes>] [SkipWhen<No>]", null)]
    [Row("[RunWhen<Yes>] [RunWhen<No>]", "Runs only when No is true.")]
    [Row("[RunWhen<Yes>] [SkipWhen<Yes>(\"Yes skips.\")]", "Yes skips.")]
    [Row("[SkipWhen<Not<No>>(\"Not no.\")] [RunWhen<Yes>]", "Not no.")]
    public async Task A_test_runs_only_when_each_RunWhen_holds_and_no_SkipWhen_does(string attributes, string? reason)
    {
        var (failures, skipped) = await Registrations.LoadSkips($$"""
            using VerificationGlue.Tests;

            public sealed class Yes { public static bool Skip => true; }
            public sealed class No { public static bool Skip => false; }

            [RunWhen<Yes>]
            public partial class OrderTests
            {
                [VerifyTest]
                {{attributes}}
                public void M() => throw new InvalidOperationException("The test body ran.");
            }
            """)[Uid]();

        Assert.Equal(reason, skipped);
        if (reason is null)
        {
            Assert.Equal("The test body ran.", Assert.Single(failures).Message);
        }
        else
        {
            Assert.Empty(failures);
        }
    }

    [VerifyTest]
    public async Task A_class_RunWhen_skips_each_test_of_the_class()
    {
        var tests = Registrations.LoadSkips("""
            using VerificationGlue.Tests;

            public sealed class No { public static bool Skip => false; }

            [RunWhen<No>]
            public partial class OrderTests
            {
                [VerifyTest] public void A() { }
                [VerifyTest] [RunWhen<No>("Method reason.")] public void B() { }
            }
            """);

        Assert.Equal("Runs only when No is true.", (await tests["OrderTests.A()"]()).SkipReason);
        Assert.Equal("Runs only when No is true.", (await tests["OrderTests.B()"]()).SkipReason);
    }

    [VerifyTest]
    public void RunWhen_shares_the_Unless_invoker_of_SkipWhen_Not_and_passes_its_sentence_as_the_reason()
    {
        var generated = Generated("""
            using VerificationGlue.Tests;

            public sealed class C { public static bool Skip => true; }

            public partial class OrderTests
            {
                [VerifyTest] [RunWhen<C>] public void A() { }
                [VerifyTest] [SkipWhen<Not<C>>] public void B() { }
                [VerifyTest] [RunWhen<C>("The reason.")] public void D() { }
            }
            """);

        var invoker = Assert.Single(generated, file => file.Key.StartsWith("SkipCondition_C_", StringComparison.Ordinal)).Value;
        Assert.Contains(" Unless(", invoker);
        Assert.DoesNotContain(" When(", invoker);
        var registration = generated["OrderTests.Tests.g.cs"];
        Assert.Contains(".Unless(context, \"Runs only when C is true.\")", registration);
        Assert.Contains(".Unless(context, null)", registration);
        Assert.Contains(".Unless(context, \"The reason.\")", registration);
    }

    [VerifyTest]
    public async Task The_attribute_reason_comes_first_and_Skip_always_skips()
    {
        var withReason = await Registrations.LoadSkips(Source("public sealed class C { public static bool Skip => true; public static string Description => \"described\"; }", "[SkipWhen<C>(\"The reason.\")]", true))[Uid]();
        var always = await Registrations.LoadSkips(Source("", "[Skip(\"Always.\")]", true))[Uid]();
        var derived = await Registrations.LoadSkips(Source(
            "public sealed class C { public static bool Skip => true; } public sealed class SkipCAttribute() : SkipWhenAttribute<C>(\"Derived.\");", "[SkipC]", true))[Uid]();

        Assert.Equal("The reason.", withReason.SkipReason);
        Assert.Equal("Always.", always.SkipReason);
        Assert.Equal("Derived.", derived.SkipReason);
    }

    [VerifyTest]
    [Row("public sealed class C { public static bool Skip => true; }", "[SkipWhen<C>]", "None")]
    [Row("public sealed class C { public bool Skip => true; }", "[SkipWhen<C>]", "None")]
    [Row("public sealed class C { public static bool Skip(CancellationToken token) => true; }", "[SkipWhen<C>]", "Context")]
    [Row("public sealed class C(ITestOutput output) { public bool Skip => output is not null; }", "[SkipWhen<C>]", "Context")]
    [Row("public sealed class C { public static bool Skip => true; public static string Description(TestContext context) => \"\"; }", "[SkipWhen<C>]", "Context")]
    [Row("public sealed class C { public static bool Skip => true; public static string Description(TestContext context) => \"\"; }", "[SkipWhen<Not<C>>]", "None")]
    [Row("public sealed class C { public static bool Skip => true; public static string Description(TestContext context) => \"\"; }", "[RunWhen<C>]", "None")]
    [Row("public sealed class C { public static bool Skip(CancellationToken token) => true; }", "[RunWhen<C>]", "Context")]
    [Row("public sealed class C : ISkipCondition;", "[SkipWhen<C>]", "Context")]
    [Row("public sealed class C : ISkipCondition { public static bool Skip => true; public static string Description => \"\"; bool ISkipCondition.Skip(TestContext c) => Skip; }", "[SkipWhen<C>]", "None")]
    public void The_registration_asks_a_condition_at_the_level_of_what_it_takes(string condition, string attribute, string level)
    {
        var generated = Generated(Source(condition, attribute, true));

        Assert.Contains($"global::VerificationGlue.Tests.SkipConditionLevel.{level}, static context => ", generated["OrderTests.Tests.g.cs"]);
    }

    [VerifyTest]
    public void Tests_that_name_one_condition_share_one_invoker_that_is_async_only_when_the_condition_is()
    {
        var generated = Generated("""
            using VerificationGlue.Tests;

            public sealed class Sync { public static bool Skip => true; }
            public sealed class Async { public static ValueTask<bool> SkipAsync() => new(true); }

            public partial class OrderTests
            {
                [VerifyTest] [SkipWhen<Sync>] public void A() { }
                [VerifyTest] [SkipWhen<Sync>] [SkipWhen<Not<Async>>] public void B() { }
                [VerifyTest] [SkipWhen<Not<Sync>>] public void C() { }
            }
            """);

        var invokers = generated.Where(file => file.Key.StartsWith("SkipCondition_", StringComparison.Ordinal)).ToDictionary();
        Assert.Equal(2, invokers.Count);
        var sync = invokers.Single(file => file.Key.StartsWith("SkipCondition_Sync_", StringComparison.Ordinal)).Value;
        var async = invokers.Single(file => file.Key.StartsWith("SkipCondition_Async_", StringComparison.Ordinal)).Value;
        Assert.DoesNotContain("async", sync);
        Assert.Contains("ValueTask<string?> When(", sync);
        Assert.Contains("if (!global::Sync.Skip)", sync);
        Assert.Contains("public static async global::System.Threading.Tasks.ValueTask<string?> Unless(", async);
        Assert.DoesNotContain(" When(", async);
    }

    [VerifyTest]
    [Row("public sealed class C;", "[SkipWhen<C>]", "has no member named Skip or SkipAsync")]
    [Row("public sealed class C { public static bool Skip() => true; public static bool Skip(TestContext context) => true; }", "[SkipWhen<C>]", "has more than one Skip or SkipAsync member: C.Skip() and C.Skip(TestContext). It needs exactly one")]
    [Row("public sealed class C { public static bool Skip => true; public static ValueTask<bool> SkipAsync() => new(true); }", "[SkipWhen<C>]", "has more than one Skip or SkipAsync member: C.Skip and C.SkipAsync(). It needs exactly one")]
    [Row("public sealed class C { public static bool Skip => true; public static string Description => \"\"; public static Task<string> DescriptionAsync() => Task.FromResult(\"\"); }", "[SkipWhen<C>]", "has more than one Description or DescriptionAsync member: C.Description and C.DescriptionAsync(). It may have one")]
    [Row("public sealed class C { public static int Skip => 1; }", "[SkipWhen<C>]", "has the member Skip, which returns int, not bool")]
    [Row("public sealed class C { public static bool SkipAsync() => true; }", "[SkipWhen<C>]", "has the member SkipAsync, which returns bool, not Task<bool> or ValueTask<bool>")]
    [Row("public sealed class C { public static bool Skip => true; public static int Description => 1; }", "[SkipWhen<C>]", "has the member Description, which returns int, not string")]
    [Row("public sealed class C { public static bool Skip => true; public static string DescriptionAsync() => \"\"; }", "[SkipWhen<C>]", "has the member DescriptionAsync, which returns string, not Task<string> or ValueTask<string>")]
    [Row("public sealed class C { private static bool Skip => true; }", "[SkipWhen<C>]", "has the member Skip, which is not accessible to the generated code")]
    [Row("public sealed class C { public static bool Skip { private get => true; set { } } }", "[SkipWhen<C>]", "has the member Skip, which is not accessible to the generated code")]
    [Row("public sealed class C { public static bool Skip { set { } } }", "[SkipWhen<C>]", "has the property Skip, which has no getter")]
    [Row("public sealed class C { public static bool Skip = true; }", "[SkipWhen<C>]", "has the field Skip, which is not a method or a property")]
    [Row("public sealed class C { public static bool Skip<T>() => true; }", "[SkipWhen<C>]", "has the generic method Skip, which the generated code cannot call without type arguments")]
    [Row("public sealed class C { public static bool Skip(int value) => true; }", "[SkipWhen<C>]", "takes the parameter 'value' of type int from the test's container, and the test has no container. Name one with [Container<T>] on the test, its class or the assembly")]
    [Row("public interface IClock; public sealed class C(IClock clock) { public bool Skip => clock is null; }", "[SkipWhen<C>]", "takes the parameter 'clock' of type IClock from the test's container, and the test has no container. Name one with [Container<T>] on the test, its class or the assembly")]
    [Row("public interface IClock; public sealed class C([VerificationGlue.Mocks.Mock] IClock clock) { public bool Skip => clock is null; }", "[SkipWhen<C>]", "has a constructor that takes the parameter 'clock' of type IClock with [Mock]. A skip condition does not take a mock. Take the service from the container instead")]
    [Row("public interface IClock; public sealed class C { public static bool Skip([VerificationGlue.Mocks.Mock] IClock clock) => true; }", "[SkipWhen<C>]", "has the member Skip, which takes the parameter 'clock' of type IClock with [Mock]. A skip condition does not take a mock. Take the service from the container instead")]
    [Row("public sealed class C { public static bool Skip(ref int value) => true; }", "[SkipWhen<C>]", "has the member Skip, which takes the ref parameter 'value'. A condition's parameters take no ref, out or in")]
    [Row("public sealed class C { private C() { } public bool Skip => true; }", "[SkipWhen<C>]", "has no constructor the generated code can call to create it for Skip")]
    [Row("public abstract class C { public bool Skip => true; }", "[SkipWhen<C>]", "is abstract, so the generated code cannot create it to call Skip")]
    [Row("public interface C { bool Skip { get; } }", "[SkipWhen<C>]", "is an interface, so the generated code cannot create it to call Skip")]
    [Row("public partial class OrderTests { private sealed class Hidden { public static bool Skip => true; } }", "[SkipWhen<Hidden>]", "is not accessible to the generated code")]
    [Row("public sealed class C { public static bool Skip => true; }", "[SkipWhen<Not<Not<C>>>]", "is Not<Not<T>>, which asks T. Write [SkipWhen<T>] instead")]
    [Row("public sealed class C;", "[SkipWhen<Not<C>>]", "has no member named Skip or SkipAsync")]
    [Row("public sealed class C;", "[RunWhen<C>]", "has no member named Skip or SkipAsync")]
    [Row("public sealed class C { public static bool Skip => true; }", "[RunWhen<Not<C>>]", "is Not<T>, so [RunWhen<Not<T>>] runs only when T answers false. Write [SkipWhen<T>] instead")]
    public async Task A_condition_that_does_not_fit_the_shape_reports_VGT0013_at_the_attribute(string condition, string attribute, string reason, CancellationToken cancellationToken)
    {
        var source = Source(condition, attribute, true);
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        var diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);

        // A private condition type also makes the attribute itself VGT0006, and a [Mock] that the runner does not read is VGT0012.
        var diagnostic = Assert.Single(diagnostics, candidate => candidate.Id == "VGT0013");
        Assert.All(diagnostics, candidate => Assert.Contains(candidate.Id, new[] { "VGT0013", "VGT0006", "VGT0012" }));
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.EndsWith($"' {reason}", diagnostic.GetMessage(), StringComparison.Ordinal);
        Assert.Equal(attribute, "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]");
    }

    [VerifyTest]
    public async Task A_class_attribute_that_does_not_fit_reports_VGT0013_once(CancellationToken cancellationToken)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", """
            using VerificationGlue.Tests;

            public sealed class C;

            [SkipWhen<C>]
            public partial class OrderTests
            {
                [VerifyTest] public void A() { }
                [VerifyTest] public void B() { }
            }
            """)]);
        var diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);

        Assert.Equal("The skip condition 'C' has no member named Skip or SkipAsync", Assert.Single(diagnostics).GetMessage());
    }

    [VerifyTest]
    [Row("public sealed class C;", "[RunWhen<C>]", "The skip condition 'C' has no member named Skip or SkipAsync")]
    [Row("public sealed class C { public static bool Skip => true; }", "[RunWhen<Not<C>>]", "The skip condition 'Not<C>' is Not<T>, so [RunWhen<Not<T>>] runs only when T answers false. Write [SkipWhen<T>] instead")]
    public async Task VGT0013_on_RunWhen_names_the_condition_as_written(string condition, string attribute, string message, CancellationToken cancellationToken)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", Source(condition, attribute, true))]);
        var diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);

        Assert.Equal(message, Assert.Single(diagnostics).GetMessage());
    }

    [VerifyTest]
    public void A_suppressed_VGT0013_fails_the_test_with_the_reason()
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", Source("public sealed class C;", "[SkipWhen<C>]", true))]);
        GeneratorHarness.Driver(new TestGenerator()).RunGeneratorsAndUpdateCompilation(input, out var output, out _);
        var registration = output.SyntaxTrees.Single(tree => tree.FilePath.EndsWith("OrderTests.Tests.g.cs", StringComparison.Ordinal)).ToString();

        Assert.Contains("throw new global::System.InvalidOperationException(\"VGT0013: The skip condition 'C' has no member named Skip or SkipAsync.\")", registration);
    }

    [VerifyTest]
    public void A_condition_that_another_generator_writes_reports_VGT0013_from_the_generator()
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", Source("", "[SkipWhen<Generated.Flag>]", true))]);
        GeneratorHarness.Driver(new FlagGenerator(), new TestGenerator())
            .RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0013", diagnostic.Id);
        Assert.Equal(
            "The skip condition 'Flag' cannot be resolved. Another source generator may write it, and this generator cannot see that output",
            diagnostic.GetMessage());
        Assert.Equal("/repo/Tests/OrderTests.cs", diagnostic.Location.GetLineSpan().Path);
        Assert.Empty(output.GetDiagnostics().Where(candidate => candidate.Severity == DiagnosticSeverity.Error));
    }

    [VerifyTest]
    public async Task Skip_conditions_that_fit_report_nothing(CancellationToken cancellationToken)
    {
        var shapes = Shapes().Select((row, i) => Regex.Replace(Regex.Replace(row.Condition.Replace("ANSWER", "true", StringComparison.Ordinal), @"\bC\b", "C" + i), @"\bBase\b", "Base" + i));
        var attributes = Shapes().Select((_, i) => $"[SkipWhen<C{i}>] [SkipWhen<Not<C{i}>>] [RunWhen<C{i}>]");
        var source = $$"""
            using VerificationGlue.Tests;

            {{string.Join("\n", shapes)}}

            [Skip("class")]
            public partial class OrderTests
            {
                [VerifyTest]
                {{string.Join(" ", attributes)}}
                [SkipWhen<OnWindows>] [SkipWhen<Not<OnLinux>>] [RunWhen<OnLinux>] [SkipWhen<OnMacOS>] [SkipWhen<NativeAot>]
                public void M() { }
            }
            """;
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);

        Assert.Empty(compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        Assert.Empty(await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken));
    }

    /// <summary>The generated files of <paramref name="source"/> by hint name, after the compilation builds without errors.</summary>
    private static Dictionary<string, string> Generated(string source)
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        GeneratorHarness.Driver(new TestGenerator()).RunGeneratorsAndUpdateCompilation(input, out var output, out _);
        Assert.Empty(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        return output.SyntaxTrees.Except(input.SyntaxTrees).ToDictionary(tree => Path.GetFileName(tree.FilePath), tree => tree.ToString());
    }

    /// <summary>Writes a condition type that <see cref="TestGenerator"/> cannot see.</summary>
    private sealed class FlagGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context) =>
            context.RegisterSourceOutput(context.CompilationProvider, static (output, _) => output.AddSource("Flag.g.cs", """
                namespace Generated
                {
                    public sealed class Flag { public static bool Skip => true; }
                }
                """));
    }
}
