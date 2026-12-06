using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace Shop.Tests;

/// <summary>Reads the region once from <c>SHOP_REGION</c> and keeps it in a static property.</summary>
public static class RegionReader
{
    public static string Region { get; } = Environment.GetEnvironmentVariable("SHOP_REGION") ?? "us-east";
}

// begin-snippet: own-process-on-a-method
[ScheduleGroup("region")]
public partial class RegionSettingTests
{
    [VerifyTest]
    [OwnProcess]
    [EnvironmentVariable("SHOP_REGION", "eu-west")]
    public void Reads_the_region_from_the_environment() =>
        RegionReader.Region.Should().Be("eu-west");
}
// end-snippet

// begin-snippet: own-process-later-test
[ScheduleGroup("after-region")]
[RunAfter("region")]
public partial class DefaultRegionTests
{
    [VerifyTest]
    public void Uses_the_default_region()
    {
        Environment.GetEnvironmentVariable("SHOP_REGION").Should().BeNull();
        RegionReader.Region.Should().Be("us-east");
    }
}
// end-snippet
