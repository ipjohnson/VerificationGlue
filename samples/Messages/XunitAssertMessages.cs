using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>
/// The replacements for <c>Assert.All</c> and <c>Assert.Collection</c> in
/// <c>docs/guide/migrate-from-xunit-assert.md</c>, with the same conditions as
/// <c>samples/MigrateFromXunitAssert/After</c> and lines that fail. Each runs at tier 2, as in an xunit test body.
/// </summary>
public sealed class XunitAssertMessages(params int[] lines)
{
    private readonly Order _order = new(7, 40, "express") { Lines = lines };

    public static void All() => new XunitAssertMessages(10, 0, 30).EveryItem();

    public static void AllPlain() => new XunitAssertMessages(10, 0, 30).EveryItemWithoutALambda();

    public static void AllChecks() => new XunitAssertMessages(10, 25, 30).SeveralChecksForEveryItem();

    public static void AllScope() => new XunitAssertMessages(10, 0, 25).SeveralChecksForEveryItemInAScope();

    public static void Collection() => new XunitAssertMessages(10, 20).EachItemByIndex();

    private void EveryItem()
    {
        Verify(() => _order.Lines.All(line => line > 0));
    }

    private void EveryItemWithoutALambda()
    {
        Verify(_order.Lines.All(line => line > 0));
    }

    private void SeveralChecksForEveryItem()
    {
        Verify(() => _order.Lines.All(line => line > 0 && line % 10 == 0));
    }

    private void SeveralChecksForEveryItemInAScope()
    {
        using (VerifyScope.Begin())
        {
            foreach (var line in _order.Lines)
            {
                Check(() => line > 0);
                Check(() => line % 10 == 0);
            }
        }
    }

    private void EachItemByIndex()
    {
        Verify(_order.Lines.Count == 2);
        Verify(_order.Lines[0] == 10);
        Verify(_order.Lines[1] == 30);
    }
}
