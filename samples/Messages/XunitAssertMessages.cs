using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>
/// The replacements for <c>Assert.All</c>, <c>Assert.Collection</c> and <c>Assert.Fail</c> in
/// <c>docs/guide/migrate-from-xunit-assert.md</c>, with the same conditions as
/// <c>samples/MigrateFromXunitAssert/After</c> and lines that fail. A method without <c>[Verify]</c> runs at
/// tier 2, as in an xunit test body. A <c>[Verify]</c> method runs at tier 3, as a helper that a test calls.
/// </summary>
public sealed partial class XunitAssertMessages(params int[] lines)
{
    private readonly Order _order = new(7, 40, "express") { Lines = lines };

    public static void All() => new XunitAssertMessages(10, 0, 30).EveryItem();

    public static void AllHelper() => new XunitAssertMessages(10, 0, 30).EveryItemInAHelper();

    public static void AllChecks() => new XunitAssertMessages(10, 25, 30).SeveralChecksForEveryItem();

    public static void AllScope() => new XunitAssertMessages(10, 0, 25).SeveralChecksForEveryItemInAScope();

    public static void Collection() => new XunitAssertMessages(10, 20).EachItemByIndex();

    public static void UnknownShipping() => ShippingDays("pickup");

    private void EveryItem()
    {
        Verify(_order.Lines.All(line => line > 0));
    }

    [Verify]
    private void EveryItemInAHelper()
    {
        Verify(_order.Lines.All(line => line > 0));
    }

    [Verify]
    private void SeveralChecksForEveryItem()
    {
        Verify(_order.Lines.All(line => line > 0 && line % 10 == 0));
    }

    [Verify]
    private void SeveralChecksForEveryItemInAScope()
    {
        using (VerifyScope.Begin())
        {
            foreach (var line in _order.Lines)
            {
                Check(line > 0);
                Check(line % 10 == 0);
            }
        }
    }

    private void EachItemByIndex()
    {
        Verify(_order.Lines.Count == 2);
        Verify(_order.Lines[0] == 10);
        Verify(_order.Lines[1] == 30);
    }

    private static int ShippingDays(string shipping)
    {
        switch (shipping)
        {
            case "express":
                return 1;
            case "standard":
                return 5;
        }

        throw Fail($"no shipping option named {shipping}");
    }
}
