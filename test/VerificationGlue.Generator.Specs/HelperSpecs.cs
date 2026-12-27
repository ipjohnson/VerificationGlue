using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// A failure inside a <c>[VerifyHelper]</c> method names each line that called it, from an
/// interceptor on each helper call in the user's source. The check inside the helper names its own
/// file and line from caller info.
/// </summary>
public class HelperSpecs
{
    private const string Path = "/repo/Project/Tests/Helpers.cs";

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using VerificationGlue;
        using VerificationGlue.Fluent;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public partial class HelperCases
        {
            public static void Direct() => CheckTotal(35);

            public static void Nested() => CheckOrder(35);

            public static void Async() => CheckLaterAsync(35).GetAwaiter().GetResult();

            public static void Lambda() => new List<int> { 40, 35 }.ForEach(total => CheckTotal(total));

            public static void Instance() => new HelperCases().CheckOwnTotal(35);

            public static void Generic() => CheckSame(1, 2);

            public static void ExplicitGeneric() => CheckSame<int>(1, 2);

            public static void Value() => Checked(35).Should().Be(35);

            public static void Internal() => Checks.CheckCount(2);

            public static void Extension() => 2.CheckPositive(-1);

            public static void Conditional() => new HelperCases()?.CheckOwnTotal(35);

            public static void Caught()
            {
                Throws<VerifyException>(() => FailTotal(35));
                var after = 1;
                after.Should().Be(2);
            }

            public static void Scoped()
            {
                using (VerifyScope.Begin())
                {
                    CheckBoth(35);
                }
            }

            [VerifyHelper]
            private static void CheckTotal(int total)
            {
                total.Should().Be(40);
            }

            [VerifyHelper]
            private static void FailTotal(int total) => throw Fail("total is " + total);

            [VerifyHelper]
            private static void CheckOrder(int total)
            {
                CheckTotal(total);
            }

            [VerifyHelper]
            private static async Task CheckLaterAsync(int total)
            {
                await Task.Yield();
                total.Should().Be(40);
            }

            [VerifyHelper]
            private void CheckOwnTotal(int total) => total.Should().Be(40);

            [VerifyHelper]
            public static void CheckSame<T>(T left, T right) => left.Should().Be(right);

            [VerifyHelper]
            private static int Checked(int total)
            {
                total.Should().BeGreaterThanOrEqualTo(40);
                return total;
            }

            [VerifyHelper]
            private static void CheckBoth(int total)
            {
                total.Should().Be(40);
                total.Should().BeGreaterThan(50);
            }
        }

        internal static class Checks
        {
            [VerifyHelper]
            internal static void CheckCount(int count) => count.Should().Be(3);

