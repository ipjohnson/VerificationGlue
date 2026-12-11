using VerificationGlue.Data;
using VerificationGlue.Tests;

namespace Fixture;

public sealed class Buyer
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
}

/// <summary>
/// Tests for SeedSpecs, which runs them with and without <c>--vg-seed</c> and compares the values they log. They are
/// explicit, so a run with no filter leaves them out.
/// </summary>
[Explicit]
[Trait("Feature", "Seeds")]
public partial class SeedTests
{
    [VerifyTest]
    public void Logs_its_buyer([Generate] Buyer buyer, TestContext context) =>
        Log.Write($"buyer {buyer.Name} <{buyer.Email}> run seed {TestRun.Seed} test seed {Generate.CurrentSeed} expected {GenerateSeed.ForTest(TestRun.Seed, context.Uid)}");

    [VerifyTest]
    [OwnProcess]
    public void Logs_its_buyer_in_its_own_process([Generate] Buyer buyer) =>
        Log.Write($"own process buyer {buyer.Name} run seed {TestRun.Seed}");

    [VerifyTest]
    [Seed(81723)]
    public void Logs_a_fixed_seed() => Log.Write($"fixed seed {Generate.CurrentSeed}");
}
