using VerificationGlue;
using static VerificationGlue.VerifySyntax;

#region verify-under-native-aot
var total = 40;
var failure = Throws<VerifyException>(() => Verify(total == 30, $"total is {total}"));
Console.WriteLine(failure.Message);
#endregion

Verify(failure.Message == """
    Verify failed: total == 30
      expected total to equal 30
      total is 40
      at Program.cs:6
    """);

var wrong = Throws<VerifyException>(() => Throws<InvalidOperationException>(() => throw new FormatException("bad digit")));
Verify(wrong.Message == """
    Throws failed: () => throw new FormatException("bad digit")
      expected throw new FormatException("bad digit") to throw InvalidOperationException
      it threw System.FormatException: bad digit
      at Program.cs:17
    """);

var none = await ThrowsAsync<VerifyException>(() => ThrowsAsync<TimeoutException>(() => Task.CompletedTask));
Verify(none.Message == """
    ThrowsAsync failed: () => Task.CompletedTask
      expected Task.CompletedTask to throw TimeoutException
      no exception was thrown
      at Program.cs:25
    """);

var derived = Throws<VerifyException>(() => ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("name")));
Verify(derived.Message == """
    ThrowsExactly failed: () => throw new ArgumentNullException("name")
      expected exactly ArgumentException, but ArgumentNullException was thrown
      at Program.cs:33
    """);

var derivedAsync = await ThrowsAsync<VerifyException>(() => ThrowsExactlyAsync<ArgumentException>(() => Task.FromException(new ArgumentNullException("name"))));
Verify(derivedAsync.Message == """
    ThrowsExactlyAsync failed: () => Task.FromException(new ArgumentNullException("name"))
      expected exactly ArgumentException, but ArgumentNullException was thrown
      at Program.cs:40
    """);

List<string> names = ["Ann", "Bo"];
var several = Throws<VerifyException>(() => Single(names));
Verify(several.Message == """
    Single failed: names
      expected one item, but found 2: ["Ann", "Bo"]
      at Program.cs:48
    """);

var noMatch = Throws<VerifyException>(() => Single(names, n => n.Length > 5));
Verify(noMatch.Message == """
    Single failed: names, n => n.Length > 5
      expected one match, but found 0
      at Program.cs:55
    """);

object shape = new List<int>();
var wrongType = Throws<VerifyException>(() => Is<Dictionary<string, int>>(shape));
Verify(wrongType.Message == """
    Is failed: shape
      expected Dictionary<String, Int32>, but it was List<Int32>
      at Program.cs:63
    """);

string? label = null;
var missing = Throws<VerifyException>(() => NotNull(label));
Verify(missing.Message == """
    NotNull failed: label
      at Program.cs:71
    """);

int? count = null;
var noValue = Throws<VerifyException>(() => NotNull(count));
Verify(noValue.Message == """
    NotNull failed: count
      at Program.cs:78
    """);

// Tier 3: the rewritten copy of a [Verify] method adds the tolerance line before the values.
var apart = Throws<VerifyException>(() => ToleranceChecks.VerifyLeft(new Box(120.5625, 40)));
Verify(apart.Message == """
    Verify failed: Math.Abs(box.X - 120.5) <= 0.01
      box.X differs from 120.5 by 0.0625, tolerance 0.01
      Math.Abs(box.X - 120.5) → 0.0625
      box.X - 120.5           → 0.0625
      box.X                   → 120.5625
      box                     → Box { X = 120.5625, Y = 40 }
      at Program.cs:301
    """);

// Tier 3: a failed == on two strings shows where they first differ.
var differ = Throws<VerifyException>(() => StringChecks.VerifyText("a\r\nb\r\nc", "a\nb\nc"));
Verify(differ.Message == """
    Verify failed: written == expected
      written  → "a\r\nb\r\nc"
      expected → "a\nb\nc"
      first difference at line 1, column 2
      - 1   a\r
      + 1   a
      - 2   b\r
      + 2   b
        3   c
      at Program.cs:310
    """);

// Tier 3: a failed SequenceEqual or SetEquals says which items differ.
var sequence = Throws<VerifyException>(() => CollectionChecks.VerifyLines([10, 20, 25], [10, 20, 30, 40]));
Verify(sequence.Message == """
    Verify failed: lines.SequenceEqual(expected)
      first difference at index 2: lines has 25, expected has 30
      lines has 3 items, expected has 4
      expected has 1 item past the end of lines: 40
      lines    → 3 items: 10, 20, 25
      expected → 4 items: 10, 20, 30, 40
      at Program.cs:319
    """);

var set = Throws<VerifyException>(() => CollectionChecks.VerifyTags(["gift", "fragile", "express"], ["gift", "priority"]));
Verify(set.Message == """
    Verify failed: tags.SetEquals(expected)
      tags is missing 1 item that expected has: "priority"
      tags has 2 items that expected does not: "fragile", "express"
      tags     → 3 items: "gift", "fragile", "express"
      expected → 2 items: "gift", "priority"
      at Program.cs:325
    """);

