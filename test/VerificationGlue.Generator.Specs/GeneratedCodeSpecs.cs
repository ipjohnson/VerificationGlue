using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Generator.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of generated code for real sample files. <c>docs/guide/generated/interceptors.md</c>
/// shows these snapshots.
/// </summary>
public class GeneratedCodeSpecs
{
    [VerifyTest]
    public void No_interceptor_for_the_xunit_sample()
    {
        var samples = Path.Combine(RepositoryRoot(), "samples");
        var compilation = GeneratorHarness.Compilation(
            (GeneratorHarness.ProjectDirectory + "OrderTests.cs", File.ReadAllText(Path.Combine(samples, "VerifyInXunit", "OrderTests.cs"))),
            ("/repo/Shop/Shop.cs", File.ReadAllText(Path.Combine(samples, "Shop", "Shop.cs"))),
            ("/repo/Project/ImplicitUsings.cs", "global using System; global using System.Threading.Tasks;"));

        var result = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _);

        Assert.Empty(result.GeneratedTrees);
    }

    [VerifyTest]
    public void Interceptors_for_the_helper_sample(CancellationToken cancellationToken)
    {
        var interceptors = Single(GenerateMessages("HelperMessages.cs", "Order.cs"), ".Helpers.g.cs");

        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Interceptors_for_the_helper_sample), interceptors.GetText(cancellationToken).ToString());
    }

    [VerifyTest]
    public void No_interceptor_for_the_VerifyEquivalent_sample(CancellationToken cancellationToken)
    {
        var result = GenerateMessages("EquivalentMessages.cs");

        var registrations = Assert.Single(result.GeneratedTrees);
        Assert.EndsWith(RegistrationEmitter.HintName, registrations.FilePath, StringComparison.Ordinal);
        Assert.DoesNotContain("InterceptsLocation", registrations.GetText(cancellationToken).ToString());
    }

    [VerifyTest]
    [Row("ThrowsExactly")]
    [Row("VerifyEquivalent")]
    [Row("CheckEquivalent")]
    public void A_verify_helper_named_like_a_VerifySyntax_method_still_gets_an_interceptor(string name, CancellationToken cancellationToken)
    {
        var source = $$"""
            using VerificationGlue;

            public static class Helpers
            {
                [VerifyHelper]
                public static void {{name}}(int count) { }
            }

            public static class Caller
            {
                public static void Run() => Helpers.{{name}}(3);
            }
            """;
        var compilation = GeneratorHarness.Compilation((GeneratorHarness.ProjectDirectory + "Input.cs", source));

        var result = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _);

        var interceptors = Single(result, ".Helpers.g.cs").GetText(cancellationToken).ToString();
        Assert.Contains($"global::Helpers.{name}(p0)", interceptors);
        Assert.Contains("VerifyHelperCall.Enter(", interceptors);
        Assert.DoesNotContain(result.GeneratedTrees, tree => tree.FilePath.EndsWith(".Interceptors.g.cs", StringComparison.Ordinal));
    }

    private static Microsoft.CodeAnalysis.GeneratorDriverRunResult GenerateMessages(params string[] files)
    {
        var messages = Path.Combine(RepositoryRoot(), "samples", "Messages");
        var compilation = GeneratorHarness.Compilation(
            [
                .. files.Select(file => (GeneratorHarness.ProjectDirectory + file, File.ReadAllText(Path.Combine(messages, file)))),
                ("/repo/Project/ImplicitUsings.cs", "global using System; global using System.Collections.Generic; global using System.Threading.Tasks;"),
            ]);

        return GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _);
    }

    private static Microsoft.CodeAnalysis.SyntaxTree Single(Microsoft.CodeAnalysis.GeneratorDriverRunResult result, string suffix) =>
        result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(suffix, StringComparison.Ordinal));

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VerificationGlue.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"No VerificationGlue.slnx above {AppContext.BaseDirectory}.");
    }
}
