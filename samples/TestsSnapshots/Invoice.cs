using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace TestsSnapshots;

public sealed record InvoiceLine(string Item, int Qty, decimal Price)
{
    public decimal Amount => Qty * Price;
}

public sealed record Invoice(Guid Id, string Customer, DateTimeOffset IssuedAt, IReadOnlyList<InvoiceLine> Lines)
{
    public decimal Total => Lines.Sum(line => line.Amount);

    public static Invoice Create(string customer, params InvoiceLine[] lines) => new(Guid.NewGuid(), customer, DateTimeOffset.UtcNow, lines);

    public string Header() => $"Invoice {Id}\nCustomer: {Customer}\nIssued: {IssuedAt:O}";

    public string Line(InvoiceLine line) => string.Create(CultureInfo.InvariantCulture, $"{line.Qty} x {line.Item} at {line.Price:0.00} = {line.Amount:0.00}");

    public string Footer() => string.Create(CultureInfo.InvariantCulture, $"Total: {Total:0.00}");

    public string Render()
    {
        var text = new StringBuilder(Header()).Append('\n');
        foreach (var line in Lines)
        {
            text.Append(Line(line)).Append('\n');
        }

        return text.Append(Footer()).ToString();
    }
}

[JsonSerializable(typeof(Invoice))]
public sealed partial class InvoiceJson : JsonSerializerContext;
