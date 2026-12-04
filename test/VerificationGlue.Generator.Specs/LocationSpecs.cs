using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// The file and line that the compiler passes to each check. A tier 3 copy keeps its own location,
/// the path from the project directory. A call that passes its own file or line gets no rewrite, so
/// its failure names what it passed.
/// </summary>
public class LocationSpecs
{
    private const string Path = "/repo/Project/Tests/Location.cs";

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public static partial class LocationCases
        {
            public static void Plain(int x) => Verify(x > 0);

            public static void Forwarded(int x) => Verify(x > 0, file: "/elsewhere/Helpers/OrderChecks.cs", line: 12);

            public static void ForwardedCheck(int x) => Check(x > 0, line: 5);

            public static void ForwardedThrows() => Throws<InvalidOperationException>(() => { }, file: "/elsewhere/Helpers/OrderChecks.cs", line: 14);

            public static void ForwardedSingle(List<int> items) => Single(items, n => n > 0, file: "/elsewhere/Helpers/OrderChecks.cs", line: 16);

            [Verify]
            public static void PlainInCopy(int x)
            {
                Verify(x > 0);
            }

            [Verify]
            public static void ForwardedInCopy(int x)
            {
                Verify(x > 0, file: "/elsewhere/Helpers/OrderChecks.cs", line: 12);
            }
        }
        """;

    private static readonly Lazy<Type> Direct = new(() => GeneratorHarness.Load((Path, Source)).GetType("Sample.LocationCases", throwOnError: true)!);

    private static readonly Lazy<Type> Tier3 = new(() => GeneratorHarness.Load(rewrite: true, (Path, Source)).GetType("Sample.LocationCases", throwOnError: true)!);

    [VerifyTest]
    public void A_call_outside_a_copy_names_its_file_and_line()
    {
        var failure = Throw(Direct.Value, "Plain", 0);

        Assert.Equal($"Verify failed: x > 0\n  at Location.cs:{LineOf("Plain(int x)")}", failure.Message);
    }

    [VerifyTest]
    public void A_call_with_a_file_or_line_reports_them()
    {
        Assert.Equal("Verify failed: x > 0\n  at OrderChecks.cs:12", Throw(Direct.Value, "Forwarded", 0).Message);
        var scope = VerifyScope.Begin();
        Direct.Value.GetMethod("ForwardedCheck")!.Invoke(null, [0]);
        Assert.Equal("1 check failed\n\nCheck failed: x > 0\n  at Location.cs:5", Assert.Throws<VerifyException>(scope.Dispose).Message);
        Assert.Equal(
            "Throws failed: () => { }\n  expected InvalidOperationException\n  no exception was thrown\n  at OrderChecks.cs:14",
            Throw(Direct.Value, "ForwardedThrows", null).Message);
        Assert.Equal(
            "Single failed: items, n => n > 0\n  expected one match, but found 0\n  at OrderChecks.cs:16",
            Throw(Direct.Value, "ForwardedSingle", new List<int>()).Message);
    }

    [VerifyTest]
    public void A_copy_rewrites_a_call_and_keeps_a_call_with_its_own_location()
    {
        var rewritten = Throw(Tier3.Value, "PlainInCopy__Verified", 0);
        var kept = Throw(Tier3.Value, "ForwardedInCopy__Verified", 0);

        Assert.Equal($"Verify failed: x > 0\n  x → 0\n  at Tests/Location.cs:{LineOf("    Verify(x > 0);")}", rewritten.Message);
        Assert.Equal("Verify failed: x > 0\n  at OrderChecks.cs:12", kept.Message);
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
