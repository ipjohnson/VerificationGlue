using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>Tests for QuarantineSpecs. They are explicit, because each row fails on purpose.</summary>
[Explicit]
public partial class QuarantineTests
{
    [VerifyTest]
    [Row("first")]
    [Row("second")]
    public void Fails_each_row(string row) => row.Should().Be("none");
}
