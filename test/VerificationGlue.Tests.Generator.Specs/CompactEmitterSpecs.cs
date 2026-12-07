using System.Collections;
using System.Globalization;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The compact registration that <c>VerificationGlueRegistration=Compact</c> writes, compared with the
/// <c>TestDescriptor</c> shape of the default build. Each spec compiles the same tests with both shapes.
/// </summary>
public class CompactEmitterSpecs
{
    private const string Tests = """
        using VerificationGlue.Tests;

        [assembly: Pool<Shop.Box>(Size = 1)]

        namespace Shop
        {
            [Trait("Area", "Orders")]
            [ScheduleGroup("orders", MaxParallel = 2)]
            [RunAfter("setup")]
            public class OrderTests
            {
                public OrderTests(TestContext context)
                {
                    if (context != TestContext.Current) throw new InvalidOperationException("The constructor argument is not the running test.");
                }

                [VerifyTest]
                public void Plain() => TestContext.Current!.Output.WriteLine("Plain ran");

                [VerifyTest]
                public async Task Async_task()
                {
                    await Task.Yield();
                    TestContext.Current!.Output.WriteLine("Async_task ran");
                }

                [VerifyTest]
                public Task<int> Task_of_int() => Task.FromResult(1);

                [VerifyTest]
                public async ValueTask Value_task() => await Task.Yield();

                [VerifyTest]
                public ValueTask<int> Value_task_of_int() => new(2);

                [VerifyTest]
                public void Fails() => throw new InvalidOperationException("Fails failed.");

                [VerifyTest]
                public Task Throws_before_it_returns() => throw new InvalidOperationException("Thrown before the task.");

                [VerifyTest]
                public async Task Fails_after_it_awaits()
                {
                    await Task.Yield();
                    throw new InvalidOperationException("Thrown after the await.");
                }

                [VerifyTest]
                public static void Static_test() { }

                [VerifyTest]
                public void Takes(CancellationToken cancellationToken, TestContext test, int count = 3)
                {
                    if (test != TestContext.Current || count != 3) throw new InvalidOperationException("Wrong arguments.");
                }

                [VerifyTest]
                [TimeLimit(2000)]
                public void Limited() { }

                [VerifyTest]
                [Retry(2, Delay = 5)]
                public void Retried() { }

                [VerifyTest]
                [Repeat(3)]
                public void Repeated() { }

                [VerifyTest]
                [Trait("Size", "Small")]
                [Explicit]
                public void Explicit_test() { }

                [VerifyTest]
                [ScheduleGroup("solo", Exclusive = true)]
                [Resource("database")]
                public void Exclusive_test() { }

                [VerifyTest]
                [Lease<Box>]
                public void Leases() { }

                [VerifyTest]
                [OwnProcess]
                public void Own_process() { }
            }

            public class Hidden
            {
                private Hidden() { }

                [VerifyTest]
                public void Instance_test() { }

                [VerifyTest]
                public static void Static_test() { }
            }

            public static class StaticTests
            {
                [VerifyTest]
                public static Task Runs() => Task.CompletedTask;
            }

            public class RowTests
            {
                [VerifyTest]
                [Row(1)]
                [Row(2)]
                public void Adds(int value) { }
            }

            public sealed class Box : IPooledFixture<Box>
            {
                public static ValueTask<Box> StartAsync(TestFixtureContext context) => new(new Box());

                public ValueTask ResetAsync(PoolResetContext context) => default;

                public ValueTask DisposeAsync() => default;
            }
        }

        """;

    private static readonly Dictionary<string, string> Compact = new() { ["VerificationGlueRegistration"] = "Compact" };

