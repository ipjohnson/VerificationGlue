using VerificationGlue.Data;

namespace Billing;

public sealed class Invoice
{
    public string Number { get; set; } = "";

    public decimal Total { get; set; }
}

internal static class BillingOnly
{
    [GenerateFor("Street")]
    public static string Street(GenerateContext context) => "2 Billing Street";

    [GenerateFor("Name")]
    public static string Name(GenerateContext context) => "Billing product";

    [GenerateFor("Number")]
    public static string Number(GenerateContext context) => $"INV-{context.Source.Int(100, 999)}";
}

public static class Desk
{
    public static Common.Address Address() => Generate.A<Common.Address>();

    public static Common.Product Product() => Generate.A<Common.Product>();

    public static Invoice Invoice() => Generate.A<Invoice>();

    public static int Touch() => 1;
}
