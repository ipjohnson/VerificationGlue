using System.Text.Json;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsSnapshots;

public partial class InvoiceTests
{
    private static readonly Invoice Sample = Invoice.Create("Ada", new InvoiceLine("pen", 2, 1.50m), new InvoiceLine("ink", 1, 4.00m));

    #region snapshot-first
    [VerifyTest]
    public void Renders_the_invoice()
    {
        var invoice = Invoice.Create("Ada", new InvoiceLine("pen", 2, 1.50m), new InvoiceLine("ink", 1, 4.00m));

        VerifySnapshot(invoice.Render(), options => options.ScrubGuids().ScrubDateTimes());
    }
    #endregion

    #region snapshot-rows
    [VerifyTest]
    [Row("pen", 2)]
    [Row("ink", 1)]
    public void Renders_one_line(string item, int qty) =>
        VerifySnapshot(Sample.Line(new InvoiceLine(item, qty, 1.50m)));
    #endregion

    #region snapshot-names
    [VerifyTest]
    public void Renders_the_header_and_the_footer()
    {
        VerifySnapshot(Sample.Header(), options => options.Name("header").ScrubGuids().ScrubDateTimes());
        VerifySnapshot(Sample.Footer(), "footer");
    }
    #endregion

    #region snapshot-json
    [VerifyTest]
    public void Serializes_the_invoice()
    {
        var json = JsonSerializer.Serialize(Sample, InvoiceJson.Default.Invoice);

        VerifySnapshot(json, options => options.Json().ScrubGuids().ScrubDateTimes());
    }
    #endregion
}
