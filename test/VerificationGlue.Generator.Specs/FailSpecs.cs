using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// <c>Fail</c> at tier 2, where an interceptor gives the path from the project directory, and in a
/// tier 3 copy, where no interceptor reaches the call.
/// </summary>
public class FailSpecs
{
    private const string Path = "/repo/Project/Tests/Fail.cs";

    private const string Source = """
        using System;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public static partial class FailCases
        {
            public static void Statement() => Fail("no order has id 7");

            public static int Discount(string code)
            {
                if (code == "gold")
                {
                    return 1;
                }

                throw Fail($"no discount for {code}");
            }

            public static int Rate(string code) => code switch { "gold" => 1, _ => throw Fail("no rate for " + code) };

            public static void MultiLine() => Fail(
                "split over lines");

            public static void Forwarded() => Fail("from a helper", "/elsewhere/Helpers/OrderChecks.cs", 12);

            public static void LineByName() => Fail("line by name", line: 5);

            public static void Qualified() => VerifySyntax.Fail("qualified");

            [Verify]
            public static int DiscountInCopy(string code)
            {
                if (code == "gold")
                {
                    return 1;
                }

                throw Fail($"no copied discount for {code}");
            }

            [Verify]
            public static void StatementInCopy(int x)
            {
                Verify(x > 0);
                Fail("reached the end of the copy");
            }

            [Verify]
            public static void ForwardedInCopy() => Fail("forwarded in a copy", "/elsewhere/Helpers/OrderChecks.cs", 12);
        }
        """;

    private static readonly Lazy<Type> Tier2 = new(() => GeneratorHarness.Load((Path, Source)).GetType("Sample.FailCases", throwOnError: true)!);

    private static readonly Lazy<Type> Tier3 = new(() => GeneratorHarness.Load(rewrite: true, (Path, Source)).GetType("Sample.FailCases", throwOnError: true)!);

    public static IEnumerable<(string Method, string? Argument, string Call, string Expected)> Tier2Cases =>
    [
        ("Statement", null, "Fail(\"no order has id 7\")", "Fail: no order has id 7"),
        ("Discount", "unknown", "throw Fail($\"no discount", "Fail: no discount for unknown"),
        ("Rate", "unknown", "throw Fail(\"no rate", "Fail: no rate for unknown"),
        ("MultiLine", null, "MultiLine() => Fail(", "Fail: split over lines"),
        ("Qualified", null, "VerifySyntax.Fail(\"qualified\")", "Fail: qualified"),
    ];

    [VerifyTest]
    [RowSource(nameof(Tier2Cases))]
    public void Fail_reports_its_message_and_the_path_from_the_project(string method, string? argument, string call, string expected)
    {
        var failure = Throw(Tier2.Value, method, argument);

        Assert.Equal($"{expected}\n  at Tests/Fail.cs:{LineOf(call)}", failure.Message);
    }

    [VerifyTest]
    public void A_method_that_ends_in_Fail_returns_its_value_on_the_other_path()
    {
        Assert.Equal(1, Tier2.Value.GetMethod("Discount")!.Invoke(null, ["gold"]));
        Assert.Equal(1, Tier2.Value.GetMethod("Rate")!.Invoke(null, ["gold"]));
    }

    [VerifyTest]
    public void Fail_with_a_file_and_line_reports_them_and_is_not_intercepted()
    {
        Assert.Equal("Fail: from a helper\n  at OrderChecks.cs:12", Throw(Tier2.Value, "Forwarded", null).Message);
        Assert.Equal("Fail: line by name\n  at Fail.cs:5", Throw(Tier2.Value, "LineByName", null).Message);

        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _);
        var interceptors = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Interceptors.g.cs", StringComparison.Ordinal)).ToString();
        Assert.DoesNotContain($"Fail_{LineOf("Forwarded() => Fail(")}_", interceptors);
        Assert.DoesNotContain($"Fail_{LineOf("LineByName() => Fail(")}_", interceptors);
        Assert.Contains($"Fail_{LineOf("Statement() => Fail(")}_", interceptors);
    }

    public static IEnumerable<(string Method, object? Argument, string Call, string Expected)> Tier3Cases =>
    [
        ("DiscountInCopy", "unknown", "throw Fail($\"no copied discount", "Fail: no copied discount for unknown\n  at Tests/Fail.cs:"),
        ("StatementInCopy", 1, "Fail(\"reached the end of the copy\")", "Fail: reached the end of the copy\n  at Tests/Fail.cs:"),
        ("ForwardedInCopy", null, "", "Fail: forwarded in a copy\n  at OrderChecks.cs:12"),
    ];

    [VerifyTest]
    [RowSource(nameof(Tier3Cases))]
    public void Fail_in_a_copy_reports_its_message_file_and_line(string method, object? argument, string call, string expected)
    {
        var failure = Throw(Tier3.Value, method + "__Verified", argument);

        Assert.Equal(call.Length == 0 ? expected : expected + LineOf(call), failure.Message);
    }

    [VerifyTest]
    public void A_copy_that_ends_in_Fail_returns_its_value_on_the_other_path()
    {
        Assert.Equal(1, Tier3.Value.GetMethod("DiscountInCopy__Verified")!.Invoke(null, ["gold"]));
    }

    private static VerifyException Throw(Type cases, string method, object? argument)
    {
        var target = cases.GetMethod(method)!;
        object?[] arguments = target.GetParameters().Length == 0 ? [] : [argument];
        var thrown = Assert.Throws<TargetInvocationException>(() => target.Invoke(null, arguments));
        return Assert.IsType<VerifyException>(thrown.InnerException);
    }

    private static int LineOf(string text) => Array.FindIndex(Source.Split('\n'), line => line.Contains(text, StringComparison.Ordinal)) + 1;
}
