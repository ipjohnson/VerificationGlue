using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// <c>Fail</c>, where the library method gives the file name from caller info.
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
        }
        """;

    private static readonly Lazy<Type> Direct = new(() => GeneratorHarness.Load((Path, Source)).GetType("Sample.FailCases", throwOnError: true)!);

    public static IEnumerable<(string Method, string? Argument, string Call, string Expected)> DirectCases =>
    [
        ("Statement", null, "Fail(\"no order has id 7\")", "Fail: no order has id 7"),
        ("Discount", "unknown", "throw Fail($\"no discount", "Fail: no discount for unknown"),
        ("Rate", "unknown", "throw Fail(\"no rate", "Fail: no rate for unknown"),
        ("MultiLine", null, "MultiLine() => Fail(", "Fail: split over lines"),
        ("Qualified", null, "VerifySyntax.Fail(\"qualified\")", "Fail: qualified"),
    ];

    [VerifyTest]
    [RowSource(nameof(DirectCases))]
    public void Fail_reports_its_message_file_and_line(string method, string? argument, string call, string expected)
    {
        var failure = Throw(Direct.Value, method, argument);

        Assert.Equal($"{expected}\n  at Fail.cs:{LineOf(call)}", failure.Message);
    }

    [VerifyTest]
    public void A_method_that_ends_in_Fail_returns_its_value_on_the_other_path()
    {
        Assert.Equal(1, Direct.Value.GetMethod("Discount")!.Invoke(null, ["gold"]));
        Assert.Equal(1, Direct.Value.GetMethod("Rate")!.Invoke(null, ["gold"]));
    }

    [VerifyTest]
    public void Fail_with_a_file_and_line_reports_them()
    {
        Assert.Equal("Fail: from a helper\n  at OrderChecks.cs:12", Throw(Direct.Value, "Forwarded", null).Message);
        Assert.Equal("Fail: line by name\n  at Fail.cs:5", Throw(Direct.Value, "LineByName", null).Message);
    }

    [VerifyTest]
    public void No_Fail_call_gets_an_interceptor()
    {
        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _);

        Assert.Empty(result.GeneratedTrees);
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
