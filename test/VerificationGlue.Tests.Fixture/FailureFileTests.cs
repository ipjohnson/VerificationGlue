using FixtureLedger;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Tests of the failure record's JSON file for FailureFileSpecs. They are explicit, so a run with no filter
/// leaves them out.
/// </summary>
[Explicit]
public partial class FailureFileTests
{
    /// <summary>Passes the JSON file's limits of 100 calls of a member, 4,000 characters, 100 items and 50 tracked objects.</summary>
    [VerifyTest]
    public void Passes_the_file_limits(Ledger ledger, [Mock] IRates rates)
    {
        for (var amount = 1; amount <= 150; amount++)
        {
            ledger.Convert(amount, "EUR");
        }

        Track(new string('x', 5_000), "text");
        Track(Enumerable.Range(1, 150).ToList(), "numbers");
        for (var i = 1; i <= 55; i++)
        {
            Track(i, "item " + i);
        }

        rates.Should().BeNull();
    }

    /// <summary>Tracks three lists of 100 strings of 4,000 characters, which pass the JSON file's limit of 1,048,576 bytes for one record.</summary>
    [VerifyTest]
    public void Passes_the_file_byte_limit([Mock] IRates rates)
    {
        for (var list = 1; list <= 3; list++)
        {
            Track(Enumerable.Range(0, 100).Select(item => new string((char)('a' + list), 4_000)).ToList(), "list " + list);
        }

        rates.Should().BeNull();
    }

    [VerifyTest]
    public void Passes_and_clears_its_record() => Environment.ProcessId.Should().BePositive();
}
