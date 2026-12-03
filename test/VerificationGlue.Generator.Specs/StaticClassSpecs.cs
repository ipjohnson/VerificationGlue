using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// Tier 3 copies in a static class whose conditions read its private static members and those of a
/// nested static class. <c>Run</c> calls each method directly, so the redirect runs its copy.
/// </summary>
public class StaticClassSpecs
{
    private const string Path = "/repo/Project/Tests/Statics.cs";

    private const string Source = """
        using System.Linq;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public sealed record Token(string Text);

        public static partial class Tests
        {
            private static readonly Token[] Tokens = [new("a"), new("b")];
            private static int Limit => 3;
            private static int Twice(int value) => value * 2;

            public static void Run(string method)
            {
                switch (method)
                {
                    case "VerifyPasses": VerifyPasses(); break;
                    case "CheckPasses": CheckPasses(); break;
                    case "Field": Field(); break;
                    case "Property": Property(); break;
                    case "Method": Method(); break;
                    case "NestedField": NestedField(); break;
                    case "CheckFails": CheckFails(); break;
                }
            }

            [Verify]
            private static void VerifyPasses()
            {
                var count = 2;
                Verify(Tokens.Length == count);
                Verify(Limit == 3);
                Verify(Twice(count) == 4);
                Verify(string.Join(",", Tokens.Select(t => $"{t.Text}{Twice(count)}")) == "a4,b4");
                Verify(Nested.Secret == 9);
            }

            [Verify]
            private static void CheckPasses()
            {
                var count = 2;
                Check(Tokens.Length == count);
                Check(Limit == 3);
                Check(Twice(count) == 4);
                Check(string.Join(",", Tokens.Select(t => $"{t.Text}{Twice(count)}")) == "a4,b4");
                Check(Nested.Secret == 9);
            }

            [Verify]
            private static void Field()
            {
                Verify(Tokens.Length == 3); /*Field*/
            }

            [Verify]
            private static void Property()
            {
                var count = 4;
                Verify(count <= Limit); /*Property*/
            }

            [Verify]
            private static void Method()
            {
                var count = 2;
                Verify(Twice(count) == 5); /*Method*/
            }

            [Verify]
            private static void NestedField()
            {
                Verify(Nested.Secret == 8); /*NestedField*/
            }

            [Verify]
            private static void CheckFails()
            {
                var count = 2;
                Check(Twice(count) == Limit); /*CheckFails*/
            }

            public static class Nested
            {
                private static int secret = 9;

                public static int Secret => secret;
            }
        }
        """;

    private static readonly Lazy<Assembly> Compiled = new(() => GeneratorHarness.Load(rewrite: true, (Path, Source)));

    public static IEnumerable<(string Method, string Expected)> Messages =>
    [
        ("Field", "Verify failed: Tokens.Length == 3\n  Tokens.Length → 2\n  Tokens        → 2 items\n                    Token { Text = a }\n                    Token { Text = b }"),
        ("Property", "Verify failed: count <= Limit\n  count → 4\n  Limit → 3"),
        ("Method", "Verify failed: Twice(count) == 5\n  Twice(count) → 4\n  count        → 2"),
        ("NestedField", "Verify failed: Nested.Secret == 8\n  Nested.Secret → 9"),
    ];

    [VerifyTest]
    public void A_copy_that_reads_private_static_members_of_a_static_class_passes() => Invoke("VerifyPasses");

    [VerifyTest]
    public void A_check_in_a_copy_that_reads_private_static_members_of_a_static_class_passes() => InScope("CheckPasses");

    [VerifyTest]
    [RowSource(nameof(Messages))]
    public void A_failed_copy_in_a_static_class_lists_the_value_of_each_part(string method, string expected)
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => Invoke(method));

        Assert.Equal(expected + $"\n  at Tests/Statics.cs:{LineOf(method)}", Assert.IsType<VerifyException>(thrown.InnerException).Message);
    }

    [VerifyTest]
    public void A_failed_check_in_a_static_class_lists_the_value_of_each_part()
    {
        var failure = Assert.Throws<VerifyException>(() => InScope("CheckFails"));

        Assert.Equal(
            "1 check failed\n\nCheck failed: Twice(count) == Limit\n  Twice(count) → 4\n  count        → 2\n  Limit        → 3\n" +
            $"  at Tests/Statics.cs:{LineOf("CheckFails")}",
            failure.Message);
    }

    private static void Invoke(string method) =>
        Compiled.Value.GetType("Sample.Tests", throwOnError: true)!.GetMethod("Run")!.Invoke(null, [method]);

    private static void InScope(string method)
    {
        var scope = VerifyScope.Begin();
        try
        {
            Invoke(method);
        }
        finally
        {
            scope.Dispose();
        }
    }

    private static int LineOf(string method) =>
        Array.FindIndex(Source.Split('\n'), line => line.Contains($"/*{method}*/", StringComparison.Ordinal)) + 1;
}
