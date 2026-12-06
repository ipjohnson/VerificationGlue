using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using Xunit;
using static VerificationGlue.VerifySyntax;

namespace MocksGuide;

public class SetupStyles
{
    [Fact]
    public void NSubstitute_style()
    {
        #region mocks-style-nsubstitute
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, Arg.Any<int>()).Returns(3);
        calc.Divide(Arg.Any<int>(), 0).Throws(new DivideByZeroException());
        calc.Mode.Returns(Mode.Scientific);

        var sum = calc.Add(1, 2);

        calc.Received(1).Add(1, 2);
        calc.DidNotReceive().Reset();
        #endregion
        sum.Should().Be(3);
        calc.Mode.Should().Be(Mode.Scientific);
        Throws<DivideByZeroException>(() => calc.Divide(4, 0));
    }

    [Fact]
    public void Typed_style()
    {
        #region mocks-style-typed
        var calc = Mock.Of<ICalculator>();
        calc.Setup().Add(1, Arg<int>.Any()).Returns(3);
        calc.Setup().Divide(Arg<int>.Any(), 0).Throws(new DivideByZeroException());
        calc.Setup().Mode.Returns(Mode.Scientific);

        var sum = calc.Add(1, 2);

        calc.Calls().Add(1, 2).Count.Should().Be(1);
        calc.Calls().Reset().Count.Should().Be(0);
        #endregion
        sum.Should().Be(3);
        calc.Mode.Should().Be(Mode.Scientific);
        Throws<DivideByZeroException>(() => calc.Divide(4, 0));
    }

    [Fact]
    public void Both_styles_on_one_mock()
    {
        #region mocks-style-mixed
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);
        calc.Setup().Add(5, 5).Returns(10);

        calc.Add(1, 2);
        calc.Add(5, 5);

        calc.Received().Add(5, 5);
        calc.Calls().Add(Arg<int>.Any(), Arg<int>.Any()).Count.Should().Be(2);
        #endregion
    }

    [Fact]
    public void Clear_the_received_calls()
    {
        #region mocks-clear-received-calls
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);
        calc.Add(1, 2);

        calc.ClearReceivedCalls();

        calc.DidNotReceive().Add(1, 2);
        calc.Add(1, 2).Should().Be(3);
        calc.Received(1).Add(1, 2);
        calc.Calls().Add(1, 2).Count.Should().Be(1);
        #endregion
    }
}
