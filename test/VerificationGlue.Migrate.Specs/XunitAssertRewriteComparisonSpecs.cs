using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Migrate.Specs;

/// <summary>
/// Runs each xunit <c>Assert</c> call of <see cref="Cases"/> and the check that <c>XunitAssertCodeFix</c>
/// writes for it. A rewrite must fail wherever the <c>Assert</c> call fails. A case marked stricter must
/// pass under <c>Assert</c> and fail after the rewrite, and every other case must give the same outcome
/// under both. A skip is an outcome of its own.
/// </summary>
public class XunitAssertRewriteComparisonSpecs
{
    /// <summary>One call and the values it runs on. <c>Stricter</c> marks a rewrite that fails where <c>Assert</c> passes.</summary>
    public sealed record Case(string Setup, string Check, bool Stricter = false);

    public static readonly IReadOnlyList<Case> Cases =
    [
        new("var total = 40;", "Assert.Equal(40, total);"),
        new("var total = 40;", "Assert.Equal(41, total);"),
        new("var total = 40;", "Assert.Equal(39, total - 1);"),
        new("var total = 40;", "Assert.Equal(40, -total);"),
        new("long count = 3;", "Assert.Equal(3, count);"),
        new("long count = 3;", "Assert.Equal(4, count);"),
        new("short count = 3;", "Assert.Equal((short)3, count);"),
        new("double ratio = double.NaN;", "Assert.Equal(double.NaN, ratio);"),
        new("double ratio = -0.0;", "Assert.Equal(0.0, ratio);"),
        new("double ratio = 0.1 + 0.2;", "Assert.Equal(0.3, ratio);"),
        new("float ratio = float.NaN;", "Assert.Equal(float.NaN, ratio);"),
        new("decimal price = 1.0m;", "Assert.Equal(1.00m, price);"),
        new("int? maybe = null;", "Assert.Equal(5, maybe);"),
        new("int? maybe = 5;", "Assert.Equal(5, maybe);"),
        new("int? maybe = null; int? none = null;", "Assert.Equal(none, maybe);"),
        new("double? ratio = double.NaN;", "Assert.Equal(double.NaN, ratio);"),
        new("string name = \"Order\";", "Assert.Equal(\"order\", name);"),
        new("string name = \"Order\";", "Assert.Equal(\"Order\", name);"),
        new("string? none = null;", "Assert.Equal(null, none);"),
        new("string? none = null;", "Assert.Equal(\"\", none);"),
        new("string name = \"e\\u0301\";", "Assert.Equal(\"\\u00e9\", name);"),
        new("var day = DayOfWeek.Monday;", "Assert.Equal(DayOfWeek.Tuesday, day);"),
        new("var day = DayOfWeek.Monday;", "Assert.Equal(DayOfWeek.Monday, day);"),
        new("var letter = 'a';", "Assert.Equal('A', letter);"),
        new("var paid = true;", "Assert.Equal(false, paid);"),
        new("var placed = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);", "Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local), placed);"),
        new("var placed = new DateTime(2026, 1, 1);", "Assert.Equal(new DateTime(2026, 1, 1).AddTicks(1), placed);"),
        new("DateTime? placed = null;", "Assert.Equal(new DateTime(2026, 1, 1), placed);"),
        new("var placed = new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.FromHours(1));", "Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), placed);"),
        new("var placed = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(1));", "Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), placed);"),
        new("var wait = TimeSpan.FromSeconds(2);", "Assert.Equal(TimeSpan.FromMilliseconds(2000), wait);"),
        new("var id = Guid.Empty;", "Assert.Equal(Guid.NewGuid(), id);"),
        new("var on = new DateOnly(2026, 1, 1);", "Assert.Equal(new DateOnly(2026, 1, 2), on);"),
        new("var line = new Line(\"A-1\", 2);", "Assert.Equal(new Line(\"A-1\", 2), line);"),
        new("var line = new Line(\"A-1\", 2);", "Assert.Equal(new Line(\"A-1\", 3), line);"),
        new("Order order = new PaidOrder(7);", "Assert.Equal(new Order(7), order);"),
        new("var order = new Order(7);", "Assert.Equal(new PaidOrder(7), order);"),
        new("var point = new Point(1, 2);", "Assert.Equal(new Point(1, 2), point);"),
        new("var point = new Point(1, 2);", "Assert.Equal(new Point(1, 3), point);"),
        new("var holder = new Holder(new List<int> { 1 });", "Assert.Equal(new Holder(new List<int> { 1 }), holder);"),
        new("var total = 40;", "Assert.NotEqual(40, total);"),
        new("var total = 40;", "Assert.NotEqual(41, total);"),
        new("string name = \"a\";", "Assert.NotEqual(\"a\", name);"),
        new("string name = \"a\";", "Assert.NotEqual(\"A\", name);"),
        new("string? none = null;", "Assert.NotEqual(null, none);"),
        new("double ratio = double.NaN;", "Assert.NotEqual(double.NaN, ratio);"),
        new("double ratio = -0.0;", "Assert.NotEqual(0.0, ratio);"),
        new("var placed = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);", "Assert.NotEqual(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local), placed);"),
        new("var placed = new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.FromHours(1));", "Assert.NotEqual(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), placed);"),
        new("var line = new Line(\"A-1\", 2);", "Assert.NotEqual(new Line(\"A-1\", 2), line);"),
        new("var point = new Point(1, 2);", "Assert.NotEqual(new Point(1, 2), point);"),

        new("var paid = false;", "Assert.True(paid);"),
        new("var paid = false;", "Assert.False(paid);"),
        new("var paid = false;", "Assert.True(paid, \"a paid order\");"),
        new("var paid = false;", "Assert.True(paid, \"{0} is not a format\");"),
        new("var paid = true;", "Assert.True(paid, null);"),
        new("var paid = true;", "Assert.False(!paid);"),
        new("var total = 40;", "Assert.True(total > 10);"),
        new("var total = 40;", "Assert.False(total > 10, $\"{total} is too big\");"),
        new("bool? flag = null;", "Assert.True(flag);"),
        new("bool? flag = null;", "Assert.False(flag);"),
        new("bool? flag = true;", "Assert.True(flag);"),
        new("bool? flag = false;", "Assert.False(flag, \"why\");"),

        new("string? none = null;", "Assert.Null(none);"),
        new("string? none = null;", "Assert.NotNull(none);"),
        new("string? name = \"a\";", "Assert.Null(name);"),
        new("string? name = \"a\";", "Assert.NotNull(name);"),
        new("int? maybe = 3;", "Assert.Null(maybe);"),
        new("int? maybe = 3;", "Assert.NotNull(maybe);"),
        new("int? maybe = null;", "Assert.Null(maybe);"),
        new("int? maybe = null;", "Assert.NotNull(maybe);"),
        new("int? maybe = null;", "var value = Assert.NotNull(maybe);"),
        new("int? maybe = 3;", "var value = Assert.NotNull(maybe);"),
        new("bool? flag = false;", "Assert.Null(flag);"),
        new("bool? flag = null;", "Assert.NotNull(flag);"),
        new("DateTime? placed = null;", "Assert.NotNull(placed);"),
        new("DateTime? placed = null;", "Assert.Null(placed);"),
        new("List<int>? none = null;", "Assert.Null(none);"),
        new("List<int>? none = null;", "Assert.NotNull(none);"),
        new("var lines = new List<int>();", "Assert.Null(lines);"),
        new("Dictionary<string, int>? none = null;", "Assert.NotNull(none);"),
        new("Line? line = null;", "Assert.NotNull(line);"),
        new("object? none = null;", "Assert.Null(none);"),

        new("object order = new PaidOrder(8);", "Assert.IsType<PaidOrder>(order);"),
        new("object order = new PaidOrder(8);", "Assert.IsType<Order>(order);"),
        new("object order = new PaidOrder(8);", "Assert.IsAssignableFrom<Order>(order);"),
        new("object order = new PaidOrder(8);", "Assert.IsAssignableFrom<Line>(order);"),
        new("object order = new PaidOrder(8);", "var paid = Assert.IsType<PaidOrder>(order);"),
        new("object? none = null;", "Assert.IsType<Order>(none);"),
        new("object? none = null;", "Assert.IsAssignableFrom<Order>(none);"),
        new("object boxed = 5;", "Assert.IsType<int>(boxed);"),
        new("object boxed = 5;", "Assert.IsType<int?>(boxed);"),
        new("object boxed = 5;", "Assert.IsAssignableFrom<int?>(boxed);"),
        new("object boxed = 5;", "Assert.IsAssignableFrom<IComparable>(boxed);"),
        new("object boxed = 5;", "Assert.IsType<IComparable>(boxed);"),
        new("object boxed = 5L;", "Assert.IsAssignableFrom<int>(boxed);"),

        new("", "Assert.Throws<InvalidOperationException>(() => Thrower.Fail());"),
        new("", "Assert.Throws<Exception>(() => Thrower.Fail());"),
        new("", "Assert.Throws<ArgumentException>(() => Thrower.Fail());"),
        new("", "Assert.Throws<InvalidOperationException>(() => Thrower.Nothing());"),
        new("", "Assert.Throws<InvalidOperationException>(() => Thrower.Value());"),
        new("", "Assert.Throws<InvalidOperationException>(() => Thrower.Number());"),
        new("", "Assert.Throws<FormatException>(() => Thrower.Aggregate());"),
        new("", "Assert.Throws<AggregateException>(() => Thrower.Aggregate());"),
        new("", "Assert.Throws<ArgumentNullException>(() => Thrower.ArgumentNull());"),
        new("", "Assert.Throws<ArgumentException>(() => Thrower.ArgumentNull());"),
        new("", "Assert.Throws<InvalidOperationException>(Thrower.Fail);"),
        new("Action fail = Thrower.Fail;", "Assert.Throws<InvalidOperationException>(fail);"),
        new("", "Assert.ThrowsAny<Exception>(() => Thrower.Fail());"),
        new("", "Assert.ThrowsAny<InvalidOperationException>(() => Thrower.Fail());"),
        new("", "Assert.ThrowsAny<ArgumentException>(() => Thrower.Fail());"),
        new("", "Assert.ThrowsAny<ArgumentException>(() => Thrower.ArgumentNull());"),
        new("", "Assert.ThrowsAny<Exception>(() => Thrower.Nothing());"),
        new("", "Assert.ThrowsAny<Exception>(() => Thrower.Value());"),
        new("", "Assert.ThrowsAny<FormatException>(() => Thrower.Aggregate());"),
        new("", "await Assert.ThrowsAsync<InvalidOperationException>(() => Thrower.FailAsync());"),
        new("", "await Assert.ThrowsAsync<Exception>(() => Thrower.FailAsync());"),
        new("", "await Assert.ThrowsAsync<InvalidOperationException>(() => Thrower.NothingAsync());"),
        new("", "await Assert.ThrowsAsync<InvalidOperationException>(() => Thrower.FailAtOnce());"),
        new("", "await Assert.ThrowsAsync<TaskCanceledException>(() => Task.FromCanceled(new CancellationToken(true)));"),
        new("", "await Assert.ThrowsAsync<OperationCanceledException>(() => Task.FromCanceled(new CancellationToken(true)));"),
        new("Func<Task> fail = Thrower.FailAsync;", "await Assert.ThrowsAsync<InvalidOperationException>(fail);"),
        new("", "await Assert.ThrowsAnyAsync<Exception>(() => Thrower.FailAsync());"),
        new("", "await Assert.ThrowsAnyAsync<ArgumentException>(() => Thrower.FailAsync());"),
        new("", "await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.FromCanceled(new CancellationToken(true)));"),
        new("", "await Assert.ThrowsAnyAsync<Exception>(() => Thrower.NothingAsync());"),
        new("", "await Assert.ThrowsAnyAsync<InvalidOperationException>(() => Thrower.FailAtOnce());"),
        new("", "Assert.Equal(5, await Thrower.FiveAsync());"),
        new("", "Assert.Equal(6, await Thrower.FiveAsync());"),

        new("var lines = new List<int> { 1, 2 };", "Assert.Contains(2, lines);"),
        new("var lines = new List<int> { 1, 2 };", "Assert.Contains(3, lines);"),
        new("var lines = new List<int> { 1, 2 };", "Assert.DoesNotContain(2, lines);"),
        new("var lines = new List<int> { 1, 2 };", "Assert.DoesNotContain(3, lines);"),
        new("List<int> none = null!;", "Assert.Contains(1, none);"),
        new("int[] none = null!;", "Assert.DoesNotContain(1, none);"),
        new("double[] ratios = { double.NaN };", "Assert.Contains(double.NaN, ratios);"),
        new("double[] ratios = { double.NaN };", "Assert.DoesNotContain(double.NaN, ratios);"),
        new("double[] ratios = { -0.0 };", "Assert.Contains(0.0, ratios);"),
        new("string?[] names = { \"a\", null }; string? none = null;", "Assert.Contains(none, names);"),
        new("string?[] names = { \"a\" }; string? none = null;", "Assert.Contains(none, names);"),
        new("string[] names = { \"a\" };", "Assert.DoesNotContain(\"A\", names);"),
        new("var lines = new List<Line> { new(\"A-1\", 2) };", "Assert.Contains(new Line(\"A-1\", 2), lines);"),
        new("Order[] orders = { new PaidOrder(7) };", "Assert.Contains(new Order(7), orders);"),
        new("var points = new List<Point> { new(1, 2) };", "Assert.DoesNotContain(new Point(1, 2), points);"),
        new("var holders = new List<Holder> { new(new List<int> { 1 }) };", "Assert.DoesNotContain(new Holder(new List<int> { 1 }), holders);"),

        new("string name = \"e\\u0301x\";", "Assert.StartsWith(\"e\", name, StringComparison.Ordinal);"),
        new("string name = \"Order\";", "Assert.StartsWith(\"order\", name, StringComparison.Ordinal);"),
        new("string? none = null;", "Assert.StartsWith(\"a\", none, StringComparison.Ordinal);"),
        new("string name = \"Order\";", "Assert.StartsWith(null, name, StringComparison.Ordinal);"),
        new("string name = \"Order\";", "Assert.EndsWith(\"der\", name, StringComparison.Ordinal);"),
        new("string name = \"Order\\r\\n\";", "Assert.EndsWith(\"\\n\", name, StringComparison.Ordinal);"),
        new("string? none = null;", "Assert.EndsWith(\"a\", none, StringComparison.Ordinal);"),
        new("string name = \"Order\";", "Assert.Contains(\"rde\", name, StringComparison.Ordinal);"),
        new("string name = \"Order\";", "Assert.Contains(\"RDE\", name, StringComparison.Ordinal);"),
        new("string name = \"a\\u00ADb\";", "Assert.Contains(\"ab\", name, StringComparison.Ordinal);"),
        new("string name = \"a\\u00ADb\";", "Assert.DoesNotContain(\"ab\", name, StringComparison.Ordinal);"),
        new("string? none = null;", "Assert.Contains(\"a\", none, StringComparison.Ordinal);"),
        new("string? none = null;", "Assert.DoesNotContain(\"a\", none, StringComparison.Ordinal);"),
        new("string name = \"Order\";", "Assert.DoesNotContain(\"rde\", name, StringComparison.Ordinal);"),
        new("string name = \"Order\";", "Assert.Contains(\"\", name, StringComparison.Ordinal);", Stricter: true),
        new("string name = \"Order\";", "Assert.DoesNotContain(\"\", name, StringComparison.Ordinal);"),
        new("string? none = null;", "Assert.DoesNotContain(\"\", none, StringComparison.Ordinal);", Stricter: true),

        new("var stock = new Dictionary<string, int> { [\"a\"] = 1 };", "Assert.Contains(\"a\", stock);"),
        new("var stock = new Dictionary<string, int> { [\"a\"] = 1 };", "Assert.Contains(\"b\", stock);"),
        new("var stock = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [\"a\"] = 1 };", "Assert.Contains(\"A\", stock);"),
        new("var stock = new Dictionary<string, int>(); string none = null!;", "Assert.Contains(none, stock);"),
        new("IDictionary<int, string> stock = new SortedDictionary<int, string> { [1] = \"a\" };", "Assert.Contains(1, stock);"),
        new("IDictionary<int, string> stock = new SortedDictionary<int, string> { [1] = \"a\" };", "Assert.Contains(2, stock);"),

        new("var lines = new List<int>();", "Assert.Empty(lines);"),
        new("var lines = new List<int>();", "Assert.NotEmpty(lines);"),
        new("int[] lines = { 1 };", "Assert.Empty(lines);"),
        new("int[] lines = { 1 };", "Assert.NotEmpty(lines);"),
        new("List<int> none = null!;", "Assert.Empty(none);"),
        new("List<int> none = null!;", "Assert.NotEmpty(none);"),
        new("string name = \"\";", "Assert.Empty(name);"),
        new("string name = \"\";", "Assert.NotEmpty(name);"),
        new("string name = \" \";", "Assert.Empty(name);"),
        new("string name = \" \";", "Assert.NotEmpty(name);"),
        new("string none = null!;", "Assert.Empty(none);"),
        new("string none = null!;", "Assert.NotEmpty(none);"),
        new("var stock = new Dictionary<string, int>();", "Assert.Empty(stock);"),
        new("var lines = new HashSet<int> { 1 };", "Assert.NotEmpty(lines);"),
        new("IEnumerable<int> lines = Enumerable.Empty<int>();", "Assert.NotEmpty(lines);"),

        new("var lines = new List<int> { 7 };", "if (Assert.Single(lines) != 7) throw new InvalidOperationException();"),
        new("var lines = new List<int>();", "Assert.Single(lines);"),
        new("var lines = new List<int> { 1, 2 };", "Assert.Single(lines);"),
        new("List<int> none = null!;", "Assert.Single(none);"),
        new("IEnumerable<int> lines = Enumerable.Range(1, 3);", "if (Assert.Single(lines, line => line % 2 == 0) != 2) throw new InvalidOperationException();"),
        new("IEnumerable<int> lines = Enumerable.Range(1, 3);", "Assert.Single(lines, line => line > 1);"),
        new("IEnumerable<int> lines = Enumerable.Range(1, 3);", "Assert.Single(lines, line => line > 5);"),

        new("var total = 40;", "Assert.InRange(total, 1, 100);"),
        new("var total = 40;", "Assert.InRange(total, 40, 40);"),
        new("var total = 40;", "Assert.InRange(total, 41, 100);"),
        new("var total = 40;", "Assert.InRange(total, 1, 39);"),
        new("var total = 40;", "Assert.InRange(total, 100, 1);"),
        new("double ratio = double.NaN;", "Assert.InRange(ratio, 0.0, 1.0);"),
        new("double ratio = 0.5;", "Assert.InRange(ratio, double.NaN, 1.0);", Stricter: true),
        new("double ratio = 0.5;", "Assert.InRange(ratio, 0.0, double.NaN);"),
        new("double ratio = -0.0;", "Assert.InRange(ratio, 0.0, 1.0);"),
        new("float ratio = float.PositiveInfinity;", "Assert.InRange(ratio, 0f, float.MaxValue);"),
        new("decimal price = 1.0m;", "Assert.InRange(price, 1.00m, 1.00m);"),
        new("var letter = 'b';", "Assert.InRange(letter, 'a', 'c');"),
        new("var letter = 'b';", "Assert.InRange(letter, 'c', 'd');"),
        new("var placed = new DateTime(2026, 1, 1);", "Assert.InRange(placed, new DateTime(2026, 1, 2), DateTime.MaxValue);"),
        new("var placed = new DateTime(2026, 1, 1);", "Assert.InRange(placed, DateTime.MinValue, new DateTime(2026, 1, 1));"),
        new("var placed = new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.FromHours(1));", "Assert.InRange(placed, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));"),
        new("var wait = TimeSpan.FromSeconds(2);", "Assert.InRange(wait, TimeSpan.Zero, TimeSpan.FromSeconds(1));"),

        new("var lines = new List<int> { 1, 2 };", "Assert.Equal(new List<int> { 1, 2 }, lines);"),
        new("var lines = new List<int> { 1, 2 };", "Assert.Equal(new List<int> { 2, 1 }, lines);"),
        new("var lines = new List<int> { 1, 2 };", "Assert.Equal(new List<int> { 1 }, lines);"),
        new("int[] lines = { 1, 2 };", "Assert.Equal(new[] { 1, 2 }, lines);"),
        new("int[] lines = { 1, 2 };", "Assert.Equal(new[] { 1, 2, 3 }, lines);"),
        new("int[] lines = { };", "Assert.Equal(new int[0], lines);"),
        new("double[] ratios = { double.NaN, -0.0 };", "Assert.Equal(new[] { double.NaN, 0.0 }, ratios);"),
        new("string?[] names = { \"a\", null };", "Assert.Equal(new string?[] { \"a\", null }, names);"),
        new("var names = new List<string> { \"a\" };", "Assert.Equal(new[] { \"A\" }, names);"),
        new("var names = new List<string> { \"a\" };", "Assert.Equal(new[] { \"a\" }, names);"),
        new("List<int> none = null!;", "Assert.Equal(new List<int>(), none);"),
        new("List<int> none = null!; List<int> expected = null!;", "Assert.Equal(expected, none);", Stricter: true),
        new("var lines = new List<Line> { new(\"A-1\", 2) };", "Assert.Equal(new List<Line> { new(\"A-1\", 2) }, lines);"),
        new("Order[] orders = { new PaidOrder(7) };", "Assert.Equal(new Order[] { new Order(7) }, orders);"),
        new("var points = new List<Point> { new(1, 2) };", "Assert.Equal(new List<Point> { new(1, 2) }, points);"),
        new("var holders = new List<Holder> { new(new List<int> { 1 }) };", "Assert.Equal(new List<Holder> { new(new List<int> { 1 }) }, holders);"),
        new("var days = new List<DayOfWeek> { DayOfWeek.Monday };", "Assert.Equal(new[] { DayOfWeek.Monday }, days);"),

        new("double tax = 4.004;", "Assert.Equal(4.0, tax, 0.01);"),
        new("double tax = 4.004;", "Assert.Equal(4.0, tax, 0.001);"),
        new("double tax = 3.996;", "Assert.Equal(4.0, tax, 0.01);"),
        new("double tax = double.NaN;", "Assert.Equal(4.0, tax, 0.01);"),
        new("double tax = double.PositiveInfinity;", "Assert.Equal(4.0, tax, 0.01);"),
        new("double tax = double.PositiveInfinity;", "Assert.Equal(4.0, tax, double.PositiveInfinity);"),
        new("double tax = 4;", "Assert.Equal(4.0, tax, -1.0);"),
        new("double tax = 4;", "Assert.Equal(4.0, tax, double.NaN);"),
        new("double tax = 4;", "Assert.Equal(4, tax, 0.0);"),
        new("double tax = -0.0;", "Assert.Equal(0.0, tax, 0.0);"),

        new("", "Assert.Skip(\"Gift cards are not supported yet.\");"),
        new("var windows = true;", "Assert.SkipWhen(windows, \"Windows writes CRLF line endings.\");"),
        new("var windows = false;", "Assert.SkipWhen(windows, \"Windows writes CRLF line endings.\");"),
        new("var ready = false;", "Assert.SkipUnless(ready, $\"ready is {ready}\");"),
        new("var ready = true;", "Assert.SkipUnless(ready, $\"ready is {ready}\");"),
        new("string reason = null!;", "Assert.Skip(reason);"),
    ];

