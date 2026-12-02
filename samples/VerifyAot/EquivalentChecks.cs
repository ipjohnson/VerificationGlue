using VerificationGlue;
using static VerificationGlue.VerifySyntax;

// The same calls as CheckInScope in samples/Messages/EquivalentMessages.cs, so the message matches docs/guide/messages.md.
public static class EquivalentChecks
{
    public static VerifyException CheckInScope() => Throws<VerifyException>(() =>
    {
        var parsed = new Invoice(7, [new InvoiceLine("A-1", 1)], ["gift"]);
        var expected = new Invoice(8, [new InvoiceLine("A-1", 2)], ["gift"]);

        using (VerifyScope.Begin())
        {
            CheckEquivalent(parsed, expected, options => options.Ignore(x => x.Id));
            CheckEquivalent(parsed.Tags, expected.Tags);
            Check(parsed.Lines.Count == 2);
        }
    });

    // The same values as docs/guide/verify-equivalent.md, so the message matches the page.
    public static void IgnoreEachLine()
    {
        var parsed = new PurchaseOrder(7, [new OrderLine(101, "A-1", 2), new OrderLine(102, "B-2", 1)], [new OrderLine(103, "C-3", 1)]);
        var expected = new PurchaseOrder(7, [new OrderLine(1, "A-1", 2), new OrderLine(2, "B-2", 3)], [new OrderLine(3, "C-3", 1)]);
        var failure = Throws<VerifyException>(() => VerifyEquivalent(parsed, expected, options => options.IgnoreEach(x => x.Lines, line => line.Id)));
        Verify(failure.Message == """
            VerifyEquivalent failed: parsed is not equivalent to expected
              Lines[1].Quantity: expected 3, found 1
              Returns[0].Id: expected 3, found 103
              at EquivalentChecks.cs:25
            """);

        // Unordered matches each line without Id, and the duplicate lines each need a match.
        var shuffled = new PurchaseOrder(7, [new OrderLine(201, "B-2", 3), new OrderLine(202, "A-1", 2), new OrderLine(203, "A-1", 2)], [new OrderLine(3, "C-3", 1)]);
        var twice = new PurchaseOrder(7, [new OrderLine(1, "A-1", 2), new OrderLine(2, "B-2", 3), new OrderLine(3, "B-2", 3)], [new OrderLine(3, "C-3", 1)]);
        var unordered = Throws<VerifyException>(() => VerifyEquivalent(shuffled, twice, options => options.Unordered(x => x.Lines).IgnoreEach(x => x.Lines, line => line.Id)));
        Verify(unordered.Message == """
            VerifyEquivalent failed: shuffled is not equivalent to twice
              Lines: missing OrderLine { Id = 3, Sku = B-2, Quantity = 3 }
              Lines: extra OrderLine { Id = 203, Sku = A-1, Quantity = 2 }
              at EquivalentChecks.cs:36
            """);

        var collected = Throws<VerifyException>(() =>
        {
            using (VerifyScope.Begin())
            {
                CheckEquivalent(parsed, expected, options => options.IgnoreEach(x => x.Lines, line => line.Id).Ignore(x => x.Returns));
                CheckEquivalent(shuffled, expected, options => options.Unordered(x => x.Lines).IgnoreEach(x => x.Lines, line => line.Id));
            }
        });
        Verify(collected.Message == """
            2 checks failed

            CheckEquivalent failed: parsed is not equivalent to expected
              Lines[1].Quantity: expected 3, found 1
              at EquivalentChecks.cs:48

            CheckEquivalent failed: shuffled is not equivalent to expected
              Lines: extra OrderLine { Id = 203, Sku = A-1, Quantity = 2 }
              at EquivalentChecks.cs:49
            """);
    }
}

public static class OtherTypeChecks
{
    // The same values as docs/guide/verify-equivalent.md, so the messages match the page. The comparer
    // casts each anonymous object to an example of its type, so it needs no reflection.
    public static void Run()
    {
        var order = new OrderDto(7, "Ada", 30.004m, new DateTime(2026, 11, 17, 9, 30, 0), [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 1)]);
        var expected = new { Id = 7, Customer = "Bo", Lines = new[] { new { Sku = "A-1", Quantity = 2 }, new { Sku = "B-2", Quantity = 3 } }, Email = "ada@example.com" };
        var failure = Throws<VerifyException>(() => VerifyEquivalent(order, expected));
        Verify(failure.Message == """
            VerifyEquivalent failed: order is not equivalent to expected
              Customer: expected "Bo", found "Ada"
              Lines[1].Quantity: expected 3, found 1
              Email: expected "ada@example.com", found no member
              at EquivalentChecks.cs:74
            """);

        var late = new { Total = 30m, PlacedAt = new DateTime(2026, 11, 17, 9, 30, 5) };
        var outside = Throws<VerifyException>(() => VerifyEquivalent(order, late, options => options.Tolerance(x => x.Total, 0.01m).Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1))));
        Verify(outside.Message == """
            VerifyEquivalent failed: order is not equivalent to late
              PlacedAt: expected 11/17/2026 09:30:05 within 00:00:01, found 11/17/2026 09:30:00
              at EquivalentChecks.cs:84
            """);

        VerifyEquivalent(order, new { Id = 7, Total = 30m, Lines = new[] { new { Sku = "B-2" }, new { Sku = "A-1" } } }, options => options.Tolerance(x => x.Total, 0.01m).Unordered(x => x.Lines));

        var copy = Throws<VerifyException>(() => InCopy(order));
        Verify(copy.Message == """
            VerifyEquivalent failed: order is not equivalent to new { Customer = "Bo", Total = 31m }
              Customer: expected "Bo", found "Ada"
              Total: expected 31 within 0.5, found 30.004
              at EquivalentChecks.cs:106
            """);
    }

    // Tier 3: the rewritten copy calls the same comparer and reads the tolerance from the options.
    [Verify]
    public static void InCopy(OrderDto order)
    {
        VerifyEquivalent(order, new { Customer = "Bo", Total = 31m }, options => options.Tolerance(x => x.Total, 0.5m));
    }
}

public sealed record OrderDto(int Id, string Customer, decimal Total, DateTime PlacedAt, List<InvoiceLine> Lines);

public sealed record OrderLine(int Id, string Sku, int Quantity);

public sealed record PurchaseOrder(int Id, List<OrderLine> Lines, List<OrderLine> Returns);