            [VerifyHelper]
            internal static void CheckPositive(this int value, int other) => other.Should().BePositive();
        }
        """;

    private static readonly Lazy<Type> Direct = new(() => GeneratorHarness.Load((Path, Source)).GetType("Sample.HelperCases", throwOnError: true)!);

    private const string TotalFailed = "total.Should().Be(40)";

    private const string InCheckTotal = "total.Should().Be(40);|CheckTotal(int total)";

    private const string InCheckLater = "total.Should().Be(40);|CheckLaterAsync(int total)";

    /// <summary>Each row gives the lines that called the helper as patterns joined by <c>#</c>, the innermost first.</summary>
    public static IEnumerable<(string Method, string Failure, string At, string Callers)> DirectCases =>
    [
        ("Direct", TotalFailed, InCheckTotal, "Direct() => CheckTotal(35)"),
        ("Nested", TotalFailed, InCheckTotal, "CheckTotal(total);|CheckOrder(int total)#Nested() => CheckOrder(35)"),
        ("Async", TotalFailed, InCheckLater, "Async() => CheckLaterAsync"),
        ("Lambda", TotalFailed, InCheckTotal, "Lambda() => new List<int>"),
        ("Instance", TotalFailed, "CheckOwnTotal(int total) =>", "Instance() => new HelperCases()"),
        ("Generic", "left.Should().Be(2)", "CheckSame<T>(T left, T right) =>", "Generic() => CheckSame(1, 2)"),
        ("ExplicitGeneric", "left.Should().Be(2)", "CheckSame<T>(T left, T right) =>", "ExplicitGeneric() => CheckSame<int>(1, 2)"),
        ("Value", "total.Should().BeGreaterThanOrEqualTo(40)", "total.Should().BeGreaterThanOrEqualTo(40);", "Value() => Checked(35)"),
        ("Internal", "count.Should().Be(3)", "CheckCount(int count) =>", "Internal() => Checks.CheckCount(2)"),
        ("Extension", "other.Should().BePositive()", "CheckPositive(this int value", "Extension() => 2.CheckPositive(-1)"),
        ("Conditional", TotalFailed, "CheckOwnTotal(int total) =>", "Conditional() => new HelperCases()?.CheckOwnTotal(35)"),
    ];

    [VerifyTest]
    [RowSource(nameof(DirectCases))]
    public void A_failure_in_a_helper_names_each_line_that_called_it(string method, string failure, string at, string callers)
    {
        var thrown = Throw(Direct.Value, method);

        AssertFailure(thrown.Message, failure, at, callers);
    }

    [VerifyTest]
    public void A_helper_call_that_threw_adds_no_line_to_a_later_failure()
    {
        var thrown = Throw(Direct.Value, "Caught");

        AssertFailure(thrown.Message, "after.Should().Be(2)", "after.Should().Be(2);", null);
    }

    [VerifyTest]
    public void A_check_in_a_helper_names_the_line_that_called_it_in_the_scope_message()
    {
        var thrown = Throw(Direct.Value, "Scoped");

        var parts = thrown.Message.Split("\n\n");
        Assert.Equal(["2 checks failed", parts[1], parts[2]], parts);
        AssertFailure(parts[1], TotalFailed, "total.Should().Be(40);|CheckBoth(int total)", "CheckBoth(35);");
        AssertFailure(parts[2], "total.Should().BeGreaterThan(50)", "total.Should().BeGreaterThan(50);", "CheckBoth(35);");
    }

    [VerifyTest]
    public void A_private_helper_is_called_through_an_unsafe_accessor()
    {
        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _);
        var interceptors = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Helpers.g.cs", StringComparison.Ordinal)).ToString();

        Assert.Contains("UnsafeAccessorKind.StaticMethod, Name = \"CheckTotal\"", interceptors);
        Assert.Contains("UnsafeAccessorKind.Method, Name = \"CheckOwnTotal\"", interceptors);
        Assert.Contains("global::Sample.HelperCases.CheckSame<int>(p0, p1)", interceptors);
        Assert.DoesNotContain("Name = \"CheckCount\"", interceptors);
    }

    [VerifyTest]
    public void A_call_of_a_helper_declared_in_a_referenced_project_gets_an_interceptor()
    {
        var library = CSharpCompilation.Create(
            "Shop.Library",
            [CSharpSyntaxTree.ParseText("""
                using VerificationGlue;
                using VerificationGlue.Fluent;

                namespace Shop.Library;

