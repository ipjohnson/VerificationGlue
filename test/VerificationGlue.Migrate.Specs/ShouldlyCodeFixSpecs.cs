using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Migrate.Analyzers;
using VerificationGlue.Migrate.CodeFixes;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Migrate.Specs;

public class ShouldlyCodeFixSpecs
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using Shouldly;
        using VerificationGlue.Fluent;
        using static VerificationGlue.VerifySyntax;

        """;

    [VerifyTest]
    [Row("var total = 40; total.ShouldBe(40);", "var total = 40; total.Should().Be(40);")]
    [Row("var total = 40; total.ShouldBe(40, \"a refund restores it\");", "var total = 40; total.Should().Be(40, \"a refund restores it\");")]
    [Row("var total = 40; total.ShouldBe(40, customMessage: \"why\");", "var total = 40; total.Should().Be(40, \"why\");")]
    [Row("var total = 40; total.ShouldBe(40, (string?)null);", "var total = 40; total.Should().Be(40);")]
    [Row("short count = 3; count.ShouldBe((short)3);", "short count = 3; count.Should().Be((short)3);")]
    [Row("int? maybe = 3; maybe.ShouldBe(3);", "int? maybe = 3; maybe.Should().Be(3);")]
    [Row("var name = \"order\"; name.ShouldBe(\"order\");", "var name = \"order\"; name.Should().Be(\"order\");")]
    [Row("var day = DayOfWeek.Monday; day.ShouldBe(DayOfWeek.Monday);", "var day = DayOfWeek.Monday; day.Should().Be(DayOfWeek.Monday);")]
    [Row("var line = new Line(\"A\", 1); line.ShouldBe(new Line(\"A\", 1));", "var line = new Line(\"A\", 1); line.Should().Be(new Line(\"A\", 1));")]
    [Row("var total = 40; total.ShouldNotBe(41);", "var total = 40; total.Should().NotBe(41);")]
    [Row("var lines = new List<int> { 1 }; lines.ShouldBe(new List<int> { 1 });", "var lines = new List<int> { 1 }; lines.Should().Equal(new List<int> { 1 });")]
    [Row("var lines = new List<int> { 1 }; lines.ShouldBe(new[] { 1 });", "var lines = new List<int> { 1 }; lines.Should().Equal(new[] { 1 });")]
    [Row("var lines = new List<int> { 1 }; lines.ShouldBe(new[] { 1 }, ignoreOrder: false);", "var lines = new List<int> { 1 }; lines.Should().Equal(new[] { 1 });")]
    [Row("var set = new HashSet<int> { 1 }; set.ShouldBe(new HashSet<int> { 1 });", "var set = new HashSet<int> { 1 }; set.Should().Equal(new HashSet<int> { 1 });")]
    [Row("double tax = 4; tax.ShouldBe(4.0, 0.01);", "double tax = 4; tax.Should().BeApproximately(4.0, 0.01);")]
    [Row("decimal tax = 4; tax.ShouldBe(4m, 0.01m);", "decimal tax = 4; tax.Should().BeApproximately(4m, 0.01m);")]
    [Row("string? none = null; none.ShouldBeNull();", "string? none = null; none.Should().BeNull();")]
    [Row("int? maybe = null; maybe.ShouldBeNull();", "int? maybe = null; maybe.Should().BeNull();")]
    [Row("int? maybe = 1; maybe.ShouldNotBeNull();", "int? maybe = 1; maybe.Should().NotBeNull();")]
    [Row("long? maybe = null; maybe.ShouldBeNull();", "long? maybe = null; maybe.Should().BeNull();")]
    [Row("bool? flag = null; flag.ShouldBeNull();", "bool? flag = null; flag.Should().BeNull();")]
    [Row("bool? flag = true; flag.ShouldNotBeNull();", "bool? flag = true; flag.Should().NotBeNull();")]
    [Row("var line = new Line(\"A\", 1); line.ShouldNotBeNull();", "var line = new Line(\"A\", 1); line.Should().NotBeNull();")]
    [Row("var paid = true; paid.ShouldBeTrue();", "var paid = true; paid.Should().BeTrue();")]
    [Row("var paid = false; paid.ShouldBeFalse(\"not yet\");", "var paid = false; paid.Should().BeFalse(\"not yet\");")]
    [Row("var total = 40; total.ShouldBeGreaterThan(1);", "var total = 40; total.Should().BeGreaterThan(1);")]
    [Row("var total = 40; total.ShouldBeGreaterThanOrEqualTo(40);", "var total = 40; total.Should().BeGreaterThanOrEqualTo(40);")]
    [Row("var total = 40; total.ShouldBeLessThan(41);", "var total = 40; total.Should().BeLessThan(41);")]
    [Row("var total = 40; total.ShouldBeLessThanOrEqualTo(40);", "var total = 40; total.Should().BeLessThanOrEqualTo(40);")]
    [Row("var total = 40; total.ShouldBeInRange(1, 100);", "var total = 40; total.Should().BeInRange(1, 100);")]
    [Row("var placed = DateTime.Now; placed.ShouldBeGreaterThan(DateTime.MinValue);", "var placed = DateTime.Now; placed.Should().BeGreaterThan(DateTime.MinValue);")]
    [Row("var placed = DateTime.Now; placed.ShouldBeInRange(DateTime.MinValue, DateTime.MaxValue);", "var placed = DateTime.Now; placed.Should().BeInRange(DateTime.MinValue, DateTime.MaxValue);")]
    [Row("var wait = TimeSpan.Zero; wait.ShouldBeLessThanOrEqualTo(TimeSpan.Zero);", "var wait = TimeSpan.Zero; wait.Should().BeLessThanOrEqualTo(TimeSpan.Zero);")]
    [Row("var total = 40; total.ShouldBePositive();", "var total = 40; total.Should().BePositive();")]
    [Row("var total = -1; total.ShouldBeNegative();", "var total = -1; total.Should().BeNegative();")]
    [Row("var line = new Line(\"A\", 1); line.ShouldBeSameAs(line);", "var line = new Line(\"A\", 1); line.Should().BeSameAs(line);")]
    [Row("var line = new Line(\"A\", 1); line.ShouldNotBeSameAs(new Line(\"A\", 1));", "var line = new Line(\"A\", 1); line.Should().NotBeSameAs(new Line(\"A\", 1));")]
    [Row("object order = new PaidOrder(8); order.ShouldBeOfType<PaidOrder>();", "object order = new PaidOrder(8); order.Should().BeOfType<PaidOrder>();")]
    [Row("object order = new PaidOrder(8); var paid = order.ShouldBeOfType<PaidOrder>();", "object order = new PaidOrder(8); var paid = order.Should().BeOfType<PaidOrder>().Which;")]
    [Row("object order = new PaidOrder(8); var any = order.ShouldBeAssignableTo<Order>();", "object order = new PaidOrder(8); var any = order.Should().BeAssignableTo<Order>().Which;")]
    [Row("var shipping = \"express\"; shipping.ShouldStartWith(\"exp\");", "var shipping = \"express\"; shipping.Should().StartWith(\"exp\");")]
    [Row("var shipping = \"express\"; shipping.ShouldStartWith(\"exp\", Case.Sensitive);", "var shipping = \"express\"; shipping.Should().StartWith(\"exp\");")]
    [Row("var shipping = \"express\"; shipping.ShouldEndWith(\"press\");", "var shipping = \"express\"; shipping.Should().EndWith(\"press\");")]
    [Row("var shipping = \"express\"; shipping.ShouldContain(\"pre\");", "var shipping = \"express\"; shipping.Should().Contain(\"pre\");")]
    [Row("var shipping = \"express\"; shipping.ShouldNotContain(\"x1\", Case.Sensitive);", "var shipping = \"express\"; shipping.Should().NotBeNull().And.NotContain(\"x1\");")]
    [Row("var shipping = \"\"; shipping.ShouldBeNullOrEmpty();", "var shipping = \"\"; shipping.Should().BeNullOrEmpty();")]
    [Row("var shipping = \"a\"; shipping.ShouldNotBeNullOrEmpty();", "var shipping = \"a\"; shipping.Should().NotBeNullOrEmpty();")]
    [Row("var shipping = \" \"; shipping.ShouldBeNullOrWhiteSpace();", "var shipping = \" \"; shipping.Should().BeNullOrWhiteSpace();")]
    [Row("var shipping = \"a\"; shipping.ShouldNotBeNullOrWhiteSpace();", "var shipping = \"a\"; shipping.Should().NotBeNullOrWhiteSpace();")]
    [Row("var shipping = \"\"; shipping.ShouldBeEmpty();", "var shipping = \"\"; shipping.Should().BeEmpty();")]
    [Row("var lines = new List<int>(); lines.ShouldBeEmpty();", "var lines = new List<int>(); lines.Should().BeEmpty();")]
    [Row("IEnumerable<int> lines = new[] { 1 }; lines.ShouldNotBeEmpty();", "IEnumerable<int> lines = new[] { 1 }; lines.Should().NotBeEmpty();")]
    [Row("var lines = new List<int> { 1 }; lines.ShouldContain(1);", "var lines = new List<int> { 1 }; lines.Should().Contain(1);")]
    [Row("int[] lines = { 1 }; lines.ShouldNotContain(2);", "int[] lines = { 1 }; lines.Should().NotContain(2);")]
    [Row("var lines = new List<int> { 1 }; lines.ShouldHaveSingleItem();", "var lines = new List<int> { 1 }; lines.Should().ContainSingle();")]
    [Row("var lines = new List<int> { 1 }; var line = lines.ShouldHaveSingleItem();", "var lines = new List<int> { 1 }; var line = lines.Should().ContainSingle().Which;")]
    [Row("var index = new Dictionary<string, int> { [\"a\"] = 1 }; index.ShouldContainKey(\"a\");", "var index = new Dictionary<string, int> { [\"a\"] = 1 }; index.Should().ContainKey(\"a\");")]
    [Row("var index = new Dictionary<string, int> { [\"a\"] = 1 }; index.ShouldNotContainKey(\"b\");", "var index = new Dictionary<string, int> { [\"a\"] = 1 }; index.Should().NotContainKey(\"b\");")]
    [Row("Should.Throw<InvalidOperationException>(() => Thrower.Fail());", "Throws<InvalidOperationException>(() => Thrower.Fail());")]
    [Row("var error = Should.Throw<InvalidOperationException>(() => Thrower.Value());", "var error = Throws<InvalidOperationException>(() => Thrower.Value());")]
    [Row("Action fail = Thrower.Fail; fail.ShouldThrow<InvalidOperationException>();", "Action fail = Thrower.Fail; Throws<InvalidOperationException>(fail);")]
    public async Task The_fix_writes_each_common_call_as_a_check(string body, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await ShouldlyFix.Fix(Method(body), cancellationToken);

        Assert.Equal(Method(expected), fixedSource);
        Assert.Empty(await ShouldlyFix.Diagnostics(ShouldlyFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    [Row("await Should.ThrowAsync<InvalidOperationException>(() => Thrower.FailAsync());", "await ThrowsAsync<InvalidOperationException>(() => Thrower.FailAsync());")]
    [Row("var task = Thrower.FailAsync(); await task.ShouldThrowAsync<InvalidOperationException>();", "var task = Thrower.FailAsync(); await ThrowsAsync<InvalidOperationException>(() => task);")]
    [Row("var task = Thrower.FailAsync(); await Should.ThrowAsync<InvalidOperationException>(task);", "var task = Thrower.FailAsync(); await ThrowsAsync<InvalidOperationException>(() => task);")]
    [Row("Func<Task> fail = Thrower.FailAsync; var error = await fail.ShouldThrowAsync<InvalidOperationException>();", "Func<Task> fail = Thrower.FailAsync; var error = await ThrowsAsync<InvalidOperationException>(fail);")]
    public async Task The_fix_writes_an_async_throw_as_ThrowsAsync(string body, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await ShouldlyFix.Fix(AsyncMethod(body), cancellationToken);

        Assert.Equal(AsyncMethod(expected), fixedSource);
    }

    [VerifyTest]
    [Row("var name = \"order\"; name.ShouldBe(\"ORDER\", StringCompareShould.IgnoreCase);")]
    [Row("var lines = new List<int> { 1, 2 }; lines.ShouldBe(new[] { 2, 1 }, ignoreOrder: true);")]
    [Row("var lines = new List<int> { 1, 2 }; lines.ShouldBe(new[] { 2, 1 }, true);")]
    [Row("List<int>? lines = null; lines.ShouldBe(null);")]
    [Row("var lines = new List<int> { 1 }; lines.ShouldBe(new[] { 1 }, EqualityComparer<int>.Default);")]
    [Row("var total = 40; total.ShouldBe(40, EqualityComparer<int>.Default);")]
    [Row("double tax = 4, expected = 4; tax.ShouldBe(expected, 0.01);")]
    [Row("double tax = 4; tax.ShouldBe(double.PositiveInfinity, 0.01);")]
    [Row("float tax = 4; tax.ShouldBe(4f, 0.01);")]
    [Row("var placed = DateTime.Now; placed.ShouldBe(placed, TimeSpan.FromSeconds(1));")]
    [Row("var shipping = \"express\"; shipping.ShouldNotContain(\"x1\");")]
    [Row("var shipping = \"express\"; shipping.ShouldNotContain(\"x1\", Case.Insensitive);")]
    [Row("IEnumerable<int> lines = new[] { 1 }; lines.ShouldContain(1);")]
    [Row("ICollection<string> tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase); tags.ShouldNotContain(\"a\");")]
    [Row("var lines = new List<int> { 1 }; lines.ShouldContain(line => line > 0);")]
    [Row("var lines = new List<int> { 1 }; lines.ShouldAllBe(line => line > 0);")]
    [Row("var a = new Ranked(1); a.ShouldBe(new Ranked(1));")]
    [Row("var a = new List<Ranked> { new(1) }; a.ShouldBe(new[] { new Ranked(1) });")]
    [Row("object boxed = 5; boxed.ShouldBe(5);")]
    [Row("IComparable boxed = 5; boxed.ShouldBe(5);")]
    [Row("var nested = new List<List<int>> { new() { 1 } }; nested.ShouldBe(new List<List<int>> { new() { 1 } });")]
    [Row("var index = new Dictionary<string, int> { [\"a\"] = 1 }; index.ShouldBe(new Dictionary<string, int> { [\"a\"] = 1 });")]
    [Row("int? maybe = 1; var value = maybe.ShouldNotBeNull();")]
    [Row("var total = 40; total.ShouldBeGreaterThan(1, Comparer<int>.Default);")]
    [Row("var placed = DateTime.Now; placed.ShouldBeGreaterThan(DateTime.MinValue, Comparer<DateTime>.Default);")]
    [Row("var total = 3; total.ShouldBeOneOf(3, 4);")]
    [Row("var shipping = \"express\"; shipping.ShouldMatch(\"^ex\");")]
    [Row("var shipping = \"express\"; shipping.ShouldNotStartWith(\"x\");")]
    [Row("Should.Throw<InvalidOperationException>(() => Thrower.Fail(), \"why\");")]
    [Row("Should.Throw<InvalidOperationException>(() => Thrower.FailAsync());")]
    [Row("Should.Throw<InvalidOperationException>(async () => await Thrower.FailAsync());")]
    [Row("Should.Throw(() => Thrower.Fail(), typeof(InvalidOperationException));")]
    [Row("Should.NotThrow(() => Thrower.Nothing());")]
    [Row("ShouldBeTestExtensions.ShouldBe(3, 3);")]
    public async Task A_call_whose_rewrite_could_pass_where_Shouldly_fails_is_not_reported(string body, CancellationToken cancellationToken)
    {
        Assert.Empty(await ShouldlyFix.Diagnostics(ShouldlyFix.Document(Method(body)), cancellationToken));
    }

    [VerifyTest]
    [Row("await Should.ThrowAsync<InvalidOperationException>(Thrower.FailAsync());")]
    [Row("await Should.ThrowAsync<InvalidOperationException>(() => Thrower.FailAsync(), \"why\");")]
    public async Task An_async_call_whose_rewrite_could_pass_where_Shouldly_fails_is_not_reported(string body, CancellationToken cancellationToken)
    {
        Assert.Empty(await ShouldlyFix.Diagnostics(ShouldlyFix.Document(AsyncMethod(body)), cancellationToken));
    }

    [VerifyTest]
    public async Task Nothing_is_reported_without_VerificationGlue(CancellationToken cancellationToken)
    {
        var document = ShouldlyFix.Document(Method("var total = 40; total.ShouldBe(40);"), withVerificationGlue: false);

        Assert.Empty(await ShouldlyFix.Diagnostics(document, cancellationToken));
    }

    [VerifyTest]
    public async Task The_diagnostic_names_the_call_and_its_rewrite(CancellationToken cancellationToken)
    {
        var diagnostic = Assert.Single(await ShouldlyFix.Diagnostics(ShouldlyFix.Document(Method("var total = 40; total.ShouldBe(40);")), cancellationToken));

        Assert.Equal("'ShouldBe' can be written as 'Should().Be(...)', which fails wherever the Shouldly call fails", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(DiagnosticSeverity.Info, diagnostic.Severity);
        Assert.Equal("VGX0001", diagnostic.Id);
        Assert.Equal("VerificationGlue.Migrate", diagnostic.Descriptor.Category);
        Assert.Equal(["VGX0001"], new ShouldlyCodeFix().FixableDiagnosticIds);
    }

    [VerifyTest]
    public async Task The_fix_adds_the_using_directives_the_file_needs(CancellationToken cancellationToken)
    {
        const string before = """
            using System;
            using System.Threading.Tasks;
            using Shouldly;

            static class Tests
            {
                static void M()
                {
                    var total = 40;
                    total.ShouldBe(40);
                    Should.Throw<InvalidOperationException>(() => Thrower.Fail());
                }
            }
            """;

        var fixedSource = await ShouldlyFix.FixAll(before + Types, cancellationToken);

        Assert.Equal(
            """
            using System;
            using System.Threading.Tasks;
            using Shouldly;
            using VerificationGlue.Fluent;
            using static VerificationGlue.VerifySyntax;

            static class Tests
            {
                static void M()
                {
                    var total = 40;
                    total.Should().Be(40);
                    Throws<InvalidOperationException>(() => Thrower.Fail());
                }
            }
            """ + Types,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_writes_a_comparison_of_a_DateTime_in_a_file_without_the_fluent_using(CancellationToken cancellationToken)
    {
        const string before = """
            using System;
            using System.Threading.Tasks;
            using Shouldly;

            static class Tests
            {
                static void M()
                {
                    var placed = DateTime.Now;
                    placed.ShouldBeGreaterThan(DateTime.MinValue);
                }
            }
            """;

        var fixedSource = await ShouldlyFix.FixAll(before + Types, cancellationToken);

        Assert.Equal(
            """
            using System;
            using System.Threading.Tasks;
            using Shouldly;
            using VerificationGlue.Fluent;

            static class Tests
            {
                static void M()
                {
                    var placed = DateTime.Now;
                    placed.Should().BeGreaterThan(DateTime.MinValue);
                }
            }
            """ + Types,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_does_not_add_a_using_directive_that_a_global_using_gives(CancellationToken cancellationToken)
    {
        const string source = """
            using Shouldly;

            static class Tests
            {
                static void M()
                {
                    var total = 40;
                    total.ShouldBe(40);
                }
            }
            """;

        var fixedSource = await ShouldlyFix.FixAll(source, cancellationToken, "global using VerificationGlue.Fluent;\n");

        Assert.Equal(source.Replace("total.ShouldBe(40);", "total.Should().Be(40);"), fixedSource);
    }

    [VerifyTest]
    public async Task Fix_all_rewrites_nested_calls_and_keeps_each_line(CancellationToken cancellationToken)
    {
        var source = Method("""
            var lines = new List<int> { 3 };
                    lines.ShouldHaveSingleItem().ShouldBe(3);
                    lines
                        .ShouldContain(3);
            """);

        var fixedSource = await ShouldlyFix.FixAll(source, cancellationToken);

        Assert.Equal(
            Method("""
                var lines = new List<int> { 3 };
                        lines.Should().ContainSingle().Which.Should().Be(3);
                        lines.Should().Contain(3);
                """),
            fixedSource);
    }

    [VerifyTest]
    public async Task Fix_all_writes_the_Before_sample_of_the_guide_as_its_After_sample(CancellationToken cancellationToken)
    {
        var sample = Path.Combine(RepositoryRoot(), "samples", "MigrateFromShouldly");
        const string project = """
            global using System;
            global using System.Collections.Generic;
            global using System.Linq;
            global using System.Threading.Tasks;

            namespace Xunit
            {
                public sealed class FactAttribute : System.Attribute
                {
                }
            }
            """;

        var fixedSource = await ShouldlyFix.FixAll(
            File.ReadAllText(Path.Combine(sample, "Before", "OrderTests.cs")),
            cancellationToken,
            project,
            [MetadataReference.CreateFromFile(typeof(Store.Order).Assembly.Location)]);

        Assert.Contains("using VerificationGlue.Fluent;", fixedSource);
        Assert.Contains("using static VerificationGlue.VerifySyntax;", fixedSource);
        Assert.Equal(Code(File.ReadAllText(Path.Combine(sample, "After", "OrderTests.cs"))), Code(fixedSource));
    }

    /// <summary>The lines of a sample without its using directives and snippet regions, which differ between the two sides.</summary>
    private static IReadOnlyList<string> Code(string source) =>
        source.Split('\n')
            .Select(line => line.TrimEnd())
            .Where(line => !line.StartsWith("using ", StringComparison.Ordinal) && !line.TrimStart().StartsWith("#region", StringComparison.Ordinal) && !line.TrimStart().StartsWith("#endregion", StringComparison.Ordinal))
            .ToList();

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VerificationGlue.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("No VerificationGlue.slnx above " + AppContext.BaseDirectory);
    }

    /// <summary>The types the bodies use. <c>Ranked</c> compares with IComparable, which Shouldly prefers to Equals.</summary>
    internal const string Types = """

        public sealed record Line(string Sku, int Quantity);

        public record Order(int Id);

        public record PaidOrder(int Id) : Order(Id);

        public sealed class Ranked(int rank) : IComparable
        {
            public int Rank => rank;

            public int CompareTo(object? other) => 0;
        }

        public static class Thrower
        {
            public static void Fail() => throw new InvalidOperationException("failed");

            public static int Value() => throw new InvalidOperationException("failed");

            public static void Nothing()
            {
            }

            public static void Aggregate() => throw new AggregateException(new FormatException("bad digit"));

            public static async Task FailAsync()
            {
                await Task.Yield();
                throw new InvalidOperationException("failed");
            }

            public static async Task NothingAsync() => await Task.Yield();

            public static Task FailAtOnce() => throw new InvalidOperationException("failed");
        }

        """;

    private static string Method(string body) =>
        Header + "static class Tests\n{\n    static void M()\n    {\n        " + body + "\n    }\n}\n" + Types;

    private static string AsyncMethod(string body) =>
        Header + "static class Tests\n{\n    static async Task M()\n    {\n        " + body + "\n    }\n}\n" + Types;
}

/// <summary>Runs <see cref="ShouldlyAnalyzer"/> and <see cref="ShouldlyCodeFix"/> on in-memory sources that reference Shouldly.</summary>
internal static class ShouldlyFix
{
    public static readonly MetadataReference Shouldly = MetadataReference.CreateFromFile(typeof(global::Shouldly.Should).Assembly.Location);

    public static IReadOnlyList<MetadataReference> References { get; } = [.. MigrateHarness.References, Shouldly];

    public static async Task<string> Fix(string source, CancellationToken cancellationToken)
    {
        var document = Document(source);
        var diagnostic = Assert.Single(await Diagnostics(document, cancellationToken));
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);

        await new ShouldlyCodeFix().RegisterCodeFixesAsync(context);

        var operations = await Assert.Single(actions).GetOperationsAsync(cancellationToken);
        var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return (await solution.GetDocument(document.Id)!.GetTextAsync(cancellationToken)).ToString();
    }

    public static async Task<string> FixAll(string source, CancellationToken cancellationToken, string? globalUsings = null, IReadOnlyList<MetadataReference>? references = null)
    {
        var document = Document(source, globalUsings: globalUsings, references: references);
        var diagnostics = await Diagnostics(document, cancellationToken);
        Assert.NotEmpty(diagnostics);
        var fix = new ShouldlyCodeFix();
        var context = new FixAllContext(
            document,
            fix,
            FixAllScope.Document,
            ShouldlyCodeFix.Title,
            ["VGX0001"],
            new DiagnosticProvider(diagnostics),
            cancellationToken);

        var action = await fix.GetFixAllProvider().GetFixAsync(context);
        var operations = await action!.GetOperationsAsync(cancellationToken);
        var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return (await solution.GetDocument(document.Id)!.GetTextAsync(cancellationToken)).ToString();
    }

    public static async Task<ImmutableArray<Diagnostic>> Diagnostics(Document document, CancellationToken cancellationToken)
    {
        var compilation = (await document.Project.GetCompilationAsync(cancellationToken))!;
        Assert.Empty(compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()));
        return await compilation.WithAnalyzers([new ShouldlyAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);
    }

    public static Document Document(string source, bool withVerificationGlue = true, string? globalUsings = null, IReadOnlyList<MetadataReference>? references = null)
    {
        if (!withVerificationGlue)
        {
            source = source.Replace("using VerificationGlue.Fluent;\n", "").Replace("using static VerificationGlue.VerifySyntax;\n", "");
        }

        var workspace = new AdhocWorkspace();
        var project = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(),
            VersionStamp.Default,
            "Fix",
            "Fix",
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
            parseOptions: MigrateHarness.ParseOptions,
            metadataReferences: [.. withVerificationGlue ? References : [.. PlatformReferences.All, Shouldly], .. references ?? []]));
        if (globalUsings is not null)
        {
            project = workspace.AddDocument(project.Id, "GlobalUsings.cs", Microsoft.CodeAnalysis.Text.SourceText.From(globalUsings)).Project;
        }

        return workspace.AddDocument(project.Id, "Tests.cs", Microsoft.CodeAnalysis.Text.SourceText.From(source));
    }

    private sealed class DiagnosticProvider(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>([]);
    }
}
