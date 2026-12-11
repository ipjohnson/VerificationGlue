using VerificationGlue.Data;

[assembly: GenerateProviders(typeof(Catalog.CatalogData))]

namespace Catalog;

/// <summary>Shared with each project that references this library, which calls it from its own plans.</summary>
public static class CatalogData
{
    [GenerateFor("*Sku")]
    public static string Sku(GenerateContext context) => $"SKU-{context.Source.Int(1000, 9999)}";
}

/// <summary>Used by the plans of this library only, because GenerateProviders does not list it.</summary>
internal static class CatalogOnly
{
    [GenerateFor("Street")]
    public static string Street(GenerateContext context) => "1 Catalog Street";

    [GenerateFor("Name")]
    public static string Name(GenerateContext context) => "Catalog product";
}

public static class Shelf
{
    public static Common.Address Address() => Generate.A<Common.Address>();

    public static Common.Product Product() => Generate.A<Common.Product>();

    public static int Touch() => 1;
}
