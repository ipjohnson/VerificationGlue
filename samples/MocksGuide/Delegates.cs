using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using Xunit;

namespace MocksGuide;

#region mocks-delegate-declared-type
public delegate bool TryReadPrice(string sku, out decimal price);
#endregion

public class Delegates
{
    [Fact]
    public void A_Func_returns_what_its_setup_says()
    {
        #region mocks-delegate-func
        var format = Mock.Of<Func<int, string>>();

        format(1).Returns("one");
        format(Arg.Is<int>(n => n > 100)).Returns("many");

        format(1).Should().Be("one");
        format(250).Should().Be("many");
        format(2).Should().Be("");
        #endregion
    }

    [Fact]
    public void An_Action_is_checked_with_Received()
    {
        #region mocks-delegate-action
        var log = Mock.Of<Action<string>>();

        new Checkout(log).Pay(12m);

        log.Received(1)("paid 12");
        log.DidNotReceive()(Arg.Is<string>(line => line.StartsWith("refund")));
        #endregion
    }

    [Fact]
    public void A_declared_delegate_sets_its_out_argument()
    {
        #region mocks-delegate-declared
        var tryRead = Mock.Of<TryReadPrice>();

        tryRead("pear", out Arg.Any<decimal>()).Returns(call =>
        {
            call[1] = 4m;
            return true;
        });

        tryRead("pear", out var price).Should().BeTrue();
        price.Should().Be(4m);
        tryRead("plum", out _).Should().BeFalse();
        tryRead.Received(1)("pear", out Arg.Any<decimal>());
        #endregion
    }

    [Fact]
    public void The_typed_surface_names_Invoke()
    {
        var format = Mock.Of<Func<int, string>>();

        #region mocks-delegate-typed
        format.Setup().Invoke(Arg<int>.Is(n => n < 0)).Returns("negative");

        format(-3).Should().Be("negative");
        format.Calls().Invoke(Arg<int>.Any()).Count.Should().Be(1);
        #endregion
    }

    private sealed class Checkout(Action<string> log)
    {
        public void Pay(decimal amount) => log("paid " + amount);
    }
}
