using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>
/// The replacements for <c>Assert.All</c>, <c>Assert.Collection</c> and <c>Assert.Fail</c> in
/// <c>docs/guide/migrate-from-xunit-assert.md</c>, with the same checks as
/// <c>samples/MigrateFromXunitAssert/After</c> and lines that fail.
/// </summary>
public sealed class XunitAssertMessages(params int[] lines)
{
    private readonly Order _order = new(7, 40, "express") { Lines = lines };

    public static void All() => new XunitAssertMessages(10, 0, 30).EveryItem();

    public static void AllChecks() => new XunitAssertMessages(10, 25, 30).SeveralChecksForEveryItem();

    public static void AllScope() => new XunitAssertMessages(10, 0, 25).SeveralChecksForEveryItemInAScope();

    public static void Collection() => new XunitAssertMessages(10, 20).EachItemByIndex();

    public static void UnknownShipping() => ShippingDays("pickup");

    private void EveryItem()
    {
        foreach (var line in _order.Lines)
        {
            line.Should().BeGreaterThan(0);
        }
    }

    private void SeveralChecksForEveryItem()
    {
        foreach (var line in _order.Lines)
        {
            line.Should().BeGreaterThan(0);
            (line % 10).Should().Be(0);
        }
    }

    private void SeveralChecksForEveryItemInAScope()
    {
        using (VerifyScope.Begin())
        {
            foreach (var line in _order.Lines)
            {
                line.Should().BeGreaterThan(0);
                (line % 10).Should().Be(0);
            }
        }
    }

    private void EachItemByIndex()
    {
        _order.Lines.Should().HaveCount(2);
        _order.Lines[0].Should().Be(10);
        _order.Lines[1].Should().Be(30);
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
