using VerificationGlue.Data;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace GeneratedData;

#region generate-german-types
public sealed class Address
{
    public string Street { get; set; } = "";

    public string PostalCode { get; set; } = "";

    public string City { get; set; } = "";
}

public static class AddressLabel
{
    public static string German(Address address) => $"{address.Street}\n{address.PostalCode} {address.City}";
}
#endregion

public class GermanAddressTests
{
    #region generate-german
    [VerifyTest]
    [Culture("de-DE")]
    public void A_german_label_puts_the_postal_code_before_the_city([Generate] Address address)
    {
        var label = AddressLabel.German(address);

        address.PostalCode.Should().HaveLength(5);
        label.Should().EndWith($"\n{address.PostalCode} {address.City}");
    }
    #endregion

    [VerifyTest]
    [Culture("de-DE")]
    public void The_address_comes_from_the_German_pack([Generate] Address address)
    {
        Locales.For(Generate.CurrentCulture).GetType().Name.Should().Be("GermanData");
        address.Street.Should().NotContain(" Street");
    }
}
