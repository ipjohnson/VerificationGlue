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

public sealed record OrderLine(int Id, string Sku, int Quantity);

public sealed record PurchaseOrder(int Id, List<OrderLine> Lines, List<OrderLine> Returns);
