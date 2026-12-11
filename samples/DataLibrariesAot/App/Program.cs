using Common;
using VerificationGlue.Data;
using VerificationGlue.Data.Generated;

var failures = new List<string>();

void Check(bool condition, string what)
{
    if (!condition)
    {
        failures.Add(what);
    }
}

using (Generate.Scope(81723))
{
    // The app names no Invoice, so the plan is the one that Billing registered, before any code of Billing ran.
    Check(Some<Billing.Invoice>().Number.StartsWith("INV-", StringComparison.Ordinal), "a plan of a reference is registered before any code of the reference runs");

    // Catalog and Billing both plan Address and neither references the other, so the app writes its own plan.
    Check(Some<Address>().Street == "3 App Street", "the parent's own plan of a type that two sibling references plan");

    var product = Generate.A<Product>();
    Check(product.Name == "App product", "the app's own plan of a type that a reference plans too wins");
    Check(product.Sku.Length == 8 && product.Sku.StartsWith("SKU-", StringComparison.Ordinal), "a provider that a reference shares with GenerateProviders");

    Check(Catalog.Shelf.Touch() + Billing.Desk.Touch() == 2, "code of both libraries runs");
    Check(Catalog.Shelf.Product().Name == "App product", "the module initializer of a library that runs later does not replace the app's plan");
    Check(Billing.Desk.Address().Street == "3 App Street", "the module initializer of a sibling that runs later does not replace the parent's plan");

    GeneratedDataRegistration_Catalog.Register();
    GeneratedDataRegistration_Billing.Register();
    GeneratedDataRegistration_DataLibrariesAot.Register();
    Check(Some<Product>().Name == "App product" && Some<Address>().Street == "3 App Street", "each registration runs once");
}

using (Generate.Scope(5))
{
    Check(Generate.Many<Person>(20).All(person => person.LastName == "Appleton"), "a list replaced for every culture");
    Check(Generate.CurrentCulture == "en", "the culture is en with no culture set");
}

using (Generate.Scope(5, culture: "fr-CA"))
{
    Check(Generate.Many<Person>(20).All(person => person.LastName == "Dubois"), "a list replaced for fr is used under fr-CA");
}

if (failures.Count > 0)
{
    foreach (var failure in failures)
    {
        Console.Error.WriteLine("failed: " + failure);
    }

    return 1;
}

Console.WriteLine("DataLibrariesAot: every check passed");
return 0;

static T Some<T>() => Generate.A<T>();

public sealed class Person
{
    public string FirstName { get; set; } = "";

    public string LastName { get; set; } = "";
}

public static class AppData
{
    [GenerateFor("Street")]
    public static string Street(GenerateContext context) => "3 App Street";

    [GenerateFor("Name")]
    public static string Name(GenerateContext context) => "App product";

    [GenerateFor(Dataset.LastName)]
    public static readonly string[] LastNames = ["Appleton"];

    [GenerateFor(Dataset.LastName, Culture = "fr")]
    public static readonly string[] FrenchLastNames = ["Dubois"];
}
