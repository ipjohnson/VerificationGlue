using System.ComponentModel.DataAnnotations;
using VerificationGlue.Data;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace Fixture;

public sealed class Satchel
{
    public string Email { get; set; } = "";
    public int Weight { get; set; }
}

public sealed class Ticket
{
    [Range(1, 9)]
    public int Seats { get; set; }

    [EmailAddress]
    public string Email { get; set; } = "";
}

/// <summary>
/// Tests for GeneratedRecordSpecs, which reads the <c>generated</c> section, the <c>data</c> line and the rerun line of
/// their records. All but one fail on purpose, and all are explicit, so a run with no filter leaves them out.
/// </summary>
[Explicit]
[Trait("Feature", "GeneratedRecord")]
public partial class GeneratedRecordTests
{
    [VerifyTest]
    public void Fails_with_generated_values([Generate] Buyer buyer)
    {
        var parcel = Generate.A<Satchel>(p => p.Where(t => t.Weight).Is(7));
        buyer.Name = "changed";

        parcel.Weight.Should().Be(8);
    }

    [VerifyTest]
    [Seed(81723)]
    public void Fails_with_a_fixed_seed() => Generate.A<Satchel>().Email.Should().BeEmpty();

    [VerifyTest]
    [Retry(2)]
    public void Fails_each_attempt_with_the_same_values([Generate] Buyer buyer)
    {
        Generate.A<Satchel>();

        buyer.Name.Should().BeEmpty();
    }

    [VerifyTest]
    public void Fails_after_filling_a_value()
    {
        var parcel = new Satchel();
        Generate.Populate(parcel);
        parcel.Email = "changed";

        parcel.Email.Should().BeEmpty();
    }

    [VerifyTest]
    public void Passes_with_generated_values([Generate] Buyer buyer) => Generate.A<Satchel>().Email.Should().Contain("@");

    [VerifyTest]
    public void Fails_with_an_invalid_value()
    {
        var ticket = Generate.A<Ticket>(t => t.Where(x => x.Seats).Breaks(Rule.Range));

        (ticket.Seats is >= 1 and <= 9).Should().BeTrue();
    }

    [VerifyTest]
    public void Fails_with_an_invalid_parameter([Generate(Validity = Validity.Invalid)] Ticket ticket) => ticket.Should().BeNull();

    public static IEnumerable<InvalidCase<Ticket>> Rejected() => Generate.EachInvalid<Ticket>();

    [VerifyTest]
    [RowSource(nameof(Rejected))]
    public void Fails_for_a_broken_range(InvalidCase<Ticket> invalid) => (invalid.Value.Seats is >= 1 and <= 9).Should().BeTrue();

    public static IEnumerable<PairwiseCase<Ticket>> Pairs() => Generate.Pairwise<Ticket>();

    [VerifyTest]
    [RowSource(nameof(Pairs))]
    public void Fails_for_the_most_seats(PairwiseCase<Ticket> pair) => pair.Value.Seats.Should().BeLessThan(9);
}
