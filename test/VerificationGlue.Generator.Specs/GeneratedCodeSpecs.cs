using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Generator.Specs;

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
        var interceptors = Single(GenerateMessages("HelperMessages.cs", "Order.cs"), ".Redirects.g.cs");

        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Interceptors_for_the_helper_sample), interceptors.GetText(cancellationToken).ToString());
    }

    [VerifyTest]
    public void Interceptors_for_the_VerifyEquivalent_sample(CancellationToken cancellationToken)
    {
        var interceptors = Single(GenerateMessages("EquivalentMessages.cs"), ".Interceptors.g.cs");

        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Interceptors_for_the_VerifyEquivalent_sample), interceptors.GetText(cancellationToken).ToString());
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

    [VerifyTest]
    public void Rewritten_method_for_the_messages_sample(CancellationToken cancellationToken)
    {
        var result = GenerateMessagesSample();

        var copy = result.GeneratedTrees.Single(tree => tree.FilePath.Contains(".Tier3Messages.VerifyShipping.", StringComparison.Ordinal));
        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Rewritten_method_for_the_messages_sample), copy.GetText(cancellationToken).ToString());
    }

    [VerifyTest]
    public void Redirects_for_the_messages_sample(CancellationToken cancellationToken)
    {
        var result = GenerateMessagesSample();

        var redirects = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Redirects.g.cs", StringComparison.Ordinal));
        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Redirects_for_the_messages_sample), redirects.GetText(cancellationToken).ToString());
    }

    [VerifyTest]
    [Row("ThrowsExactly")]
    [Row("VerifyEquivalent")]
    [Row("CheckEquivalent")]
    public void A_verify_helper_named_like_a_VerifySyntax_method_still_gets_a_redirect(string name, CancellationToken cancellationToken)
    {
        var source = $$"""
            using VerificationGlue;
            using static VerificationGlue.VerifySyntax;

            public static partial class Helpers
            {
                [Verify]
                public static void {{name}}(int count) => Verify(count == 3);
            }

            public static class Caller
            {
                public static void Run() => Helpers.{{name}}(3);
            }
            """;
        var compilation = GeneratorHarness.Compilation((GeneratorHarness.ProjectDirectory + "Input.cs", source));

        var result = GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _, rewrite: true);

        var redirects = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Redirects.g.cs", StringComparison.Ordinal));
        Assert.Contains($"Helpers.{name}__Verified(", redirects.GetText(cancellationToken).ToString());
    }

    /// <summary>
    /// The tier 3 methods that <c>samples/Messages</c> held before the samples moved to fluent checks.
    /// <c>docs/guide/generated/rewritten-methods.md</c> shows their copy.
    /// </summary>
    private const string Tier3Messages = """
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Messages;

        /// <summary>
        /// Tier 3: <c>[Verify]</c> methods in a <c>partial</c> class, in a project that does not set
        /// <c>VerificationGlueRewrite</c> to false. A direct call runs the method's <c>__Verified</c> copy,
        /// whose message lists the captured values.
        /// </summary>
        public static partial class Tier3Messages
        {
            public static void Values() => VerifyShipping(new Order(7, 30, "standard"));

            public static void Skipped() => VerifyDiscount(new Order(7, 30, "standard"), code: null);

            public static void Because() => VerifyTotal(new Order(7, 30, "standard"));

            public static void Pattern() => VerifyShape(new Order(7, 30, "standard"));

            public static void Collection() => VerifyNoProblems(["flowchart/a: box differs", "pie/b: missing label"]);

            public static void Lazy() => VerifyNoTotals(new[] { 30, 45 }.Select(total => total * 2));

            #region message-tier3-values
            [Verify]
            public static void VerifyShipping(Order order)
            {
                Verify(order.Shipping.StartsWith("express") && order.Lines.Count < 3);
            }
            #endregion

            #region message-tier3-skipped
            [Verify]
            public static void VerifyDiscount(Order order, string? code)
            {
                Verify(code != null && code.Length == 6 || order.Total > 100);
            }
            #endregion

            #region message-tier3-because
            [Verify]
            public static void VerifyTotal(Order order)
            {
                Verify(order.Total - Discount(order) == 25).Because("orders over 20 get 10 off");
            }
            #endregion

            #region message-tier3-pattern
            [Verify]
            public static void VerifyShape(Order order)
            {
                Verify(order is { Total: > 50, Shipping: "express" });
            }
            #endregion

            #region message-tier3-collection
            [Verify]
            public static void VerifyNoProblems(List<string> problems)
            {
                Verify(problems.Count == 0);
            }
            #endregion

            #region message-tier3-lazy
            [Verify]
            public static void VerifyNoTotals(IEnumerable<int> totals)
            {
                Verify(totals.Count() == 0);
            }
            #endregion

            private static int Discount(Order order) => order.Total > 20 ? 0 : 10;
        }

        """;

    private static Microsoft.CodeAnalysis.GeneratorDriverRunResult GenerateMessagesSample()
    {
        var messages = Path.Combine(RepositoryRoot(), "samples", "Messages");
        var compilation = GeneratorHarness.Compilation(
            (GeneratorHarness.ProjectDirectory + "Tier3Messages.cs", Tier3Messages),
            (GeneratorHarness.ProjectDirectory + "Order.cs", File.ReadAllText(Path.Combine(messages, "Order.cs"))),
            ("/repo/Project/ImplicitUsings.cs", "global using System; global using System.Collections.Generic;"));

        return GeneratorHarness.Generate(compilation, new VerificationGlueGenerator(), out _, rewrite: true);
    }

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
