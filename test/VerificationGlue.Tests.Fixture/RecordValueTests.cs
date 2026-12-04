using VerificationGlue;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>The record test whose parameter the generated JSON writers write. It is in its own file so the lines of RecordTests.cs stay as the committed records name them.</summary>
public partial class RecordTests
{
    [VerifyTest]
    public void A_nested_value_fails(Basket basket)
    {
        basket.Add("A-1", 2);
        Verify(basket.Lines.Count == 0);
    }
}

/// <summary>A nested object with a cycle, a getter that throws and a redacted member.</summary>
public sealed class Basket
{
    public Basket()
    {
        Owner = new Shopper { Name = "Ada", Basket = this, Password = "secret" };
    }

    public Shopper Owner { get; }

    public List<BasketLine> Lines { get; } = [];

    public decimal Total => throw new InvalidOperationException("The basket is not priced.");

    public void Add(string sku, int quantity) => Lines.Add(new BasketLine(sku, quantity));
}

public sealed class Shopper
{
    public string Name { get; set; } = "";

    public Basket? Basket { get; set; }

    [Redact]
    public string Password { get; set; } = "";
}

public sealed record BasketLine(string Sku, int Quantity);
