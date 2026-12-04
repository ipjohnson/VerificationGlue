using VerificationGlue;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace PackageConsumer;

public sealed record Customer(string Name, string City);

public sealed class Line
{
    public string Sku { get; set; } = "";

    public int Quantity { get; set; }
}

public sealed class Order
{
    public int Id { get; set; }

    public Customer? Customer { get; set; }

    public List<Line> Lines { get; } = [];

    public HashSet<string> Tags { get; } = [];

    public Task<int> Stock { get; set; } = Task.FromResult(0);

    [Redact]
    public string? CardNumber { get; set; }

    public decimal Total => throw new InvalidOperationException("The order is not priced.");
}

// The registration generator writes a JSON writer for the type of each field of a test class, and for
// the types of its members. Under Native AOT the writers run with no reflection and no trim warning.
public partial class AotValueWriterTests
{
    private readonly Order _order = new()
    {
        Id = 7,
        Customer = new Customer("Ada", "Oslo"),
        Lines = { new Line { Sku = "A-1", Quantity = 2 } },
        Tags = { "gift" },
        Stock = Task.FromResult(12),
        CardNumber = "4111",
    };

    [VerifyTest]
    public void Writes_a_nested_object()
    {
        var json = ValueWriters.ToJson(_order, path: "order");
        Verify(json == """{"Id":7,"Customer":{"Name":"Ada","City":"Oslo"},"Lines":[{"Sku":"A-1","Quantity":2}],"Tags":["gift"],"Stock":{"Status":"RanToCompletion","Result":12},"CardNumber":"<redacted>","Total":{"$threw":"InvalidOperationException"}}""");
    }
}
