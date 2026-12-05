using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsDataRows;

public partial class SwapTests
{
    #region tests-generic-method
    [VerifyTest]
    [Row(1, 2)]
    [Row("a", "b")]
    public void Swaps<T>(T left, T right)
    {
        var (first, second) = (right, left);
        first.Should().Be(right);
        second.Should().Be(left);
    }
    #endregion
}

#region tests-generic-class
public abstract partial class ParserTests<T>
    where T : IParsable<T>
{
    [VerifyTest]
    public void Parses_seven() => T.Parse("7", null).ToString().Should().Be("7");
}

public partial class Int32ParserTests : ParserTests<int>;
#endregion
