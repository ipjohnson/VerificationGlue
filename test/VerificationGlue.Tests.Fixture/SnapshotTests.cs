using VerificationGlue;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>
/// Snapshots for SnapshotSpecs, in the folder that <c>VG_FIXTURE_SNAPSHOTS</c> names. The tests are
/// explicit, so only a run that selects <c>trait:Category=Snapshots</c> compares them. Literal rows,
/// keyed rows and indexed rows each get their own files, and the rows run in parallel.
/// </summary>
public partial class SnapshotTests
{
    private static string Folder => Environment.GetEnvironmentVariable("VG_FIXTURE_SNAPSHOTS")
        ?? throw new InvalidOperationException("Set VG_FIXTURE_SNAPSHOTS to the snapshot folder.");

    public static IEnumerable<Payment> Payments => [new Payment("card", 10), new Payment("cash", 20)];

    [VerifyTest]
    [Explicit]
    [Trait("Category", "Snapshots")]
    [Row(1, "pen")]
    [Row(2, "ink")]
    [Row(1, "pen")]
    public void Labels(int qty, string item) => VerifySnapshot($"{qty} x {item}", options => options.Directory(Folder));

    [VerifyTest]
    [Explicit]
    [Trait("Category", "Snapshots")]
    [Customers]
    public void Invoices(Customer customer) => VerifySnapshot($"{customer.Name} owes {customer.Total}", options => options.Directory(Folder));

    [VerifyTest]
    [Explicit]
    [Trait("Category", "Snapshots")]
    [RowSource(nameof(Payments), DeterministicReplay = true)]
    public void Receipts(Payment payment) => VerifySnapshot($"{payment.Method} paid {payment.Amount}", options => options.Directory(Folder));

    [VerifyTest]
    [Explicit]
    [Trait("Category", "Snapshots")]
    public void Order_documents()
    {
        using (VerifyScope.Begin())
        {
            CheckSnapshot("POST /orders\n{ \"qty\": 2 }", options => options.Name("request").Directory(Folder));
            CheckSnapshot("201 Created\n{ \"id\": 7 }", options => options.Name("response").Directory(Folder));
        }
    }

    [VerifyTest]
    [Explicit]
    [Trait("Category", "Snapshots")]
    public void Stamped() =>
        VerifySnapshot($"order {Guid.NewGuid()} placed at {DateTimeOffset.UtcNow:O} by {Guid.NewGuid()}", options => options.Directory(Folder).ScrubGuids().ScrubDateTimes());
}
