using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using Xunit;

namespace MocksGuide;

public class Matchers
{
    [Fact]
    public void Any_and_Is()
    {
        var calc = Mock.Of<ICalculator>();

        #region mocks-matchers-any-is
        calc.Add(Arg.Any<int>(), Arg.Is<int>(x => x > 10)).Returns(-1);
        calc.Add(Arg.Is(7), 7).Returns(49);

        calc.Add(3, 11).Should().Be(-1);
        calc.Add(3, 10).Should().Be(0);
        calc.Add(7, 7).Should().Be(49);
        #endregion
    }

    [Fact]
    public void A_matcher_belongs_to_the_argument_it_is_written_at()
    {
        var calc = Mock.Of<ICalculator>();

        #region mocks-matchers-position
        calc.Add(0, Arg.Any<int>()).Returns(5);

        calc.Add(0, 9).Should().Be(5);
        calc.Add(9, 0).Should().Be(0);
        #endregion
    }

    [Fact]
    public void Typed_matchers()
    {
        var calc = Mock.Of<ICalculator>();
        var clock = Fakes.Fresh<IClock>();

        #region mocks-matchers-typed
        calc.Setup().Add(Arg<int>.Any(), Arg<int>.Is(x => x > 10)).Returns(-1);
        calc.Setup().Since(Arg<IClock>.Is(clock)).Returns(TimeSpan.FromMinutes(5));

        calc.Add(3, 11).Should().Be(-1);
        calc.Since(clock).Should().Be(TimeSpan.FromMinutes(5));
        #endregion
    }

    [Fact]
    public void Out_arguments()
    {
        var calc = Mock.Of<ICalculator>();

        #region mocks-matchers-out
        calc.TryParse("7", out Arg.Any<int>()).Returns(call =>
        {
            call[1] = 7;
            return true;
        });

        var parsed = calc.TryParse("7", out var value);

        parsed.Should().BeTrue();
        value.Should().Be(7);
        #endregion
    }

    [Fact]
    public void A_response_can_read_the_arguments()
    {
        var calc = Mock.Of<ICalculator>();

        #region mocks-matchers-call-info
        calc.Add(Arg.Any<int>(), Arg.Any<int>()).Returns(call => call.ArgAt<int>(0) * call.ArgAt<int>(1));

        calc.Add(3, 4).Should().Be(12);
        #endregion
    }

    [Fact]
    public void Arg_Do_captures_each_matching_argument()
    {
        var calc = Mock.Of<ICalculator>();

        #region mocks-matchers-arg-do
        var seen = new List<int>();
        calc.Add(Arg.Do<int>(seen.Add), 1);

        calc.Add(4, 1);
        calc.Add(5, 2);

        seen.Should().Equal([4]);
        #endregion
    }

    [Fact]
    public void Span_arguments()
    {
        var tokenizer = Mock.Of<ITokenizer>();

        #region mocks-matchers-span
        tokenizer.Count("one").Returns(1);
        tokenizer.Setup().Count(SpanArg<char>.Is(text => text.IndexOf(' ') >= 0)).Returns(2);

        tokenizer.Count("one").Should().Be(1);
        tokenizer.Count("one two").Should().Be(2);
        tokenizer.Count("three").Should().Be(0);
        tokenizer.Calls().Count(SpanArg<char>.Is("one")).Count.Should().Be(1);
        #endregion
    }

    [Fact]
    public void A_response_writes_into_a_span_argument()
    {
        var tokenizer = Mock.Of<ITokenizer>();

        #region mocks-matchers-span-write
        tokenizer.Setup().TryWrite(SpanArg<char>.Any(), Arg<int>.Any()).Returns(call =>
        {
            "ok".CopyTo(call.ArgAt<char[]>(0));
            call[1] = 2;
            return true;
        });

        Span<char> buffer = stackalloc char[8];
        var wrote = tokenizer.TryWrite(buffer, out var written);

        wrote.Should().BeTrue();
        new string(buffer[..written]).Should().Be("ok");
        #endregion
    }

    [Fact]
    public void Matchers_in_checks()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);

        #region mocks-matchers-received
        calc.Received().Add(Arg.Is<int>(x => x > 0), 2);
        calc.Calls().Add(Arg<int>.Is(x => x > 0), 2).Count.Should().Be(1);
        #endregion
    }
}