// Tier 3: a failed count, Any or Contains lists the items, and a failed All names the first item that fails.
var counted = Throws<VerifyException>(() => CollectionChecks.VerifyLineCount([10, 20]));
Verify(counted.Message == """
    Verify failed: lines.Count == 3
      lines.Count → 2
      lines       → 2 items: 10, 20
      at Program.cs:331
    """);

var every = Throws<VerifyException>(() => CollectionChecks.VerifyQuantities([2, 5, 0, 3]));
Verify(every.Message == """
    Verify failed: quantities.All(quantity => quantity > 0)
      first item that fails at index 2: 0
      quantities → 4 items: 2, 5, 0, 3
      at Program.cs:337
    """);

var some = Throws<VerifyException>(() => CollectionChecks.VerifyBackorder([2, 5, 3]));
Verify(some.Message == """
    Verify failed: quantities.Any(quantity => quantity > 10)
      quantities → 3 items: 2, 5, 3
      at Program.cs:343
    """);

var contained = Throws<VerifyException>(() => CollectionChecks.VerifyExpress(["gift", "fragile"]));
Verify(contained.Message == """
    Verify failed: tags.Contains("express")
      tags → 2 items: "gift", "fragile"
      at Program.cs:349
    """);

Verify(Single(names, n => n.Length == 2) == "Bo");
Verify(Is<List<int>>(shape).Count == 0);
Verify(NotNull((int?)3) == 3);

// Tier 3: the copy lists the value of each part, and each part runs once.
var captured = Throws<VerifyException>(() => ValueChecks.VerifySum(total, 60));
Verify(captured.Message == """
    Verify failed: total + 10 == expected
      total + 10 → 50
      total      → 40
      expected   → 60
      at Program.cs:376
    """);

var queue = new Queue<int>([1, 2, 3]);
var once = Throws<VerifyException>(() => ValueChecks.VerifyNext(queue));
Verify(queue.Count == 2);
Verify(once.Message.Contains("queue.Dequeue() → 1"));

var members = Throws<VerifyException>(() => new Counter().Check());
Verify(members.Message == """
    Verify failed: _count == 3
      _count → 2
      at Program.cs:393
    """);

// Tier 3: a collection value shows its count and items. A lazy sequence shows its type and is not read again.
var listed = Throws<VerifyException>(() => CollectionChecks.VerifyNoProblems(["flowchart/a: box differs", "pie/b: missing label"]));
Verify(listed.Message == """
    Verify failed: problems.Count == 0
      problems.Count → 2
      problems       → 2 items
                         "flowchart/a: box differs"
                         "pie/b: missing label"
      at Program.cs:355
    """);

var kinds = Throws<VerifyException>(() => CollectionChecks.VerifyNoStock(new() { ["gift"] = 3 }, [1, 2]));
Verify(kinds.Message == """
    Verify failed: stock.Count == 0 || ids.Contains(3)
      stock.Count == 0 → false
      stock.Count      → 1
      stock            → 1 item: "gift": 3
      ids.Contains(3)  → false
      ids              → 2 items: 1, 2
      at Program.cs:361
    """);

// The runtime picks the type of a LINQ iterator, and Native AOT picks a different one, so only the note is checked.
var lazy = Throws<VerifyException>(() => CollectionChecks.VerifyNoneDoubled(names.Select(name => name + name)));
Verify(lazy.Message.Contains("\n  doubled.Count() → 2\n  doubled         → "));
Verify(lazy.Message.Contains("Iterator<String, String> (not read again, because reading it could run its code)\n"));

// VerifyEquivalent calls a generated comparer, which compares lists and arrays item by item. docs/guide/verify-equivalent.md has the same message.
var parsed = new Invoice(7, [new InvoiceLine("A-1", 1)], ["gift", "fragile"]);
var expectedInvoice = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 3)], ["gift"]);
var notEquivalent = Throws<VerifyException>(() => VerifyEquivalent(parsed, expectedInvoice));
Verify(notEquivalent.Message == """
    VerifyEquivalent failed: parsed is not equivalent to expectedInvoice
      Lines: expected 2 items, found 1 item
      Lines[0].Quantity: expected 2, found 1
      Tags: expected 1 item, found 2 items
      at Program.cs:220
    """);

