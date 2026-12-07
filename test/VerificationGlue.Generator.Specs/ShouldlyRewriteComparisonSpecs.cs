using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// Runs each Shouldly call of <see cref="Cases"/> and the check that <c>ShouldlyCodeFix</c> writes for it.
/// A rewrite must fail wherever the Shouldly call fails. A case marked stricter must pass under Shouldly
/// and fail after the rewrite, and every other case must give the same outcome under both.
/// </summary>
public class ShouldlyRewriteComparisonSpecs
{
    /// <summary>One call and the values it runs on. <c>Stricter</c> marks a rewrite that fails where Shouldly passes.</summary>
    public sealed record Case(string Setup, string Check, bool Stricter = false);

    public static readonly IReadOnlyList<Case> Cases =
    [
        new("var total = 40;", "total.ShouldBe(40);"),
        new("var total = 40;", "total.ShouldBe(41);"),
        new("var total = 40;", "total.ShouldBe(41, \"a refund restores the total\");"),
        new("short count = 3;", "count.ShouldBe((short)3);"),
        new("short count = 3;", "count.ShouldBe((short)4);"),
        new("long count = 3; var three = 3;", "count.ShouldBe(three);"),
        new("double ratio = double.NaN;", "ratio.ShouldBe(double.NaN);"),
        new("double ratio = -0.0;", "ratio.ShouldBe(0.0);"),
        new("double ratio = 0.1 + 0.2;", "ratio.ShouldBe(0.3);"),
        new("decimal price = 1.0m;", "price.ShouldBe(1.00m);"),
        new("int? maybe = null;", "maybe.ShouldBe(5);"),
        new("int? maybe = 5;", "maybe.ShouldBe(5);"),
        new("string name = \"Order\";", "name.ShouldBe(\"order\");"),
        new("string name = \"Order\";", "name.ShouldBe(\"Order\");"),
        new("string? none = null;", "none.ShouldBe(null);"),
        new("string? none = null;", "none.ShouldBe(\"\");"),
        new("var day = DayOfWeek.Monday;", "day.ShouldBe(DayOfWeek.Tuesday);"),
        new("var placed = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);", "placed.ShouldBe(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local));"),
        new("var placed = new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.FromHours(1));", "placed.ShouldBe(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));"),
        new("var line = new Line(\"A-1\", 2);", "line.ShouldBe(new Line(\"A-1\", 2));"),
        new("var line = new Line(\"A-1\", 2);", "line.ShouldBe(new Line(\"A-1\", 3));"),
        new("var order = new Order(7);", "order.ShouldBe(new PaidOrder(7));"),
        new("var paid = true;", "paid.ShouldBe(false);"),
        new("var total = 40;", "total.ShouldNotBe(40);"),
        new("var total = 40;", "total.ShouldNotBe(41);"),
        new("string name = \"a\";", "name.ShouldNotBe(\"a\");"),
        new("double ratio = double.NaN;", "ratio.ShouldNotBe(double.NaN);"),
        new("var line = new Line(\"A-1\", 2);", "line.ShouldNotBe(new Line(\"A-1\", 2));"),

        new("var lines = new List<int> { 1, 2 };", "lines.ShouldBe(new List<int> { 1, 2 });"),
        new("var lines = new List<int> { 1, 2 };", "lines.ShouldBe(new List<int> { 2, 1 });"),
        new("var lines = new List<int> { 1, 2 };", "lines.ShouldBe(new[] { 1, 2, 3 });"),
        new("var lines = new List<int> { 1, 2 };", "lines.ShouldBe(new[] { 2, 1 }, ignoreOrder: false);"),
        new("int[] lines = [1, 2];", "lines.ShouldBe(new[] { 1, 2 });"),
        new("var names = new List<string> { \"a\", \"B\" };", "names.ShouldBe(new[] { \"a\", \"b\" });"),
        new("var names = new List<string?> { \"a\", null };", "names.ShouldBe(new[] { \"a\", null });"),
        new("var ratios = new List<double> { double.NaN };", "ratios.ShouldBe(new[] { double.NaN });"),
        new("var lines = new List<Line> { new(\"A-1\", 2) };", "lines.ShouldBe(new[] { new Line(\"A-1\", 3) });"),
        new("List<int>? none = null;", "none.ShouldBe(new[] { 1 });"),
        new("IEnumerable<int> query = Enumerable.Range(1, 2);", "query.ShouldBe(new[] { 1, 2 });"),
        new("var set = new HashSet<int> { 1, 2 };", "set.ShouldBe(new HashSet<int> { 1, 2 });"),
        new("var set = new HashSet<int> { 1, 2 };", "set.ShouldBe(new HashSet<int> { 2, 3 });"),
        new("var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { \"a\" };", "set.ShouldBe(new HashSet<string> { \"A\" });"),

        new("string? none = null;", "none.ShouldBeNull();"),
        new("string? name = \"a\";", "name.ShouldBeNull();"),
        new("int? maybe = 3;", "maybe.ShouldBeNull();"),
        new("int? maybe = null;", "maybe.ShouldBeNull();"),
        new("int? maybe = null;", "maybe.ShouldNotBeNull();"),
        new("long? maybe = 3;", "maybe.ShouldNotBeNull();"),
        new("bool? flag = null;", "flag.ShouldBeNull();"),
        new("bool? flag = false;", "flag.ShouldBeNull();"),
        new("bool? flag = null;", "flag.ShouldNotBeNull();"),
        new("Line? line = null;", "line.ShouldNotBeNull();"),
        new("DateTime? placed = null;", "placed.ShouldBeNull();"),

        new("var paid = false;", "paid.ShouldBeTrue();"),
        new("var paid = false;", "paid.ShouldBeFalse();"),

        new("var total = 40;", "total.ShouldBeGreaterThan(40);"),
        new("var total = 40;", "total.ShouldBeGreaterThanOrEqualTo(40);"),
        new("var total = 40;", "total.ShouldBeLessThan(40);"),
        new("var total = 40;", "total.ShouldBeLessThanOrEqualTo(39);"),
        new("double ratio = double.NaN;", "ratio.ShouldBeLessThan(1.0);", Stricter: true),
        new("double ratio = 2.0;", "ratio.ShouldBeGreaterThan(double.NaN);", Stricter: true),
        new("double ratio = double.NaN;", "ratio.ShouldBeGreaterThan(1.0);"),
        new("double ratio = -0.0;", "ratio.ShouldBeLessThan(0.0);"),
        new("var total = 40;", "total.ShouldBeInRange(1, 40);"),
        new("var total = 40;", "total.ShouldBeInRange(41, 50);"),
        new("double ratio = double.NaN;", "ratio.ShouldBeInRange(0.0, 1.0);"),
        new("var total = 0;", "total.ShouldBePositive();"),
        new("var total = 0;", "total.ShouldBeNegative();"),
        new("double ratio = double.NaN;", "ratio.ShouldBeNegative();", Stricter: true),
        new("double ratio = double.NaN;", "ratio.ShouldBePositive();"),
        new("var placed = new DateTime(2026, 12, 4);", "placed.ShouldBeGreaterThan(placed);"),
        new("var placed = new DateTime(2026, 12, 4);", "placed.ShouldBeGreaterThanOrEqualTo(placed);"),
        new("var placed = new DateTime(2026, 12, 4);", "placed.ShouldBeInRange(placed.AddDays(1), placed.AddDays(2));"),
        new("var wait = TimeSpan.FromSeconds(2);", "wait.ShouldBeLessThan(wait);"),
        new("var wait = TimeSpan.FromSeconds(2);", "wait.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(1));"),
        new("var version = new Version(1, 2);", "version.ShouldBeGreaterThan(new Version(1, 2));"),

        new("double tax = 4.004;", "tax.ShouldBe(4.0, 0.01);"),
        new("double tax = 4.004;", "tax.ShouldBe(4.0, 0.001);"),
        new("double tax = 4.01;", "tax.ShouldBe(4.0, 0.01);"),
        new("double tax = double.NaN;", "tax.ShouldBe(4.0, 0.01);"),
        new("double tax = double.PositiveInfinity;", "tax.ShouldBe(4.0, 0.01);"),
        new("double tax = 4.0;", "tax.ShouldBe(4.0, -0.01);"),
        new("decimal discount = 2.004m;", "discount.ShouldBe(2m, 0.005m);"),
        new("decimal discount = 2.004m;", "discount.ShouldBe(2m, 0.001m);"),

        new("var line = new Line(\"A-1\", 2); var copy = line;", "line.ShouldBeSameAs(copy);"),
        new("var line = new Line(\"A-1\", 2);", "line.ShouldBeSameAs(new Line(\"A-1\", 2));"),
        new("var line = new Line(\"A-1\", 2); var copy = line;", "line.ShouldNotBeSameAs(copy);"),
        new("Line? line = null;", "line.ShouldBeSameAs(null);"),

        new("object order = new PaidOrder(8);", "order.ShouldBeOfType<PaidOrder>();"),
        new("object order = new PaidOrder(8);", "order.ShouldBeOfType<Order>();"),
        new("object? none = null;", "none.ShouldBeOfType<Order>();"),
        new("object order = new PaidOrder(8);", "order.ShouldBeAssignableTo<Order>();"),
        new("object order = new Line(\"A-1\", 2);", "order.ShouldBeAssignableTo<Order>();"),
        new("object? none = null;", "none.ShouldBeAssignableTo<Order>();", Stricter: true),

        new("var shipping = \"Express\";", "shipping.ShouldStartWith(\"Exp\");"),
        new("var shipping = \"Express\";", "shipping.ShouldStartWith(\"exp\");", Stricter: true),
        new("var shipping = \"Express\";", "shipping.ShouldStartWith(\"exp\", Case.Sensitive);"),
        new("var shipping = \"Express\";", "shipping.ShouldStartWith(\"press\");"),
        new("string? none = null;", "none.ShouldStartWith(\"a\");"),
        new("var shipping = \"Express\";", "shipping.ShouldEndWith(\"PRESS\");", Stricter: true),
        new("var shipping = \"Express\";", "shipping.ShouldEndWith(\"ress\");"),
        new("var shipping = \"Express\";", "shipping.ShouldEndWith(\"Exp\");"),
        new("var shipping = \"Express\";", "shipping.ShouldContain(\"PRE\");", Stricter: true),
        new("var shipping = \"Express\";", "shipping.ShouldContain(\"pre\");"),
        new("var shipping = \"Express\";", "shipping.ShouldContain(\"\");", Stricter: true),
        new("var shipping = \"Express\";", "shipping.ShouldContain(\"x1\");"),
        new("string? none = null;", "none.ShouldContain(\"a\");"),
        new("var shipping = \"Express\";", "shipping.ShouldNotContain(\"pre\", Case.Sensitive);"),
        new("var shipping = \"Express\";", "shipping.ShouldNotContain(\"PRE\", Case.Sensitive);"),
        new("string? none = null;", "none.ShouldNotContain(\"a\", Case.Sensitive);"),
        new("string? none = null;", "none.ShouldNotBe(\"a\");"),
        new("string? none = null;", "none.ShouldBeNullOrEmpty();"),
        new("string? none = null;", "none.ShouldBeNullOrWhiteSpace();"),
        new("var shipping = \"\";", "shipping.ShouldBeNullOrEmpty();"),
        new("var shipping = \"Express\";", "shipping.ShouldBeNullOrEmpty();"),
        new("var shipping = \" \";", "shipping.ShouldBeNullOrEmpty();"),
        new("var shipping = \" \";", "shipping.ShouldBeNullOrWhiteSpace();"),
        new("string? none = null;", "none.ShouldNotBeNullOrEmpty();"),
        new("var shipping = \" \";", "shipping.ShouldNotBeNullOrWhiteSpace();"),
        new("string? none = null;", "none.ShouldBeEmpty();"),
        new("var shipping = \"\";", "shipping.ShouldBeEmpty();"),
        new("string? none = null;", "none.ShouldNotBeEmpty();"),

        new("var lines = new List<int> { 10, 20 };", "lines.ShouldContain(10);"),
        new("var lines = new List<int> { 10, 20 };", "lines.ShouldContain(30);"),
        new("var lines = new List<int> { 10, 20 };", "lines.ShouldNotContain(10);"),
        new("var lines = new List<int> { 10, 20 };", "lines.ShouldNotContain(30);"),
        new("string[] tags = [\"a\", \"B\"];", "tags.ShouldContain(\"b\");"),
        new("string[] tags = [\"a\", \"B\"];", "tags.ShouldNotContain(\"B\");"),
        new("int[] lines = [];", "lines.ShouldBeEmpty();"),
        new("var lines = new List<int> { 10 };", "lines.ShouldBeEmpty();"),
        new("var lines = new List<int> { 10 };", "lines.ShouldNotBeEmpty();"),
        new("List<int>? none = null;", "none.ShouldBeEmpty();"),
        new("List<int>? none = null;", "none.ShouldNotBeEmpty();"),
        new("var lines = new List<int> { 10, 20 };", "lines.ShouldHaveSingleItem();"),
        new("var lines = new List<int> { 10 };", "lines.ShouldHaveSingleItem();"),
        new("List<int>? none = null;", "none.ShouldHaveSingleItem();"),
        new("var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [\"a\"] = 1 };", "index.ShouldContainKey(\"A\");"),
        new("var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [\"a\"] = 1 };", "index.ShouldNotContainKey(\"A\");"),
        new("var index = new Dictionary<string, int> { [\"a\"] = 1 };", "index.ShouldContainKey(\"b\");"),
        new("IDictionary<string, int> index = new Dictionary<string, int> { [\"a\"] = 1 };", "index.ShouldNotContainKey(\"b\");"),
        new("Dictionary<string, int>? none = null;", "none!.ShouldNotContainKey(\"b\");"),
        new("List<int>? none = null;", "none!.ShouldNotContain(1);"),
        new("int[]? none = null;", "none!.ShouldContain(1);"),

        new("", "Should.Throw<InvalidOperationException>(() => Thrower.Fail());"),
        new("", "Should.Throw<Exception>(() => Thrower.Fail());"),
        new("", "Should.Throw<ArgumentException>(() => Thrower.Fail());"),
        new("", "Should.Throw<Exception>(() => Thrower.Nothing());"),
        new("", "Should.Throw<InvalidOperationException>(() => Thrower.Value());"),
        new("", "Should.Throw<FormatException>(() => Thrower.Aggregate());"),
        new("Action fail = Thrower.Fail;", "fail.ShouldThrow<InvalidOperationException>();"),
        new("Action nothing = Thrower.Nothing;", "nothing.ShouldThrow<InvalidOperationException>();"),
        new("", "await Should.ThrowAsync<InvalidOperationException>(() => Thrower.FailAsync());"),
        new("", "await Should.ThrowAsync<ArgumentException>(() => Thrower.FailAsync());"),
        new("", "await Should.ThrowAsync<InvalidOperationException>(() => Thrower.NothingAsync());"),
        new("", "await Should.ThrowAsync<InvalidOperationException>(() => Thrower.FailAtOnce());"),
        new("", "await Should.ThrowAsync<OperationCanceledException>(() => Task.FromCanceled(new CancellationToken(true)));"),
        new("var task = Thrower.FailAsync();", "await task.ShouldThrowAsync<InvalidOperationException>();"),
        new("var task = Thrower.NothingAsync();", "await Should.ThrowAsync<InvalidOperationException>(task);"),
        new("Func<Task> fail = Thrower.FailAsync;", "await fail.ShouldThrowAsync<InvalidOperationException>();"),
    ];