    [VerifyTest]
    public void Registers_the_same_tests_as_the_default_build()
    {
        var expected = Describe(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], new Dictionary<string, string>()));
        var actual = Describe(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], Compact));

        Assert.Equal(expected.Select(test => test.Uid), actual.Select(test => test.Uid));
        Assert.Equal(22, actual.Length);
        foreach (var (test, compact) in expected.Zip(actual))
        {
            Assert.Equal(test.Text, compact.Text);
        }
    }

    [VerifyTest]
    public void Sets_the_display_name_traits_time_limit_attempts_and_schedule_group()
    {
        var tests = Registrations.Descriptors(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], Compact))
            .ToDictionary(descriptor => Read<string>(descriptor, "Uid"));

        var limited = tests["Shop.OrderTests.Limited()"];
        Assert.Equal("Limited", Read<string>(limited, "DisplayName"));
        Assert.Equal(2000, Read<int>(limited, "TimeLimit"));
        Assert.Equal("Shop.OrderTests.Limited", Read<string>(limited, "TimeLimitSource"));
        Assert.Equal("orders", Read<string>(limited, "ScheduleGroup"));
        Assert.Equal(2, Read<int>(limited, "MaxParallel"));
        Assert.Equal(["setup"], Read<IReadOnlyList<string>>(limited, "RunAfter"));

        var retried = tests["Shop.OrderTests.Retried()"];
        Assert.Equal((2, 5, 0), (Read<int>(retried, "Retry"), Read<int>(retried, "RetryDelay"), Read<int>(retried, "Repeat")));
        Assert.Equal(3, Read<int>(tests["Shop.OrderTests.Repeated()"], "Repeat"));

        var explicitTest = tests["Shop.OrderTests.Explicit_test()"];
        Assert.True(Read<bool>(explicitTest, "IsExplicit"));
        Assert.Equal(
            [new("Area", "Orders"), new("Size", "Small")],
            Read<IReadOnlyList<KeyValuePair<string, string>>>(explicitTest, "Traits"));

        var exclusive = tests["Shop.OrderTests.Exclusive_test()"];
        Assert.Equal("solo", Read<string>(exclusive, "ScheduleGroup"));
        Assert.True(Read<bool>(exclusive, "Exclusive"));
        Assert.Equal(["database"], Read<IReadOnlyList<string>>(exclusive, "Resources"));
        Assert.True(Read<bool>(tests["Shop.OrderTests.Own_process()"], "OwnProcess"));
    }

    [VerifyTest]
    public async Task Runs_each_test_with_the_same_outcome_as_the_default_build()
    {
        var expected = Registrations.LoadOutcomes(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], new Dictionary<string, string>()));
        var actual = Registrations.LoadOutcomes(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], Compact));

        // A child process and a pool need the platform, which these specs do not start.
        var run = expected.Keys.Where(uid => !uid.EndsWith(".Own_process()", StringComparison.Ordinal) && !uid.EndsWith(".Leases()", StringComparison.Ordinal)).ToList();
        foreach (var uid in run)
        {
            var test = await expected[uid]();
            var compact = await actual[uid]();
            Assert.Equal(Outcome(test), Outcome(compact));
        }

        var failed = new List<string>();
        foreach (var uid in run)
        {
            if ((await actual[uid]()).Failures.Count > 0)
            {
                failed.Add(uid);
            }
        }

        Assert.Equal(
            ["Shop.Hidden.Instance_test()", "Shop.OrderTests.Fails()", "Shop.OrderTests.Throws_before_it_returns()", "Shop.OrderTests.Fails_after_it_awaits()"],
            failed);
        Assert.Contains("Plain ran", (await actual["Shop.OrderTests.Plain()"]()).Output, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Writes_no_lambda_and_no_state_machine_for_a_test()
    {
        var file = Generate(Compact)["Shop.OrderTests.Tests.g.cs"];
        var root = CSharpSyntaxTree.ParseText(file).GetRoot();

        Assert.Contains("TestRegistry.AddClass(", file, StringComparison.Ordinal);
        Assert.DoesNotContain("TestDescriptor", file, StringComparison.Ordinal);
        Assert.Empty(root.DescendantNodes().OfType<AnonymousFunctionExpressionSyntax>());

        Assert.DoesNotContain(root.DescendantNodes().OfType<MethodDeclarationSyntax>(), method => method.Modifiers.Any(SyntaxKind.AsyncKeyword));
        Assert.Contains("return new global::System.Threading.Tasks.ValueTask(", file, StringComparison.Ordinal);
        Assert.Contains(".AsTask())", file, StringComparison.Ordinal);
        Assert.Single(root.DescendantNodes().OfType<MethodDeclarationSyntax>(), method => method.Identifier.Text == "Create");

        // The tests without attributes of their own share one TestSettings, and each other set is written once.
        var settings = root.DescendantNodes().OfType<FieldDeclarationSyntax>()
            .Where(field => field.Declaration.Type.ToString() == "global::VerificationGlue.Tests.TestSettings")
            .ToList();
        Assert.Equal(8, settings.Count);
        Assert.Equal(10, Count(file, "s_settings0, "));
    }

    /// <summary>
    /// Discovery registers only <c>Task</c> and <c>ValueTask</c> forms, so the spec changes the model of a
    /// <c>Task</c> test to call a method that returns <c>YieldAwaitable</c>. The test keeps its ID.
    /// </summary>
    [VerifyTest]
    public async Task Awaits_any_other_awaitable_in_a_static_async_method()
    {
        const string source = """
            using System.Runtime.CompilerServices;
            using VerificationGlue.Tests;

            namespace Shop
            {
                public class AwaitTests
                {
                    [VerifyTest]
                    public Task Waits() => Task.CompletedTask;

                    public YieldAwaitable Yields()
                    {
                        TestContext.Current!.Output.WriteLine("Yields ran");
                        return Task.Yield();
                    }
                }
            }

            """;
        var input = GeneratorHarness.Compilation([("/repo/Tests/AwaitTests.cs", source)]);
        var result = CSharpGeneratorDriver.Create(
                [new TestGenerator().AsSourceGenerator()],
                parseOptions: GeneratorHarness.ParseOptions,
                driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true))
            .RunGenerators(input, CancellationToken.None)
            .GetRunResult();
        var file = result.Results.Single().TrackedSteps[TestGenerator.ClassesStep]
            .SelectMany(step => step.Outputs)
            .Select(output => output.Value)
            .OfType<TestClassFile>()
            .Single();
        var method = file.Methods.Single() with
        {
            Name = "Yields",
            Return = ReturnKind.Awaitable,
            ReturnTypeName = "System.Runtime.CompilerServices.YieldAwaitable",
        };

        var text = TestEmitter.EmitCompact(file with { Methods = new[] { method } });

        Assert.Contains("private static async global::System.Threading.Tasks.ValueTask Invoke0(global::VerificationGlue.Tests.TestContext context, object? instance)", text, StringComparison.Ordinal);
        Assert.Contains("return Invoke0(context, instance);", text, StringComparison.Ordinal);
        Assert.Contains("TestReturn.Other", text, StringComparison.Ordinal);

        var compilation = GeneratorHarness.Compilation([("/repo/Tests/AwaitTests.cs", source), ("Shop.AwaitTests.Tests.g.cs", text)]);
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream, cancellationToken: CancellationToken.None);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));

        stream.Position = 0;
        var assembly = new System.Runtime.Loader.AssemblyLoadContext("AwaitTests", isCollectible: true).LoadFromStream(stream);
        var outcome = await Registrations.LoadOutcomes(assembly)["Shop.AwaitTests.Waits()"]();
        Assert.Empty(outcome.Failures);
        Assert.Contains("Yields ran", outcome.Output, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Writes_the_descriptor_shape_for_a_class_with_rows()
    {
        var file = Generate(Compact)["Shop.RowTests.Tests.g.cs"];

        Assert.Contains("TestDescriptor", file, StringComparison.Ordinal);
        Assert.DoesNotContain("AddClass", file, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Writes_the_descriptor_shape_without_the_property()
    {
        var files = Generate(new Dictionary<string, string>());

        Assert.Equal(files, Generate(new Dictionary<string, string> { ["VerificationGlueRegistration"] = "Descriptors" }));
        Assert.All(files.Values, file => Assert.DoesNotContain("AddClass", file, StringComparison.Ordinal));
        Assert.Contains("TestRegistry.Add(new global::VerificationGlue.Tests.TestDescriptor(", files["Shop.OrderTests.Tests.g.cs"], StringComparison.Ordinal);
    }

    private static Dictionary<string, string> Generate(IReadOnlyDictionary<string, string> properties)
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", Tests)]);
        var result = GeneratorHarness.Driver(properties, new TestGenerator())
            .RunGeneratorsAndUpdateCompilation(input, out var output, out _, CancellationToken.None)
            .GetRunResult();
        var errors = output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
        return result.Results.Single().GeneratedSources.ToDictionary(source => source.HintName, source => source.SourceText.ToString());
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + 1, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static string Outcome((IReadOnlyList<Exception> Failures, string Output) outcome) =>
        string.Join("\n", outcome.Failures.Select(failure => failure.GetType().FullName + ": " + failure.Message)) + "\n" + outcome.Output;

    private static T Read<T>(object descriptor, string property) =>
        (T)descriptor.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(descriptor)!;

    /// <summary>Each registered test of <paramref name="assembly"/> with every property of its descriptor as text.</summary>
    private static (string Uid, string Text)[] Describe(Assembly assembly) =>
        Registrations.Descriptors(assembly).Select(descriptor => (Read<string>(descriptor, "Uid"), Text(descriptor, 0))).ToArray();

    /// <summary>
    /// A value as text. A function that creates attributes is called, and any other delegate is written as
    /// present. A runtime type is written with each of its properties, and an attribute with its public ones.
    /// </summary>
    private static string Text(object? value, int depth) => value switch
    {
        null => "null",
        string text => "\"" + text + "\"",
        Type type => "typeof(" + type.FullName + ")",
        Func<IReadOnlyList<Attribute>> create => Text(create(), depth),
        Delegate => "delegate",
        Attribute attribute => attribute.GetType().FullName + Properties(attribute, BindingFlags.Public | BindingFlags.Instance, depth),
        IEnumerable items => "[" + string.Join(", ", items.Cast<object?>().Select(item => Text(item, depth))) + "]",
        _ when value.GetType().Namespace == "VerificationGlue.Tests" && !value.GetType().IsEnum && depth < 3 =>
            value.GetType().Name + Properties(value, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, depth),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
    };

    private static string Properties(object value, BindingFlags flags, int depth)
    {
        return "{ " + string.Join(", ", value.GetType().GetProperties(flags)
            .Where(property => property.GetIndexParameters().Length == 0 && property.Name != "TypeId")
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => property.Name + " = " + Value(property))) + " }";

        string Value(PropertyInfo property)
        {
            try
            {
                return Text(property.GetValue(value), depth + 1);
            }
            catch (TargetInvocationException exception)
            {
                return "throws " + exception.InnerException!.GetType().Name;
            }
        }
    }
}