// A dictionary compares by key and a set compares without order. docs/guide/messages.md has the same lines.
var parsedStock = new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["fragile", "gift"]);
var expectedStock = new Stock(new() { ["gift"] = 5, ["card"] = 2 }, ["gift", "express"]);
var notEquivalentStock = Throws<VerifyException>(() => VerifyEquivalent(parsedStock, expectedStock));
Verify(notEquivalentStock.Message == """
    VerifyEquivalent failed: parsedStock is not equivalent to expectedStock
      Levels["gift"]: expected 5, found 3
      Levels: missing "card": 2
      Levels: extra "wrap": 1
      Tags: missing "express"
      Tags: extra "fragile"
      at Program.cs:232
    """);

// Fail throws with its message, file and line, in a lambda and at the end of a method that returns a value.
var stopped = Throws<VerifyException>(() => Fail("stop here"));
Verify(stopped.Message == """
    Fail: stop here
      at Program.cs:244
    """);

var failed = Throws<VerifyException>(() => FailChecks.Discount("unknown"));
Verify(failed.Message == """
    Fail: no discount for unknown
      at FailChecks.cs:14
    """);

var failedInCopy = Throws<VerifyException>(() => FailChecks.DiscountInCopy("unknown"));
Verify(failedInCopy.Message == """
    Fail: no copied discount for unknown
      at FailChecks.cs:26
    """);
Verify(FailChecks.Discount("gold") + FailChecks.DiscountInCopy("gold") == 2);

// CheckEquivalent records its failure in the scope like Check. docs/guide/messages.md has the same lines.
var collected = EquivalentChecks.CheckInScope();
Verify(collected.Message == """
    2 checks failed

    CheckEquivalent failed: parsed is not equivalent to expected
      Lines[0].Quantity: expected 2, found 1
      at EquivalentChecks.cs:14

    Check failed: parsed.Lines.Count == 2
      expected parsed.Lines.Count to equal 2
      at EquivalentChecks.cs:16
    """);

// IgnoreEach skips a member of each item of one list, and Unordered still counts duplicates. EquivalentChecks.cs has the checks.
EquivalentChecks.IgnoreEachLine();

// A DTO against anonymous objects, with a tolerance for one member, at tier 2 and tier 3. EquivalentChecks.cs has the checks.
OtherTypeChecks.Run();

// A failure inside a [VerifyHelper] method names each line that called it. HelperChecks.cs has the checks.
await HelperChecks.Run();

// Allocated and AllocatedAsync measure bytes under Native AOT. AllocationChecks.cs has the checks.
await AllocationChecks.Run();

// MonitorEvent records the raises of a real object's events under Native AOT. EventChecks.cs has the checks.
EventChecks.Run();

Console.WriteLine("VerifyAot passed.");

public sealed record Box(double X, double Y);

public static partial class ToleranceChecks
{
    [Verify]
    public static void VerifyLeft(Box box)
    {
        Verify(Math.Abs(box.X - 120.5) <= 0.01);
    }
}

public static partial class StringChecks
{
    [Verify]
    public static void VerifyText(string written, string expected)
    {
        Verify(written == expected);
    }
}

public static partial class CollectionChecks
{
    [Verify]
    public static void VerifyLines(int[] lines, int[] expected)
    {
        Verify(lines.SequenceEqual(expected));
    }

    [Verify]
    public static void VerifyTags(HashSet<string> tags, string[] expected)
    {
        Verify(tags.SetEquals(expected));
    }

    [Verify]
    public static void VerifyLineCount(List<int> lines)
    {
        Verify(lines.Count == 3);
    }

    [Verify]
    public static void VerifyQuantities(int[] quantities)
    {
        Verify(quantities.All(quantity => quantity > 0));
    }

    [Verify]
    public static void VerifyBackorder(int[] quantities)
    {
        Verify(quantities.Any(quantity => quantity > 10));
    }

    [Verify]
    public static void VerifyExpress(string[] tags)
    {
        Verify(tags.Contains("express"));
    }

    [Verify]
    public static void VerifyNoProblems(List<string> problems)
    {
        Verify(problems.Count == 0);
    }

    [Verify]
    public static void VerifyNoStock(Dictionary<string, int> stock, HashSet<int> ids)
    {
        Verify(stock.Count == 0 || ids.Contains(3));
    }

    [Verify]
    public static void VerifyNoneDoubled(IEnumerable<string> doubled)
    {
        Verify(doubled.Count() == 0);
    }
}

public static partial class ValueChecks
{
    [Verify]
    public static void VerifySum(int total, int expected)
    {
        Verify(total + 10 == expected);
    }

    [Verify]
    public static void VerifyNext(Queue<int> queue)
    {
        Verify(queue.Dequeue() == 7);
    }
}

sealed partial class Counter
{
    private readonly int _count = 2;

    [Verify]
    public void Check()
    {
        Verify(_count == 3);
    }
}

public sealed record InvoiceLine(string Sku, int Quantity);

public sealed record Invoice(int Id, List<InvoiceLine> Lines, string[] Tags);

public sealed record Stock(Dictionary<string, int> Levels, HashSet<string> Tags);
