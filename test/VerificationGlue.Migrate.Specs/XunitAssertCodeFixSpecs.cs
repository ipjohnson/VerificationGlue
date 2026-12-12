using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;
using VerificationGlue.Migrate.Analyzers;
using VerificationGlue.Migrate.CodeFixes;

namespace VerificationGlue.Migrate.Specs;

public class XunitAssertCodeFixSpecs
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using Xunit;
        using VerificationGlue.Fluent;
        using static VerificationGlue.VerifySyntax;

        """;

    [VerifyTest]
    [Row("var total = 40; Assert.Equal(40, total);", "var total = 40; total.Should().Be(40);")]
    [Row("var total = 40; Assert.NotEqual(41, total);", "var total = 40; total.Should().NotBe(41);")]
    [Row("var total = 40; Assert.Equal(expected: 40, actual: total);", "var total = 40; total.Should().Be(40);")]
    [Row("var total = 40; Assert.Equal(actual: total, expected: 40);", "var total = 40; total.Should().Be(40);")]
    [Row("var total = 40; Assert.Equal(39, total - 1);", "var total = 40; (total - 1).Should().Be(39);")]
    [Row("var total = 40; Assert.Equal(-40, -total);", "var total = 40; (-total).Should().Be(-40);")]
    [Row("long count = 3; Assert.Equal(3, count);", "long count = 3; count.Should().Be(3);")]
    [Row("int? maybe = 3; Assert.Equal(3, maybe);", "int? maybe = 3; maybe.Should().Be(3);")]
    [Row("double ratio = 0.5; Assert.Equal(0.5, ratio);", "double ratio = 0.5; ratio.Should().Be(0.5);")]
    [Row("var name = \"order\"; Assert.Equal(\"order\", name);", "var name = \"order\"; name.Should().Be(\"order\");")]
    [Row("string? name = null; Assert.Equal(null, name);", "string? name = null; name.Should().Be(null);")]
    [Row("var name = \"order\"; Assert.NotEqual(\"ORDER\", name);", "var name = \"order\"; name.Should().NotBe(\"ORDER\");")]
    [Row("var day = DayOfWeek.Monday; Assert.Equal(DayOfWeek.Monday, day);", "var day = DayOfWeek.Monday; day.Should().Be(DayOfWeek.Monday);")]
    [Row("var placed = DateTime.Now; Assert.Equal(placed, placed);", "var placed = DateTime.Now; placed.Should().Be(placed);")]
    [Row("var placed = DateTimeOffset.Now; Assert.Equal(placed, placed);", "var placed = DateTimeOffset.Now; placed.Should().Be(placed);")]
    [Row("var wait = TimeSpan.Zero; Assert.Equal(TimeSpan.FromSeconds(0), wait);", "var wait = TimeSpan.Zero; wait.Should().Be(TimeSpan.FromSeconds(0));")]
    [Row("var line = new Line(\"A\", 1); Assert.Equal(new Line(\"A\", 1), line);", "var line = new Line(\"A\", 1); line.Should().Be(new Line(\"A\", 1));")]
    [Row("var point = new Point(1, 2); Assert.NotEqual(new Point(1, 3), point);", "var point = new Point(1, 2); point.Should().NotBe(new Point(1, 3));")]
    [Row("var paid = true; Assert.True(paid);", "var paid = true; paid.Should().BeTrue();")]
    [Row("var paid = false; Assert.False(paid, \"not yet\");", "var paid = false; paid.Should().BeFalse(\"not yet\");")]
    [Row("var paid = true; Assert.True(paid, null);", "var paid = true; paid.Should().BeTrue();")]
    [Row("var paid = true; Assert.True(condition: paid, userMessage: \"why\");", "var paid = true; paid.Should().BeTrue(\"why\");")]
    [Row("var total = 40; Assert.True(total > 10, $\"{total} is too small\");", "var total = 40; (total > 10).Should().BeTrue($\"{total} is too small\");")]
    [Row("var paid = true; Assert.False(!paid);", "var paid = true; (!paid).Should().BeFalse();")]
    [Row("bool? flag = true; Assert.True(flag);", "bool? flag = true; flag.Should().BeTrue();")]
    [Row("string? none = null; Assert.Null(none);", "string? none = null; none.Should().BeNull();")]
    [Row("int? maybe = null; Assert.Null(maybe);", "int? maybe = null; maybe.Should().BeNull();")]
    [Row("var line = new Line(\"A\", 1); Assert.NotNull(line);", "var line = new Line(\"A\", 1); line.Should().NotBeNull();")]
    [Row("List<int>? lines = new(); Assert.NotNull(lines);", "List<int>? lines = new(); lines.Should().NotBeNull();")]
    [Row("int? maybe = 1; Assert.NotNull(maybe);", "int? maybe = 1; maybe.Should().NotBeNull();")]
    [Row("int? maybe = 1; var value = Assert.NotNull(maybe);", "int? maybe = 1; var value = NotNull(maybe);")]
    [Row("object order = new PaidOrder(8); Assert.IsType<PaidOrder>(order);", "object order = new PaidOrder(8); IsExactly<PaidOrder>(order);")]
    [Row("object order = new PaidOrder(8); var paid = Assert.IsType<PaidOrder>(order);", "object order = new PaidOrder(8); var paid = IsExactly<PaidOrder>(order);")]
    [Row("object order = new PaidOrder(8); var any = Assert.IsAssignableFrom<Order>(order);", "object order = new PaidOrder(8); var any = Is<Order>(order);")]
    [Row("Assert.Throws<InvalidOperationException>(() => Thrower.Fail());", "ThrowsExactly<InvalidOperationException>(() => Thrower.Fail());")]
    [Row("var error = Assert.Throws<InvalidOperationException>(() => Thrower.Value());", "var error = ThrowsExactly<InvalidOperationException>(() => Thrower.Value());")]
    [Row("Assert.Throws<InvalidOperationException>(Thrower.Fail);", "ThrowsExactly<InvalidOperationException>(Thrower.Fail);")]
    [Row("Action fail = Thrower.Fail; var error = Assert.ThrowsAny<Exception>(fail);", "Action fail = Thrower.Fail; var error = Throws<Exception>(fail);")]
    public async Task The_fix_writes_each_common_call_as_a_check(string body, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await XunitAssertFix.Fix(Method(body), cancellationToken);

        Assert.Equal(Method(expected), fixedSource);
        Assert.Empty(await XunitAssertFix.Diagnostics(XunitAssertFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    [Row("await Assert.ThrowsAsync<InvalidOperationException>(() => Thrower.FailAsync());", "await ThrowsExactlyAsync<InvalidOperationException>(() => Thrower.FailAsync());")]
    [Row("var error = await Assert.ThrowsAnyAsync<Exception>(() => Thrower.FailAsync());", "var error = await ThrowsAsync<Exception>(() => Thrower.FailAsync());")]
    [Row("Func<Task> fail = Thrower.FailAsync; await Assert.ThrowsAsync<InvalidOperationException>(fail);", "Func<Task> fail = Thrower.FailAsync; await ThrowsExactlyAsync<InvalidOperationException>(fail);")]
    [Row("Assert.Equal(5, await Thrower.FiveAsync());", "(await Thrower.FiveAsync()).Should().Be(5);")]
    public async Task The_fix_writes_an_async_call_as_a_check(string body, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await XunitAssertFix.Fix(AsyncMethod(body), cancellationToken);

        Assert.Equal(AsyncMethod(expected), fixedSource);
    }

    [VerifyTest]
    [Row("var total = 40; Assert.Equal(40, total, EqualityComparer<int>.Default);")]
    [Row("var total = 40; Assert.Equal(40, total, (a, b) => a == b);")]
    [Row("var total = 40; Assert.NotEqual(41, total, EqualityComparer<int>.Default);")]
    [Row("double tax = 4; Assert.Equal(4.0, tax, 2);")]
    [Row("double tax = 4; Assert.Equal(4.0, tax, 2, MidpointRounding.AwayFromZero);")]
    [Row("double tax = 4; Assert.Equal(4.0, tax, 0.01);")]
    [Row("double tax = 4; Assert.NotEqual(5.0, tax, 2);")]
    [Row("decimal tax = 4; Assert.Equal(4m, tax, 2);")]
    [Row("var name = \"a\"; Assert.Equal(\"A\", name, ignoreCase: true);")]
    [Row("var name = \"a\"; Assert.Equal(\"a\", name, ignoreLineEndingDifferences: true);")]
    [Row("var name = \"a\"; Assert.Equal(\"a\", name, ignoreWhiteSpaceDifferences: true);")]
    [Row("var name = \"a\"; Assert.Equal(\"a\", name, ignoreAllWhiteSpace: true);")]
    [Row("var placed = DateTime.Now; Assert.Equal(placed, placed, TimeSpan.FromSeconds(1));")]
    [Row("object boxed = 5; Assert.Equal(5, boxed);")]
    [Row("IComparable boxed = 5; Assert.Equal(boxed, boxed);")]
    [Row("var lines = new List<int> { 1 }; Assert.Equal(new List<int> { 1 }, lines);")]
    [Row("int[] lines = { 1 }; Assert.Equal(new[] { 1 }, lines);")]
    [Row("var a = new Ranked(1); Assert.Equal(new Ranked(1), a);")]
    [Row("var version = new Version(1, 2); Assert.Equal(new Version(1, 2), version);")]
    [Row("var pair = new KeyValuePair<string, int>(\"a\", 1); Assert.Equal(new KeyValuePair<string, int>(\"a\", 1), pair);")]
    [Row("var tuple = (1, \"a\"); Assert.Equal((1, \"a\"), tuple);")]
    [Row("byte small = 3; Assert.Equal(3, small);")]
    [Row("var queue = new Queue<int>(new[] { 1, 1 }); Assert.Equal(queue.Dequeue(), queue.Dequeue());")]
    [Row("void Check<T>(T value) => Assert.Equal(value, value); Check(1);")]
    [Row("object order = new PaidOrder(8); Assert.IsType<PaidOrder>(order, exactMatch: false);")]
    [Row("object order = new PaidOrder(8); Assert.IsType(typeof(PaidOrder), order);")]
    [Row("object order = new PaidOrder(8); Assert.IsAssignableFrom(typeof(Order), order);")]
    [Row("Assert.Throws<ArgumentException>(\"value\", () => Thrower.Argument());")]
    [Row("Assert.Throws<InvalidOperationException>(() => Thrower.Fail(), error => null);")]
    [Row("Assert.ThrowsAny<InvalidOperationException>(() => Thrower.Fail(), error => null);")]
    [Row("Assert.Throws(typeof(InvalidOperationException), () => Thrower.Fail());")]
    [Row("Assert.Contains(1, new List<int> { 1 });")]
    public async Task A_call_whose_rewrite_could_pass_where_Assert_fails_is_not_reported(string body, CancellationToken cancellationToken)
    {
        Assert.Empty(await XunitAssertFix.Diagnostics(XunitAssertFix.Document(Method(body)), cancellationToken));
    }

    [VerifyTest]
    [Row("await Assert.ThrowsAsync<ArgumentException>(\"value\", () => Thrower.FailAsync());")]
    [Row("await Assert.ThrowsAsync<InvalidOperationException>(() => Thrower.FailAsync(), error => null);")]
    [Row("await Assert.ThrowsAnyAsync<InvalidOperationException>(() => Thrower.FailAsync(), error => null);")]
    [Row("await Assert.ThrowsAsync(typeof(InvalidOperationException), () => Thrower.FailAsync());")]
    public async Task An_async_call_whose_rewrite_could_pass_where_Assert_fails_is_not_reported(string body, CancellationToken cancellationToken)
    {
        Assert.Empty(await XunitAssertFix.Diagnostics(XunitAssertFix.Document(AsyncMethod(body)), cancellationToken));
    }

    [VerifyTest]
    public async Task A_name_that_another_using_static_directive_gives_is_not_written(CancellationToken cancellationToken)
    {
        var source = Method("var paid = true; Assert.True(paid); Assert.ThrowsAny<Exception>(() => Thrower.Fail());")
            .Replace("using Xunit;\n", "using Xunit;\nusing static Xunit.Assert;\n");

        var diagnostic = Assert.Single(await XunitAssertFix.Diagnostics(XunitAssertFix.Document(source), cancellationToken));

        Assert.Equal("'Assert.True' can be written as 'Should().BeTrue()', which fails wherever the Assert call fails", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    [VerifyTest]
    public async Task Nothing_is_reported_without_VerificationGlue(CancellationToken cancellationToken)
    {
        var document = XunitAssertFix.Document(Method("var total = 40; Assert.Equal(40, total);"), withVerificationGlue: false);

        Assert.Empty(await XunitAssertFix.Diagnostics(document, cancellationToken));
    }

    [VerifyTest]
    public async Task The_diagnostic_names_the_call_and_its_rewrite(CancellationToken cancellationToken)
    {
        var diagnostic = Assert.Single(await XunitAssertFix.Diagnostics(XunitAssertFix.Document(Method("var total = 40; Assert.Equal(40, total);")), cancellationToken));

        Assert.Equal("'Assert.Equal' can be written as 'Should().Be(...)', which fails wherever the Assert call fails", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(DiagnosticSeverity.Info, diagnostic.Severity);
        Assert.Equal("VGX0002", diagnostic.Id);
        Assert.Equal("VerificationGlue.Migrate", diagnostic.Descriptor.Category);
        Assert.Equal(["VGX0002"], new XunitAssertCodeFix().FixableDiagnosticIds);
    }

    [VerifyTest]
    public async Task The_diagnostic_of_a_VerifySyntax_rewrite_names_its_type_argument(CancellationToken cancellationToken)
    {
        var diagnostic = Assert.Single(await XunitAssertFix.Diagnostics(XunitAssertFix.Document(Method("Assert.Throws<InvalidOperationException>(() => Thrower.Fail());")), cancellationToken));

        Assert.Equal("'Assert.Throws' can be written as 'ThrowsExactly<InvalidOperationException>(...)', which fails wherever the Assert call fails", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    [VerifyTest]
    public async Task The_fix_adds_the_using_directives_the_file_needs(CancellationToken cancellationToken)
    {
        const string before = """
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using Xunit;

            static class Tests
            {
                static void M()
                {
                    var total = 40;
                    Assert.Equal(40, total);
                    Assert.Throws<InvalidOperationException>(() => Thrower.Fail());
                }
            }
            """;

        var fixedSource = await XunitAssertFix.FixAll(before + Types, cancellationToken);

        Assert.Equal(
            """
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using Xunit;
            using VerificationGlue.Fluent;
            using static VerificationGlue.VerifySyntax;

            static class Tests
            {
                static void M()
                {
                    var total = 40;
                    total.Should().Be(40);
                    ThrowsExactly<InvalidOperationException>(() => Thrower.Fail());
                }
            }
            """ + Types,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_does_not_add_a_using_directive_that_a_global_using_gives(CancellationToken cancellationToken)
    {
        const string source = """
            using Xunit;

            static class Tests
            {
                static void M(object order)
                {
                    var total = 40;
                    Assert.Equal(40, total);
                    Assert.IsType<string>(order);
                }
            }
            """;

        var fixedSource = await XunitAssertFix.FixAll(source, cancellationToken, "global using VerificationGlue.Fluent;\nglobal using static VerificationGlue.VerifySyntax;\n");

        Assert.Equal(source.Replace("Assert.Equal(40, total);", "total.Should().Be(40);").Replace("Assert.IsType<string>(order);", "IsExactly<string>(order);"), fixedSource);
    }

    [VerifyTest]
    public async Task Fix_all_rewrites_nested_calls_and_keeps_each_line(CancellationToken cancellationToken)
    {
        var source = Method("""
            object boxed = 3;
                    Assert.Equal(3, Assert.IsType<int>(boxed));
                    Assert
                        .True(boxed is int);
            """);

        var fixedSource = await XunitAssertFix.FixAll(source, cancellationToken);

        Assert.Equal(
            Method("""
                object boxed = 3;
                        IsExactly<int>(boxed).Should().Be(3);
                        (boxed is int).Should().BeTrue();
                """),
            fixedSource);
    }

    /// <summary>
    /// The types the bodies use. <c>Ranked</c> compares with IComparable, which xunit prefers to Equals.
    /// <c>Point</c> is a struct without IEquatable, and <c>Holder</c> holds a list that its equality compares by reference.
    /// </summary>
    internal const string Types = """

        public sealed record Line(string Sku, int Quantity);

        public record Order(int Id);

        public record PaidOrder(int Id) : Order(Id);

        public readonly struct Point(int x, int y)
        {
            public int X => x;

            public int Y => y;
        }

        public record Holder(List<int> Items);

        public sealed class Ranked(int rank) : IComparable
        {
            public int Rank => rank;

            public int CompareTo(object? other) => 0;
        }

        public static class Thrower
        {
            public static void Fail() => throw new InvalidOperationException("failed");

            public static int Value() => throw new InvalidOperationException("failed");

            public static int Number() => 5;

            public static void Nothing()
            {
            }

            public static void Aggregate() => throw new AggregateException(new FormatException("bad digit"));

            public static void Argument() => throw new ArgumentException("bad", "value");

            public static void ArgumentNull() => throw new ArgumentNullException("value");

            public static async Task FailAsync()
            {
                await Task.Yield();
                throw new InvalidOperationException("failed");
            }

            public static async Task NothingAsync() => await Task.Yield();

            public static Task FailAtOnce() => throw new InvalidOperationException("failed");

            public static async Task<int> FiveAsync()
            {
                await Task.Yield();
                return 5;
            }
        }

        """;

    private static string Method(string body) =>
        Header + "static class Tests\n{\n    static void M()\n    {\n        " + body + "\n    }\n}\n" + Types;

    private static string AsyncMethod(string body) =>
        Header + "static class Tests\n{\n    static async Task M()\n    {\n        " + body + "\n    }\n}\n" + Types;
}

/// <summary>Runs <see cref="XunitAssertAnalyzer"/> and <see cref="XunitAssertCodeFix"/> on in-memory sources that reference xunit's Assert.</summary>
internal static class XunitAssertFix
{
    public static readonly MetadataReference XunitAssert = MetadataReference.CreateFromFile(typeof(Assert).Assembly.Location);

    public static IReadOnlyList<MetadataReference> References { get; } = [.. MigrateHarness.References, XunitAssert];

    public static async Task<string> Fix(string source, CancellationToken cancellationToken)
    {
        var document = Document(source);
        var diagnostic = Assert.Single(await Diagnostics(document, cancellationToken));
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);

        await new XunitAssertCodeFix().RegisterCodeFixesAsync(context);

        var operations = await Assert.Single(actions).GetOperationsAsync(cancellationToken);
        var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return (await solution.GetDocument(document.Id)!.GetTextAsync(cancellationToken)).ToString();
    }

    public static async Task<string> FixAll(string source, CancellationToken cancellationToken, string? globalUsings = null)
    {
        var document = Document(source, globalUsings: globalUsings);
        var diagnostics = await Diagnostics(document, cancellationToken);
        Assert.NotEmpty(diagnostics);
        var fix = new XunitAssertCodeFix();
        var context = new FixAllContext(
            document,
            fix,
            FixAllScope.Document,
            XunitAssertCodeFix.Title,
            ["VGX0002"],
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
        return await compilation.WithAnalyzers([new XunitAssertAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);
    }

    public static Document Document(string source, bool withVerificationGlue = true, string? globalUsings = null)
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
            metadataReferences: withVerificationGlue ? References : [.. PlatformReferences.All, XunitAssert]));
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
