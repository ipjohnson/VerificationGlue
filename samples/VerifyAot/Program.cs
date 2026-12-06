using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

#region verify-under-native-aot
var total = 40;
var failure = Throws<VerifyException>(() => total.Should().Be(30, "a refund restores the total"));
Console.WriteLine(failure.Message);
#endregion

failure.Message.Should().Be("""
    check     total.Should().Be(30)
    at        Program.cs:7
    actual    total = 40
    expected  30
    because   a refund restores the total
    detail    10 more than expected
    """);

var wrong = Throws<VerifyException>(() => Throws<InvalidOperationException>(() => throw new FormatException("bad digit")));
wrong.Message.Should().Be("""
    Throws failed: () => throw new FormatException("bad digit")
      expected InvalidOperationException
      it threw System.FormatException: bad digit
      at Program.cs:20
    """);

var none = await ThrowsAsync<VerifyException>(() => ThrowsAsync<TimeoutException>(() => Task.CompletedTask));
none.Message.Should().Be("""
    ThrowsAsync failed: () => Task.CompletedTask
      expected TimeoutException
      no exception was thrown
      at Program.cs:28
    """);

var derived = Throws<VerifyException>(() => ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("name")));
derived.Message.Should().Be("""
    ThrowsExactly failed: () => throw new ArgumentNullException("name")
      expected exactly ArgumentException, but ArgumentNullException was thrown
      at Program.cs:36
    """);

var derivedAsync = await ThrowsAsync<VerifyException>(() => ThrowsExactlyAsync<ArgumentException>(() => Task.FromException(new ArgumentNullException("name"))));
derivedAsync.Message.Should().Be("""
    ThrowsExactlyAsync failed: () => Task.FromException(new ArgumentNullException("name"))
      expected exactly ArgumentException, but ArgumentNullException was thrown
      at Program.cs:43
    """);

List<string> names = ["Ann", "Bo"];
var several = Throws<VerifyException>(() => Single(names));
several.Message.Should().Be("""
    Single failed: names
      expected one item, but found 2: ["Ann", "Bo"]
      at Program.cs:51
    """);

var noMatch = Throws<VerifyException>(() => Single(names, n => n.Length > 5));
noMatch.Message.Should().Be("""
    Single failed: names, n => n.Length > 5
      expected one match, but found 0
      at Program.cs:58
    """);

object shape = new List<int>();
var wrongType = Throws<VerifyException>(() => Is<Dictionary<string, int>>(shape));
wrongType.Message.Should().Be("""
    Is failed: shape
      expected Dictionary<String, Int32>, but it was List<Int32>
      at Program.cs:66
    """);

string? label = null;
var missing = Throws<VerifyException>(() => NotNull(label));
missing.Message.Should().Be("""
    NotNull failed: label
      at Program.cs:74
    """);

int? count = null;
var noValue = Throws<VerifyException>(() => NotNull(count));
noValue.Message.Should().Be("""
    NotNull failed: count
      at Program.cs:81
    """);

Single(names, n => n.Length == 2).Should().Be("Bo");
Is<List<int>>(shape).Should().BeEmpty();
NotNull((int?)3).Should().Be(3);

// A VerifyScope collects the failure of each fluent check and reports them all when it ends.
var shipping = "standard";
var scoped = Throws<VerifyException>(() =>
{
    using (VerifyScope.Begin())
    {
        total.Should().Be(30);
        shipping.Should().Be("express");
        names.Should().HaveCount(2);
    }
});
scoped.Message.Should().Be("""
    2 checks failed

    check     total.Should().Be(30)
    at        Program.cs:97
    actual    total = 40
    expected  30
    detail    10 more than expected

    check     shipping.Should().Be("express")
    at        Program.cs:98
    actual    shipping = "standard"
    expected  "express"
    detail    first difference at index 0: 's' in actual, 'e' in expected
    """);
scoped.Failures.Should().HaveCount(2);

// VerifyEquivalent calls a generated comparer, which compares lists and arrays item by item. docs/guide/verify-equivalent.md has the same message.
var parsed = new Invoice(7, [new InvoiceLine("A-1", 1)], ["gift", "fragile"]);
var expectedInvoice = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 3)], ["gift"]);
var notEquivalent = Throws<VerifyException>(() => VerifyEquivalent(parsed, expectedInvoice));
notEquivalent.Message.Should().Be("""
    VerifyEquivalent failed: parsed is not equivalent to expectedInvoice
      Lines: expected 2 items, found 1 item
      Lines[0].Quantity: expected 2, found 1
      Tags: expected 1 item, found 2 items
      at Program.cs:122
    """);

// A dictionary compares by key and a set compares without order. docs/guide/messages.md has the same lines.
var parsedStock = new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["fragile", "gift"]);
var expectedStock = new Stock(new() { ["gift"] = 5, ["card"] = 2 }, ["gift", "express"]);
var notEquivalentStock = Throws<VerifyException>(() => VerifyEquivalent(parsedStock, expectedStock));
notEquivalentStock.Message.Should().Be("""
    VerifyEquivalent failed: parsedStock is not equivalent to expectedStock
      Levels["gift"]: expected 5, found 3
      Levels: missing "card": 2
      Levels: extra "wrap": 1
      Tags: missing "express"
      Tags: extra "fragile"
      at Program.cs:134
    """);

// Fail throws with its message, file and line, in a lambda and at the end of a method that returns a value.
var stopped = Throws<VerifyException>(() => Fail("stop here"));
stopped.Message.Should().Be("""
    Fail: stop here
      at Program.cs:146
    """);

var failed = Throws<VerifyException>(() => FailChecks.Discount("unknown"));
failed.Message.Should().Be("""
    Fail: no discount for unknown
      at FailChecks.cs:14
    """);

FailChecks.Discount("gold").Should().Be(1);

// CheckEquivalent records its failure in the scope like a fluent check. docs/guide/messages.md has the same lines.
var collected = EquivalentChecks.CheckInScope();
collected.Message.Should().Be("""
    2 checks failed

    CheckEquivalent failed: parsed is not equivalent to expected
      Lines[0].Quantity: expected 2, found 1
      at EquivalentChecks.cs:15

    check     parsed.Lines.Should().HaveCount(2)
    at        EquivalentChecks.cs:17
    actual    parsed.Lines = [InvoiceLine { Sku = A-1, Quantity = 1 }]
    expected  count 2
    detail    count 1
    """);

// IgnoreEach skips a member of each item of one list, and Unordered still counts duplicates. EquivalentChecks.cs has the checks.
EquivalentChecks.IgnoreEachLine();

// A DTO against anonymous objects, with a tolerance for one member. EquivalentChecks.cs has the checks.
OtherTypeChecks.Run();

// A failure inside a [VerifyHelper] method names each line that called it. HelperChecks.cs has the checks.
await HelperChecks.Run();

// Allocated and AllocatedAsync measure bytes under Native AOT. AllocationChecks.cs has the checks.
await AllocationChecks.Run();

// MonitorEvent records the raises of a real object's events under Native AOT. EventChecks.cs has the checks.
EventChecks.Run();

Console.WriteLine("VerifyAot passed.");

public sealed record InvoiceLine(string Sku, int Quantity);

public sealed record Invoice(int Id, List<InvoiceLine> Lines, string[] Tags);

public sealed record Stock(Dictionary<string, int> Levels, HashSet<string> Tags);
