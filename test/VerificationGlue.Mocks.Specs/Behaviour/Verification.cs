// case: mocks-behaviour-0003
// layer: behaviour
// origin: mocks.md, Surface: Received, Received(count) and DidNotReceive
// expect: pass

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class Verification
{
    [VerifyTest]
    public void Received_passes_for_a_call_that_was_made()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Add(1, 2);
        calc.Reset();
        calc.Reset();

        calc.Received().Add(1, 2);
        calc.Received(2).Reset();
        calc.Received().Add(Arg.Any<int>(), Arg.Is<int>(b => b > 1));
        calc.DidNotReceive().Divide(Arg.Any<int>(), Arg.Any<int>());
    }

    [VerifyTest]
    public void A_check_is_not_recorded_as_a_call()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Reset();
        calc.Received().Reset();
        calc.Received(1).Reset();

        Assert.Single(((IMock)calc).Adapter.ReceivedCalls());
    }

    [VerifyTest]
    public void Received_fails_with_the_expected_call_and_the_calls_received()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Add(3, 4);

        var error = Assert.Throws<ReceivedCallsException>(() => calc.Received().Add(1, 2));
        Assert.Equal(
            """
            Expected at least one call to VerificationGlue_Mocks_Specs_Behaviour_ICalculator_Mock.Add(1, 2), but received 0.
            Calls received:
              Add(3, 4)
            """.ReplaceLineEndings("\n"),
            error.Message);
    }

    [VerifyTest]
    public void Received_with_a_count_and_DidNotReceive_fail_on_the_wrong_count()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Reset();

        Assert.StartsWith("Expected exactly 2 calls to", Assert.Throws<ReceivedCallsException>(() => calc.Received(2).Reset()).Message);
        Assert.StartsWith("Expected no calls to", Assert.Throws<ReceivedCallsException>(() => calc.DidNotReceive().Reset()).Message);
    }

    [VerifyTest]
    public void Checks_take_no_value_from_a_response_sequence_and_give_the_same_result_when_repeated()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(10, 20, 30);

        var first = calc.Add(1, 2);
        calc.Received(1).Add(1, 2);
        calc.Received(1).Add(1, 2);
        var counts = new[] { calc.Calls().Add(1, 2) == 1, calc.Calls().Add(1, 2) == 1 };
        var failures = new[]
        {
            Assert.Throws<ReceivedCallsException>(() => calc.DidNotReceive().Add(1, 2)).Message,
            Assert.Throws<ReceivedCallsException>(() => calc.DidNotReceive().Add(1, 2)).Message,
        };
        var second = calc.Add(1, 2);

        Assert.Equal(10, first);
        Assert.Equal([true, true], counts);
        Assert.Equal(failures[0], failures[1]);
        Assert.Equal(20, second);
        calc.Received(2).Add(1, 2);
    }

    [VerifyTest]
    public void Received_checks_property_reads_and_writes()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Mode = Mode.Scientific;
        _ = calc.Label;

        calc.Received().Mode = Mode.Scientific;
        calc.DidNotReceive().Mode = Mode.Basic;
        _ = calc.Received().Label;
    }

    [VerifyTest]
    public void ClearReceivedCalls_leaves_only_later_calls_for_Received_and_Calls()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);
        calc.Reset();

        calc.ClearReceivedCalls();
        calc.Add(1, 2);

        calc.Received(1).Add(1, 2);
        calc.DidNotReceive().Reset();
        Assert.True(calc.Calls().Add(1, 2) == 1);
        Assert.True(calc.Calls().Reset() == 0);
        Assert.Single(((IMock)calc).Adapter.ReceivedCalls());
    }

    [VerifyTest]
    public void ClearReceivedCalls_keeps_every_setup()
    {
        var calc = Mock.Of<ICalculator>();
        var resets = 0;
        calc.Add(1, 2).Returns(3);
        calc.Divide(1, 0).Throws(new DivideByZeroException());
        calc.Setup().Add(5, 5).Returns(10);
        calc.Echo(Arg.Any<string>()).ReturnsForAnyArgs("echo");
        calc.ComputeAsync(4).Returns(16);
        calc.When(c => c.Reset()).Do(_ => resets++);
        calc.Scale(ref Arg.Any<int>()).Returns(1, 2, 3);
        calc.Mode = Mode.Scientific;
        var value = 0;
        var first = calc.Scale(ref value);
        var history = calc.History;

        calc.ClearReceivedCalls();

        Assert.Equal(3, calc.Add(1, 2));
        Assert.Throws<DivideByZeroException>(() => calc.Divide(1, 0));
        Assert.Equal(10, calc.Add(5, 5));
        Assert.Equal("echo", calc.Echo("hi"));
        Assert.Equal(16, calc.ComputeAsync(4).Result);
        calc.Reset();
        Assert.Equal(1, resets);
        Assert.Equal([1, 2], [first, calc.Scale(ref value)]);
        Assert.Equal(Mode.Scientific, calc.Mode);
        Assert.Same(history, calc.History);
    }

    [VerifyTest]
    public void A_check_after_ClearReceivedCalls_lists_only_later_calls()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);
        calc.ClearReceivedCalls();

        var empty = Assert.Throws<ReceivedCallsException>(() => calc.Received().Add(1, 2));
        calc.Add(3, 4);
        var later = Assert.Throws<ReceivedCallsException>(() => calc.Received().Add(1, 2));

        Assert.EndsWith("but received 0.\nThe mock received no calls.", empty.Message);
        Assert.EndsWith("but received 0.\nCalls received:\n  Add(3, 4)", later.Message);
    }

    [VerifyTest]
    public void ClearReceivedCalls_clears_only_its_own_mock()
    {
        var calc = Mock.Of<ICalculator>();
        var other = Mock.Of<ICalculator>();
        calc.Add(1, 2);
        other.Add(1, 2);

        calc.ClearReceivedCalls();

        calc.DidNotReceive().Add(1, 2);
        other.Received(1).Add(1, 2);
    }

    [VerifyTest]
    public void ClearReceivedCalls_rejects_an_object_that_is_not_a_mock()
    {
        var error = Assert.Throws<ArgumentException>(() => new object().ClearReceivedCalls());

        Assert.StartsWith("System.Object is not a generated mock.", error.Message);
    }
}
