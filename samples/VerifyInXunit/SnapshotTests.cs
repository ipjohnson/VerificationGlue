using Xunit;
using static VerificationGlue.VerifySyntax;

namespace VerifyInXunit;

public class SnapshotTests
{
    #region snapshot-rows-in-xunit
    [Theory]
    [InlineData("pen", 2)]
    [InlineData("ink", 1)]
    public void Renders_one_line(string item, int qty) =>
        VerifySnapshot($"{qty} x {item}", name: $"{item}-{qty}");
    #endregion
}