    private static readonly Lazy<Task<Runs>> Compiled = new(Compile);

    public static IEnumerable<int> CaseIndexes => Enumerable.Range(0, Cases.Count);

    [VerifyTest, RowSource(nameof(CaseIndexes))]
    public async Task Each_rewrite_fails_wherever_the_Assert_call_fails(int index)
    {
        var runs = await Compiled.Value;
        var @case = Cases[index];

        var assert = await Outcome(runs.Original, index);
        var rewritten = await Outcome(runs.Rewritten, index);

        var shown = $"{@case.Setup} {@case.Check} -> {runs.Text[index]}: Assert {assert}, rewrite {rewritten}";
        Assert.False(assert == "fails" && rewritten == "passes", "The rewrite passes where Assert fails. " + shown);
        Assert.True(@case.Stricter ? assert == "passes" && rewritten == "fails" : assert == rewritten, (@case.Stricter ? "The case is marked stricter. " : "The outcomes differ. ") + shown);
    }

    [VerifyTest]
    public async Task Each_case_is_rewritten_and_the_rewrite_builds()
    {
        var runs = await Compiled.Value;

        Assert.Equal(Cases.Count, runs.Text.Count);
        Assert.DoesNotContain(runs.Text, text => text.Contains("Assert.", StringComparison.Ordinal));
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
        catch (Exception exception) when (exception.GetType().Name == "SkipException")
        {
            // xunit's Assert.Skip and VerificationGlue.Tests' Skip each throw a SkipException of their own.
            return "skips";
        }
        catch (Exception)
        {
            return "fails";
        }
    }

    private static async Task<Runs> Compile()
    {
        var source = Source();
        var rewritten = await XunitAssertFix.FixAll(source, CancellationToken.None);
        var text = Bodies(rewritten);
        return new Runs(Load(source, "XunitAssertCases"), Load(rewritten, "XunitAssertRewrittenCases"), text);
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
            using Xunit;

            public static class Cases
            {

            """ + string.Join("\n", methods) + "}\n" + XunitAssertCodeFixSpecs.Types;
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
            [CSharpSyntaxTree.ParseText(source, MigrateHarness.ParseOptions)],
            XunitAssertFix.References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        stream.Position = 0;
        return AssemblyLoadContext.Default.LoadFromStream(stream);
    }

    private sealed record Runs(Assembly Original, Assembly Rewritten, IReadOnlyList<string> Text);
}
