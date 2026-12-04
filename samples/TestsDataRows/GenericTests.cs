using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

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
        Verify(Equals(first, right) && Equals(second, left));
    }
    #endregion
}

#region tests-generic-class
public abstract partial class ParserTests<T>
    where T : IParsable<T>
{
    [VerifyTest]
    public void Parses_seven() => Verify(T.Parse("7", null).ToString() == "7");
}

public partial class Int32ParserTests : ParserTests<int>;
#endregion