                public static class Steps
                {
                    [VerifyHelper]
                    public static void CheckTotal(int total) => total.Should().Be(40);
                }
                """, GeneratorHarness.ParseOptions)],
            GeneratorHarness.References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var emitted = library.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        var compilation = GeneratorHarness.Compilation(
            [("/repo/Project/Tests/Order.cs", "namespace Shop; public static class OrderTests { public static void Totals() => Shop.Library.Steps.CheckTotal(35); }")],
            [MetadataReference.CreateFromImage(stream.ToArray())]);

        var result = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out var output);

        var interceptors = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Helpers.g.cs", StringComparison.Ordinal)).ToString();
        Assert.Contains("global::Shop.Library.Steps.CheckTotal(p0)", interceptors);
        Assert.Empty(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning));
    }

    [VerifyTest]
    public void A_project_with_no_helper_writes_no_helper_file()
    {
        var result = GeneratorHarness.Generate(
            GeneratorHarness.Compilation(("/repo/Project/Tests/Order.cs", "using VerificationGlue.Fluent; public static class OrderTests { public static void Totals() => 3.Should().Be(3); }")),
            new VerificationGlueGenerator(),
            out _);

        Assert.DoesNotContain(result.GeneratedTrees, tree => tree.FilePath.EndsWith(".Helpers.g.cs", StringComparison.Ordinal));
    }

    [VerifyTest]
    public void Only_a_call_written_with_a_helper_name_is_bound()
    {
        var tree = CSharpSyntaxTree.ParseText("""
            class Cases
            {
                void Run(Cases x, System.Action action)
                {
                    CheckTotal(1);
                    x.CheckTotal(2);
                    x?.CheckTotal(3);
                    CheckTotal<int>(4);
                    Other(5);
                    action();
                    (action)();
                }
            }
            """);

        var candidates = VerifyHelpers.Candidates(tree, new HashSet<string> { "CheckTotal" }, CancellationToken.None);

        Assert.Equal(["CheckTotal(1)", "x.CheckTotal(2)", ".CheckTotal(3)", "CheckTotal<int>(4)"], candidates.Select(call => call.ToString()));
        Assert.Empty(VerifyHelpers.Candidates(tree, new HashSet<string>(), CancellationToken.None));
    }

    /// <summary>
    /// Checks the <c>check</c> and <c>at</c> lines of a failure and its <c>called from</c> lines,
    /// which <paramref name="callers"/> gives as patterns joined by <c>#</c>, or null for none.
    /// </summary>
    private static void AssertFailure(string message, string check, string at, string? callers)
    {
        var lines = message.Split('\n');
        Assert.Equal("check     " + check, lines[0]);
        Assert.Equal($"at        Helpers.cs:{Line(at)}", lines[1]);

        var called = lines
            .Select(line => line.StartsWith("detail", StringComparison.Ordinal) ? line["detail".Length..] : line)
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("called from ", StringComparison.Ordinal))
            .ToList();
        var expected = callers is null ? [] : callers.Split('#').Select(caller => $"called from Tests/Helpers.cs:{Line(caller)}").ToList();
        Assert.Equal(expected, called);
    }

    /// <summary>The line of a pattern such as <c>text|after</c>, which names the text after the first line that has <c>after</c>.</summary>
    private static int Line(string pattern) =>
        pattern.Split('|') is [var text, var after] ? LineOf(text, after) : LineOf(pattern);

    /// <summary>
    /// Runs the case in a scope of its own, because the runner's scope would collect the failure of a
    /// fluent check. Returns the exception the case threw, or else the one failure the scope collected.
    /// </summary>
    private static VerifyException Throw(Type cases, string method)
    {
        var target = cases.GetMethod(method)!;
        var scope = VerifyScope.Begin();
        try
        {
            if (target.Invoke(null, []) is Task task)
            {
                task.GetAwaiter().GetResult();
            }
        }
        catch (TargetInvocationException thrown)
        {
            Assert.Empty(scope.Failures);
            scope.Dispose();
            return Assert.IsType<VerifyException>(thrown.InnerException);
        }
        catch (VerifyException thrown)
        {
            Assert.Empty(scope.Failures);
            scope.Dispose();
            return thrown;
        }

        var collected = Assert.Throws<VerifyException>(scope.Dispose);
        return Assert.Single(collected.Failures);
    }

    /// <summary>The line of the first match of <paramref name="text"/>, which may span lines, after the first line that has <paramref name="after"/>.</summary>
    private static int LineOf(string text, string? after = null)
    {
        var start = after is null ? 0 : Source.IndexOf(after, StringComparison.Ordinal);
        var index = Source.IndexOf(text, start, StringComparison.Ordinal);
        Assert.True(index >= 0, $"The source has no '{text}'.");
        return Source[..index].Count(character => character == '\n') + 1;
    }
}
