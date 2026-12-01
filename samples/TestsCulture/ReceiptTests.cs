using System.Globalization;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

#region culture-on-the-assembly
[assembly: Culture("en-US")]
#endregion

namespace TestsCulture;

public static class Receipt
{
    public static string Line(string item, decimal amount) => $"{item}: {amount:N2}";

    public static decimal ParseAmount(string text) => decimal.Parse(text, NumberStyles.Number, CultureInfo.CurrentCulture);
}

#region culture-on-a-method
public partial class ReceiptTests
{
    [VerifyTest]
    public void Formats_in_the_assembly_culture() =>
        Verify(Receipt.Line("Tea", 1234.5m) == "Tea: 1,234.50");

    [VerifyTest]
    [Culture("de-DE")]
    public void Formats_in_german() =>
        Verify(Receipt.Line("Tee", 1234.5m) == "Tee: 1.234,50");
}
#endregion

#region culture-on-a-class
[Culture("de-DE", UICulture = "en-US")]
public partial class GermanReceiptTests
{
    [VerifyTest]
    public void Parses_a_decimal_comma() =>
        Verify(Receipt.ParseAmount("12,5") == 12.5m);

    [VerifyTest]
    public void Keeps_english_resources() =>
        Verify(CultureInfo.CurrentUICulture.Name == "en-US");
}
#endregion
