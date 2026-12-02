using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// Tier 3 is on when the project does not set <c>VerificationGlueRewrite</c>, and off when it sets it
/// to false.
/// </summary>
public class RewriteDefaultSpecs
{
    private const string Path = "/repo/Project/Tests/Checks.cs";

    private const string Source = """
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public static partial class Checks
        {
            [Verify]
            public static void VerifyTotal(int total)
            {
                Verify(total == 40);
            }

            public static void Run() => VerifyTotal(30);
        }
        """;

    [VerifyTest]
    public void Without_the_property_an_eligible_method_gets_a_copy_and_a_failure_lists_values()
    {
        var checks = Load(rewrite: null);

        Assert.NotNull(checks.GetMethod("VerifyTotal__Verified"));
        Assert.StartsWith("Verify failed: total == 40\n  total → 30\n", Run(checks).Message);
    }

    [VerifyTest]
    public void With_the_property_false_an_eligible_method_gets_no_copy_and_a_failure_gives_the_tier_2_message()
    {
        var checks = Load(rewrite: false);

        Assert.Null(checks.GetMethod("VerifyTotal__Verified"));
        Assert.StartsWith("Verify failed: total == 40\n  expected total to equal 40\n", Run(checks).Message);
    }

    [VerifyTest]
    public void Without_the_property_the_generator_writes_the_copy_it_writes_with_true()
    {
        var compilation = GeneratorHarness.Compilation((Path, Source));

        var unset = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _, rewrite: null);
        var on = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _, rewrite: true);
        var off = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _, rewrite: false);

        Assert.Equal(Texts(on), Texts(unset));
        Assert.Single(Copies(unset));
        Assert.Empty(Copies(off));

        static string[] Copies(Microsoft.CodeAnalysis.GeneratorDriverRunResult result) =>
            [.. result.GeneratedTrees.Where(tree => tree.FilePath.EndsWith(".Verified.g.cs", StringComparison.Ordinal)).Select(tree => tree.FilePath)];

        static string[] Texts(Microsoft.CodeAnalysis.GeneratorDriverRunResult result) =>
            [.. result.GeneratedTrees.Select(tree => tree.ToString())];
    }

    private static Type Load(bool? rewrite) =>
        GeneratorHarness.Load(rewrite, (Path, Source)).GetType("Sample.Checks", throwOnError: true)!;

    private static VerifyException Run(Type checks)
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => checks.GetMethod("Run")!.Invoke(null, []));
        return Assert.IsType<VerifyException>(thrown.InnerException);
    }
}
