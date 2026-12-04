using System.Reflection;
using System.Text.RegularExpressions;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// Outside a tier 3 copy, a <c>VerifySyntax</c> call gets no interceptor. The library method runs
/// and reports the source text, the file name and the line that the compiler passes it.
/// </summary>
public class DirectCallSpecs
{
    private const string Path = "/repo/Project/Tests/Shapes.cs";

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public sealed class Order
        {
            public int Total { get; set; } = 30;
            public List<int> Lines { get; } = new() { 1, 2 };
        }

        public static class Cases
        {
            private static readonly Order order = new();
            private static readonly string? missing = null;
            private static readonly string present = "x";
            private static readonly object boxed = "text";
            private static readonly object boxedNumber = 7;

            public static void NotNullOperator() => Verify(missing != null);
            public static void NullOnTheLeft() => Verify(null != missing);
            public static void NotNullPattern() => Verify(missing is not null);
            public static void EmptyPropertyPattern() => Verify(missing is { });
            public static void NullOperator() => Verify(present == null);
            public static void NullPattern() => Verify(present is null);
            public static void Equal() => Verify(order.Total == 40);
            public static void NotEqual() => Verify(order.Total != 30);
            public static void LessThan() => Verify(order.Total < 10);
            public static void AtMost() => Verify(order.Total <= 10);
            public static void GreaterThan() => Verify(order.Total > 50);
            public static void AtLeast() => Verify(order.Total >= 50);
            public static void IsType() => Verify(boxed is int);
            public static void DeclarationPattern() => Verify(boxed is int number);
            public static void PropertyPattern() => Verify(order is { Total: > 50 });
            public static void RelationalPattern() => Verify(order.Total is > 50 and < 60);
            public static void Not() => Verify(!present.StartsWith("x"));
            public static void BoolCall() => Verify(present.StartsWith("y"));
            public static void NoShape() => Verify(order.Total > 0 && present.Length > 5);
            public static void Parenthesized() => Verify((order.Total == 40));
            public static void Qualified() => VerificationGlue.VerifySyntax.Verify(order.Total == 40);
            public static void NamedArguments() => Verify(expression: "the total", condition: order.Total == 40);
            public static void MultiLine() => Verify(
                order.Total
                    == 40);
            public static void MultiLineOperand() => Verify(present == @"y
        z");
            public static void WithMessage() => Verify(order.Total == 40, $"order total {order.Total}");
            private const string Reason = "the total is wrong";
            public static void PlainMessage() => Verify(order.Total == 40, "the total is wrong");
            public static void ConstMessage() => Verify(order.Total == 40, Reason);
            public static void LocalMessage() { var reason = "the total is wrong"; Verify(order.Total == 40, reason); }
            public static void CheckPlainMessage() => Check(order.Total == 40, "the total is wrong");
            public static void CheckWithoutScope() => Check(order.Total == 40);
            public static void ThrowsNothing() => Throws<InvalidOperationException>(() => order.ToString());
            public static void ThrowsOther() => Throws<InvalidOperationException>(() => throw new FormatException("bad digit"));
            public static void ThrowsBlock() => Throws<InvalidOperationException>(() => { order.ToString(); });
            public static void ThrowsTypeParameter() => ThrowsOf<InvalidOperationException>();
            public static Task ThrowsAsyncNothing() => ThrowsAsync<TimeoutException>(() => Task.Delay(1));
            public static void SingleOfTwo() => Single(order.Lines);
            public static void SingleMatchNone() => Single(order.Lines, line => line > 5);
            public static void IsWrongType() => Is<int>(boxed);
            public static void IsExactlyBaseType() => IsExactly<object>(boxed);
            public static void IsExactlyBoxedValue() => IsExactly<long>(boxedNumber);
            public static void NotNullReference() => NotNull(missing);
            public static void NotNullValue() => NotNull(noCount);

            private static readonly int? noCount = null;
            private static readonly int? someCount = 4;

            public static string PassesWithValues()
            {
                var line = Single(order.Lines, n => n > 1);
                var text = Is<string>(boxed);
                var exact = IsExactly<string>(boxed);
                int number = IsExactly<int>(boxedNumber);
                var length = NotNull(present).Length;
                int count = NotNull(someCount);
                return $"{line} {text} {exact} {number} {length} {count} {Single(new[] { 'z' })}";
            }

            private static void ThrowsOf<TException>() where TException : Exception => Throws<TException>(() => { });

            public static string Passes()
            {
                Verify(order.Total == 30);
                Verify(order.Total == 30, $"never formatted {Fail()}");
                var thrown = Throws<FormatException>(() => throw new FormatException("expected"));
                return thrown.Message;
            }

            public static async Task<string> PassesAsync()
            {
                var thrown = await ThrowsAsync<TimeoutException>(async () =>
                {
                    await Task.Yield();
                    throw new TimeoutException("slow");
                });
                return thrown.Message;
            }

            private static string Fail() => throw new InvalidOperationException("a hole ran");
        }
        """;

    private static readonly Lazy<Type> Cases = new(() => GeneratorHarness.Load((Path, Source)).GetType("Sample.Cases", throwOnError: true)!);

    public static IEnumerable<(string Method, string Expected)> Calls =>
    [
        ("NotNullOperator", "Verify failed: missing != null"),
        ("NullOnTheLeft", "Verify failed: null != missing"),
        ("NotNullPattern", "Verify failed: missing is not null"),
        ("EmptyPropertyPattern", "Verify failed: missing is { }"),
        ("NullOperator", "Verify failed: present == null"),
        ("NullPattern", "Verify failed: present is null"),
        ("Equal", "Verify failed: order.Total == 40"),
        ("NotEqual", "Verify failed: order.Total != 30"),
        ("LessThan", "Verify failed: order.Total < 10"),
        ("AtMost", "Verify failed: order.Total <= 10"),
        ("GreaterThan", "Verify failed: order.Total > 50"),
        ("AtLeast", "Verify failed: order.Total >= 50"),
        ("IsType", "Verify failed: boxed is int"),
        ("DeclarationPattern", "Verify failed: boxed is int number"),
        ("PropertyPattern", "Verify failed: order is { Total: > 50 }"),
        ("RelationalPattern", "Verify failed: order.Total is > 50 and < 60"),
        ("Not", "Verify failed: !present.StartsWith(\"x\")"),
        ("BoolCall", "Verify failed: present.StartsWith(\"y\")"),
        ("NoShape", "Verify failed: order.Total > 0 && present.Length > 5"),
        ("Parenthesized", "Verify failed: order.Total == 40"),
        ("Qualified", "Verify failed: order.Total == 40"),
        ("NamedArguments", "Verify failed: the total"),
        ("WithMessage", "Verify failed: order.Total == 40\n  order total 30"),
        ("PlainMessage", "Verify failed: order.Total == 40\n  the total is wrong"),
        ("ConstMessage", "Verify failed: order.Total == 40\n  the total is wrong"),
        ("LocalMessage", "Verify failed: order.Total == 40\n  the total is wrong"),
        ("CheckPlainMessage", "Check failed: order.Total == 40\n  the total is wrong"),
        ("CheckWithoutScope", "Check failed: order.Total == 40"),
        ("ThrowsNothing", "Throws failed: () => order.ToString()\n  expected InvalidOperationException\n  no exception was thrown"),
        ("ThrowsOther", "Throws failed: () => throw new FormatException(\"bad digit\")\n  expected InvalidOperationException\n  it threw System.FormatException: bad digit"),
        ("SingleOfTwo", "Single failed: order.Lines\n  expected one item, but found 2: [1, 2]"),
        ("SingleMatchNone", "Single failed: order.Lines, line => line > 5\n  expected one match, but found 0"),
        ("IsWrongType", "Is failed: boxed\n  expected Int32, but it was String"),
        ("IsExactlyBaseType", "IsExactly failed: boxed\n  expected exactly Object, but it was String"),
        ("IsExactlyBoxedValue", "IsExactly failed: boxedNumber\n  expected exactly Int64, but it was Int32"),
        ("NotNullReference", "NotNull failed: missing"),
        ("NotNullValue", "NotNull failed: noCount"),
        ("ThrowsBlock", "Throws failed: () => { order.ToString(); }\n  expected InvalidOperationException\n  no exception was thrown"),
    ];

    [VerifyTest]
    [RowSource(nameof(Calls))]
    public Task Each_call_reports_its_text_file_and_line(string method, string expected) => OutsideTheRunnersScope(() =>
    {
        var failure = Fail(method);

        Assert.Equal(expected + $"\n  at Shapes.cs:{LineOf(method)}", failure.Message);
    });

    [VerifyTest]
    public void No_call_gets_an_interceptor_with_tier_3_off_or_on()
    {
        foreach (var rewrite in new bool?[] { false, null })
        {
            var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _, rewrite);

            Assert.Null(Assert.Single(result.Results).Exception);
            Assert.Empty(result.GeneratedTrees);
        }
    }

    [VerifyTest]
    public void A_check_in_a_scope_is_reported_when_the_scope_ends()
    {
        var scope = VerifyScope.Begin();
        Cases.Value.GetMethod("CheckWithoutScope")!.Invoke(null, null);

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Equal($"1 check failed\n\nCheck failed: order.Total == 40\n  at Shapes.cs:{LineOf("CheckWithoutScope")}", failure.Message);
    }

    [VerifyTest]
    public void A_multi_line_call_reports_the_line_where_it_starts()
    {
        var failure = Fail("MultiLine");

        Assert.EndsWith($"\n  at Shapes.cs:{LineOf("MultiLine")}", failure.Message);
    }

    [VerifyTest]
    public void An_operand_on_several_lines_is_shown_as_written()
    {
        var failure = Fail("MultiLineOperand");

        Assert.Equal($"Verify failed: present == @\"y\nz\"\n  at Shapes.cs:{LineOf("MultiLineOperand")}", failure.Message);
    }

    [VerifyTest]
    public void Throws_with_a_type_parameter_names_the_type_at_run_time()
    {
        var failure = Fail("ThrowsTypeParameter");

        var line = Array.FindIndex(Source.Split('\n'), line => line.Contains("Throws<TException>", StringComparison.Ordinal)) + 1;
        Assert.Equal($"Throws failed: () => {{ }}\n  expected InvalidOperationException\n  no exception was thrown\n  at Shapes.cs:{line}", failure.Message);
    }

    [VerifyTest]
    public async Task ThrowsAsync_reports_its_text_file_and_line()
    {
        var task = (Task)Cases.Value.GetMethod("ThrowsAsyncNothing")!.Invoke(null, null)!;

        var failure = await Assert.ThrowsAsync<VerifyException>(() => task);

        Assert.Equal(
            $"ThrowsAsync failed: () => Task.Delay(1)\n  expected TimeoutException\n  no exception was thrown\n  at Shapes.cs:{LineOf("ThrowsAsyncNothing")}",
            failure.Message);
    }

    [VerifyTest]
    public async Task Passing_calls_do_not_throw_or_format_the_message()
    {
        Assert.Equal("expected", Cases.Value.GetMethod("Passes")!.Invoke(null, null));
        Assert.Equal("slow", await (Task<string>)Cases.Value.GetMethod("PassesAsync")!.Invoke(null, null)!);
    }

    [VerifyTest]
    public void Single_Is_IsExactly_and_NotNull_return_what_they_checked()
    {
        Assert.Equal("2 text text 7 1 4 z", Cases.Value.GetMethod("PassesWithValues")!.Invoke(null, null));
    }

    [VerifyTest]
    public void Each_file_with_a_VerifyEquivalent_call_gets_one_interceptor_file()
    {
        var first = """
            using static VerificationGlue.VerifySyntax;
            static class First { static void M() { VerifyEquivalent(1, 1); CheckEquivalent(2, 2); Verify(1 + 1 == 2); } }
            """;
        var second = """
            using static VerificationGlue.VerifySyntax;
            static class Second { static void M() => VerifyEquivalent("a", "a"); }
            """;
        var compilation = GeneratorHarness.Compilation(
            (Path, Source), ("/repo/Project/First.cs", first), ("/repo/Project/Second.cs", second), ("/repo/Project/None.cs", "class None { }"));

        var result = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _);

        Assert.Equal(
            ["First.Interceptors.g.cs", "Second.Interceptors.g.cs"],
            result.GeneratedTrees.Select(tree => System.IO.Path.GetFileName(tree.FilePath)).Select(name => Regex.Replace(name, @"\.[0-9a-f]{8}\.", ".")).Order());
        var interceptors = result.GeneratedTrees.Single(tree => tree.FilePath.Contains("First.", StringComparison.Ordinal)).ToString();
        Assert.Equal(2, interceptors.Split("[global::System.Runtime.CompilerServices.InterceptsLocation(").Length - 1);
    }

    [VerifyTest]
    public void A_method_of_another_type_named_Verify_is_not_intercepted()
    {
        var source = """
            static class Mine
            {
                static void Verify(bool condition) { }
                static void M() => Verify(false);
            }
            """;

        var result = GeneratorHarness.Run(new VerificationGlueGenerator(), source);

        Assert.Empty(result.GeneratedTrees);
    }

    private const string LambdaSource = """
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public static partial class Lambdas
        {
            [VerificationGlue.Verify]
            public static void M(int count)
            {
                Verify(() => count == 3);
                Check(() => count == 3, "the count is wrong");
            }
        }
        """;

    [VerifyTest]
    public void A_lambda_condition_is_a_build_error_and_gets_no_interceptor()
    {
        var compilation = GeneratorHarness.Compilation((Path, LambdaSource));

        var result = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _, rewrite: false);

        Assert.Equal(["CS1660", "CS1660"], Errors(compilation));
        Assert.Null(Assert.Single(result.Results).Exception);
        Assert.Empty(result.GeneratedTrees);
    }

    [VerifyTest]
    public void A_tier_3_copy_keeps_a_lambda_call_as_written_and_it_stays_a_build_error()
    {
        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, LambdaSource)), new VerificationGlueGenerator(), out var output, rewrite: true);

        Assert.Null(Assert.Single(result.Results).Exception);
        var copy = Assert.Single(result.GeneratedTrees).ToString();
        Assert.Contains("Verify(() => count == 3);", copy, StringComparison.Ordinal);
        Assert.Contains("Check(() => count == 3, \"the count is wrong\");", copy, StringComparison.Ordinal);
        Assert.DoesNotContain("VerifyFailure", copy, StringComparison.Ordinal);
        Assert.NotEmpty(Errors(output));
        Assert.All(Errors(output), id => Assert.Equal("CS1660", id));
    }

    private static IEnumerable<string> Errors(Microsoft.CodeAnalysis.Compilation compilation) =>
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Id);

    [VerifyTest]
    [Row("/repo/Project/Tests/A.cs", "/repo/Project/", "Tests/A.cs")]
    [Row("/repo/Project/Tests/A.cs", "/repo/Project", "Tests/A.cs")]
    [Row(@"C:\repo\Project\Tests\A.cs", @"C:\repo\Project\", "Tests/A.cs")]
    [Row("/elsewhere/Shared/A.cs", "/repo/Project/", "A.cs")]
    [Row("/repo/Project/A.cs", "", "A.cs")]
    public void Paths_are_relative_to_the_project(string path, string projectDirectory, string expected)
    {
        Assert.Equal(expected, GeneratedFiles.DisplayPath(path, projectDirectory));
    }

    // VerificationGlue.Tests runs each test inside a VerifyScope, and CheckWithoutScope needs none.
    // The body runs without the execution context, so it starts with no scope.
    private static Task OutsideTheRunnersScope(Action body)
    {
        using (ExecutionContext.SuppressFlow())
        {
            return Task.Run(body);
        }
    }

    private static VerifyException Fail(string method)
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => Cases.Value.GetMethod(method)!.Invoke(null, null));
        return Assert.IsType<VerifyException>(thrown.InnerException);
    }

    private static int LineOf(string method)
    {
        var lines = Source.Split('\n');
        return Array.FindIndex(lines, line => line.Contains($" {method}()", StringComparison.Ordinal)) + 1;
    }
}
