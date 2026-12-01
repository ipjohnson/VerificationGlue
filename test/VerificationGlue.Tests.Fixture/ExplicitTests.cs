using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Explicit tests for the specs in ExplicitSpecs. Each logs "explicit ran {test}". A run with no filter
/// leaves both out.
/// </summary>
public partial class ExplicitTests
{
    [VerifyTest]
    [Explicit]
    [Trait("Category", "Manual")]
    public void Seeds_the_database() => Log.Write("explicit ran " + nameof(Seeds_the_database));
}

[Explicit]
public partial class ExplicitClassTests
{
    [VerifyTest]
    public void Rebuilds_the_index() => Log.Write("explicit ran " + nameof(Rebuilds_the_index));
}
