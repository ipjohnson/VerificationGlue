using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary><c>VerifyEquivalent</c> and <c>CheckEquivalent</c>, which compare two values member by member.</summary>
public static class EquivalentMessages
{
    public static void Members()
    {
        #region message-equivalent
        var parsed = new Shipment(7, new Address("Ada", "London"), ShipmentStatus.Packed, null);
        var expected = new Shipment(7, new Address("Ada", "Paris"), ShipmentStatus.Sent, new Address("Ada", "Paris"));
        VerifyEquivalent(parsed, expected);
        #endregion
    }

    public static void Items()
    {
        #region verify-equivalent-items
        var parsed = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 1)], ["gift"]);
        var expected = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 3)], ["gift"]);
        VerifyEquivalent(parsed, expected);
        #endregion
    }

    public static void Counts()
    {
        #region verify-equivalent-counts
        var parsed = new Invoice(7, [new InvoiceLine("A-1", 1)], ["gift", "fragile"]);
        var expected = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 3)], ["gift"]);
        VerifyEquivalent(parsed, expected);
        #endregion
    }

    public static void Maps()
    {
        #region message-equivalent-maps
        var parsed = new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["fragile", "gift"]);
        var expected = new Stock(new() { ["gift"] = 5, ["card"] = 2 }, ["gift", "express"]);
        VerifyEquivalent(parsed, expected);
        #endregion
    }

    public static void Dictionary()
    {
        #region verify-equivalent-dictionary
        var parsed = new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["gift"]);
        var expected = new Stock(new() { ["gift"] = 5, ["card"] = 2 }, ["gift"]);
        VerifyEquivalent(parsed, expected);
        #endregion
    }

    public static void Set()
    {
        #region verify-equivalent-set
        var parsed = new Stock(new() { ["gift"] = 3 }, ["fragile", "gift"]);
        var expected = new Stock(new() { ["gift"] = 3 }, ["gift", "express"]);
        VerifyEquivalent(parsed, expected);
        #endregion
    }

    public static void Options()
    {
        #region verify-equivalent-options
        var parsed = new Invoice(8, [new InvoiceLine("B-2", 3), new InvoiceLine("A-1", 2)], ["gift", "gift"]);
        var expected = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 3)], ["fragile", "gift"]);
        VerifyEquivalent(parsed, expected, options => options.Unordered(x => x.Lines).Unordered(x => x.Tags).Ignore(x => x.Id));
        #endregion
    }

    public static void IgnoreEach()
    {
        #region verify-equivalent-ignore-each
        var parsed = new PurchaseOrder(7, [new OrderLine(101, "A-1", 2), new OrderLine(102, "B-2", 1)], [new OrderLine(103, "C-3", 1)]);
        var expected = new PurchaseOrder(7, [new OrderLine(1, "A-1", 2), new OrderLine(2, "B-2", 3)], [new OrderLine(3, "C-3", 1)]);
        VerifyEquivalent(parsed, expected, options => options.IgnoreEach(x => x.Lines, line => line.Id));
        #endregion
    }

    public static void OtherType()
    {
        #region verify-equivalent-other-type
        var order = new OrderDto(7, "Ada", 30.004m, new DateTime(2026, 11, 17, 9, 30, 0), [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 1)]);
        var expected = new { Id = 7, Customer = "Bo", Lines = new[] { new { Sku = "A-1", Quantity = 2 }, new { Sku = "B-2", Quantity = 3 } }, Email = "ada@example.com" };
        VerifyEquivalent(order, expected);
        #endregion
    }

    public static void Tolerance()
    {
        #region verify-equivalent-tolerance
        var order = new OrderDto(7, "Ada", 30.004m, new DateTime(2026, 11, 17, 9, 30, 0), [new InvoiceLine("A-1", 2)]);
        var expected = new { Total = 30m, PlacedAt = new DateTime(2026, 11, 17, 9, 30, 5) };
        VerifyEquivalent(order, expected, options => options.Tolerance(x => x.Total, 0.01m).Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1)));
        #endregion
    }

    public static void CheckInScope()
    {
        #region check-equivalent
        var parsed = new Invoice(7, [new InvoiceLine("A-1", 1)], ["gift"]);
        var expected = new Invoice(8, [new InvoiceLine("A-1", 2)], ["gift"]);

        using (VerifyScope.Begin())
        {
            CheckEquivalent(parsed, expected, options => options.Ignore(x => x.Id));
            CheckEquivalent(parsed.Tags, expected.Tags);
            parsed.Lines.Should().HaveCount(2);
        }
        #endregion
    }
}

#region verify-equivalent-types
public sealed record InvoiceLine(string Sku, int Quantity);

public sealed record Invoice(int Id, List<InvoiceLine> Lines, string[] Tags);

public sealed record Stock(Dictionary<string, int> Levels, HashSet<string> Tags);

public sealed record OrderLine(int Id, string Sku, int Quantity);

public sealed record PurchaseOrder(int Id, List<OrderLine> Lines, List<OrderLine> Returns);

public sealed record OrderDto(int Id, string Customer, decimal Total, DateTime PlacedAt, List<InvoiceLine> Lines);
#endregion

public enum ShipmentStatus
{
    Packed,
    Sent,
}

public sealed record Address(string Name, string City);

public sealed record Shipment(int Id, Address To, ShipmentStatus Status, Address? ReturnTo);