    private static readonly Lazy<Task<Runs>> Compiled = new(Compile);

    public static IEnumerable<int> CaseIndexes => Enumerable.Range(0, Cases.Count);

    [VerifyTest, RowSource(nameof(CaseIndexes))]
    public async Task Each_rewrite_fails_wherever_the_Shouldly_call_fails(int index)
    {
        var runs = await Compiled.Value;
        var @case = Cases[index];

        var shouldly = await Outcome(runs.Shouldly, index);
        var rewritten = await Outcome(runs.Rewritten, index);

        var shown = $"{@case.Setup} {@case.Check} -> {runs.Text[index]}: Shouldly {shouldly}, rewrite {rewritten}";
        Assert.False(shouldly == "fails" && rewritten == "passes", "The rewrite passes where Shouldly fails. " + shown);
        Assert.True(@case.Stricter ? shouldly == "passes" && rewritten == "fails" : shouldly == rewritten, (@case.Stricter ? "The case is marked stricter. " : "The outcomes differ. ") + shown);
    }

    [VerifyTest]
    public async Task Each_case_is_rewritten_and_the_rewrite_builds()
    {
        var runs = await Compiled.Value;

        Assert.Equal(Cases.Count, runs.Text.Count);
        Assert.DoesNotContain(runs.Text, text => System.Text.RegularExpressions.Regex.IsMatch(text, @"\.Should[A-Z]|\bShould\."));
    }

