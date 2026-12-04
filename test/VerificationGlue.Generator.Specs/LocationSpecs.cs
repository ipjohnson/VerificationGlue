using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// The file and line that the compiler passes to each check. An interceptor and a tier 3 copy keep
/// their own location, the path from the project directory. A call that passes its own file or line
/// gets no interceptor and no rewrite, so its failure names what it passed.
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

    private static readonly Lazy<Type> Tier2 = new(() => GeneratorHarness.Load((Path, Source)).GetType("Sample.LocationCases", throwOnError: true)!);

    private static readonly Lazy<Type> Tier3 = new(() => GeneratorHarness.Load(rewrite: true, (Path, Source)).GetType("Sample.LocationCases", throwOnError: true)!);

    [VerifyTest]
    public void An_intercepted_call_names_the_path_from_the_project()
    {
        var failure = Throw(Tier2.Value, "Plain", 0);

        Assert.Equal($"Verify failed: x > 0\n  expected x to be greater than 0\n  at Tests/Location.cs:{LineOf("Plain(int x)")}", failure.Message);
    }

    [VerifyTest]
    public void A_call_with_a_file_or_line_reports_them_and_is_not_intercepted()
    {
        Assert.Equal("Verify failed: x > 0\n  at OrderChecks.cs:12", Throw(Tier2.Value, "Forwarded", 0).Message);
        var scope = VerifyScope.Begin();
        Tier2.Value.GetMethod("ForwardedCheck")!.Invoke(null, [0]);
        Assert.Equal("1 check failed\n\nCheck failed: x > 0\n  at Location.cs:5", Assert.Throws<VerifyException>(scope.Dispose).Message);
        Assert.Equal(
            "Throws failed: () => { }\n  expected InvalidOperationException\n  no exception was thrown\n  at OrderChecks.cs:14",
            Throw(Tier2.Value, "ForwardedThrows", null).Message);
        Assert.Equal(
            "Single failed: items, n => n > 0\n  expected one match, but found 0\n  at OrderChecks.cs:16",
            Throw(Tier2.Value, "ForwardedSingle", new List<int>()).Message);

        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _);
        var interceptors = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Interceptors.g.cs", StringComparison.Ordinal)).ToString();
        Assert.Contains($"Verify_{LineOf("Plain(int x)")}_", interceptors);
        Assert.DoesNotContain($"Verify_{LineOf("Forwarded(int x)")}_", interceptors);
        Assert.DoesNotContain($"Check_{LineOf("ForwardedCheck(int x)")}_", interceptors);
        Assert.DoesNotContain($"Throws_{LineOf("ForwardedThrows()")}_", interceptors);
        Assert.DoesNotContain($"Single_{LineOf("ForwardedSingle(")}_", interceptors);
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
