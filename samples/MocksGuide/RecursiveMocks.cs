using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using Xunit;

namespace MocksGuide;

public class RecursiveMocks
{
    [Fact]
    public void A_member_of_an_unconfigured_member_can_be_set_up()
    {
        #region mocks-recursive
        var calc = Mock.Of<ICalculator>();

        calc.History.Last.Returns(5);

        calc.History.Last.Should().Be(5);
        calc.History.Should().BeSameAs(calc.History);
        #endregion
    }

    [Fact]
    public void Each_set_of_arguments_gets_its_own_mock()
    {
        var calc = Mock.Of<ICalculator>();

        #region mocks-recursive-arguments
        var first = calc.History.Find(1);

        first.Should().BeSameAs(calc.History.Find(1));
        first.Should().NotBeSameAs(calc.History.Find(2));
        #endregion
    }

    [Fact]
    public void The_walk_stops_at_the_depth()
    {
        var calc = Mock.Of<ICalculator>();

        #region mocks-recursive-depth
        var entry = calc.History.Find(1);

        entry.Should().NotBeNull();
        entry.Next.Should().BeNull();
        #endregion
    }
}