    private static async Task<string> Outcome(Assembly assembly, int index)
    {
        var method = assembly.GetType("Cases")!.GetMethod("Case" + index)!;
        Task run;
        using (ExecutionContext.SuppressFlow())
        {
            run = Task.Run(() => (Task)method.Invoke(null, null)!);
        }

        try
        {
            await run;
            return "passes";
        }
        catch (Exception)
        {
            return "fails";
        }
    }

    private static async Task<Runs> Compile()
    {
        var source = Source();
        var rewritten = await ShouldlyFix.FixAll(source, CancellationToken.None);
        var text = Bodies(rewritten);
        return new Runs(Load(source, "ShouldlyCases"), Load(rewritten, "RewrittenCases"), text);
    }

    private static string Source()
    {
        var methods = Cases.Select((@case, index) =>
            $"    public static async Task Case{index}()\n    {{\n        {@case.Setup}\n        {@case.Check}\n        await Task.CompletedTask;\n    }}\n");
        return """
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;
            using Shouldly;

            public static class Cases
            {

            """ + string.Join("\n", methods) + "}\n" + ShouldlyCodeFixSpecs.Types;
    }

    /// <summary>The second line of each case's body in the rewritten source, which holds the rewritten check.</summary>
    private static IReadOnlyList<string> Bodies(string rewritten)
    {
        var lines = rewritten.Split('\n');
        var bodies = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].TrimStart().StartsWith("public static async Task Case", StringComparison.Ordinal))
            {
                bodies.Add(lines[i + 3].Trim());
            }
        }

        return bodies;
    }

    private static Assembly Load(string source, string name)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source, GeneratorHarness.ParseOptions)],
            ShouldlyFix.References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        stream.Position = 0;
        return AssemblyLoadContext.Default.LoadFromStream(stream);
    }

    private sealed record Runs(Assembly Shouldly, Assembly Rewritten, IReadOnlyList<string> Text);
}
