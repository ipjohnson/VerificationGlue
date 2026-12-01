namespace NSubstituteComparison.Cases;

[Area("Any arguments", 8)]
public static class AnyArguments
{
    [Case("ReturnsForAnyArgs with a value")]
    public static void Returns_for_any_args(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).ReturnsForAnyArgs(7);

        observe.Record("Add(1, 2)", calc.Add(1, 2));
        observe.Record("Add(5, 6)", calc.Add(5, 6));
        observe.Record("Divide(1, 2)", calc.Divide(1, 2));
    }

    [Case("ReturnsForAnyArgs with several values")]
    public static void Returns_for_any_args_in_turn(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(0, 0).ReturnsForAnyArgs(1, 2);

        observe.Record("Add(3, 4)", calc.Add(3, 4));
        observe.Record("Add(5, 6)", calc.Add(5, 6));
        observe.Record("Add(7, 8)", calc.Add(7, 8));
    }

    [Case("ReturnsForAnyArgs with a factory that reads the arguments")]
    public static void Returns_for_any_args_from_a_factory(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(0, 0).ReturnsForAnyArgs(x => x.ArgAt<int>(0) * 10 + x.ArgAt<int>(1));

        observe.Record("Add(3, 4)", calc.Add(3, 4));
        observe.Record("Add(0, 0)", calc.Add(0, 0));
    }

    [Case("ReturnsForAnyArgs on Task<int> and ValueTask<int> members")]
    public static async Task Returns_for_any_args_on_async_members(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(1).ReturnsForAnyArgs(5);
        calc.CountAsync().ReturnsForAnyArgs(3);

        observe.Record("ComputeAsync(9)", await calc.ComputeAsync(9));
        observe.Record("CountAsync()", await calc.CountAsync());
    }

    [Case("ReturnsForAnyArgs ignores the matchers in its setup call")]
    public static void Returns_for_any_args_ignores_matchers(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(Arg.Is<int>(x => x > 100), 2).ReturnsForAnyArgs(4);

        observe.Record("Add(1, 1)", calc.Add(1, 1));
    }

    [Case("ReturnsForAnyArgs on string, out, params and property members")]
    public static void Returns_for_any_args_on_other_shapes(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Describe("x").ReturnsForAnyArgs("any");
        calc.TryParse("", out _).ReturnsForAnyArgs(true);
        calc.Sum(1).ReturnsForAnyArgs(9);
        calc.Mode.ReturnsForAnyArgs(5);

        observe.Record("Describe(null)", calc.Describe(null));
        observe.Record("TryParse(\"abc\", out value)", calc.TryParse("abc", out var value));
        observe.Record("value", value);
        observe.Record("Sum(1, 2, 3)", calc.Sum(1, 2, 3));
        observe.Record("Sum()", calc.Sum());
        observe.Record("Mode", calc.Mode);
    }

    [Case("A later ReturnsForAnyArgs hides an earlier exact setup, and a later exact setup wins over it")]
    public static void Returns_for_any_args_precedence(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);
        calc.Add(0, 0).ReturnsForAnyArgs(9);
        observe.Record("Add(1, 2) after ReturnsForAnyArgs", calc.Add(1, 2));

        calc.Add(1, 2).Returns(4);
        observe.Record("Add(1, 2) after the exact setup", calc.Add(1, 2));
        observe.Record("Add(5, 5)", calc.Add(5, 5));
    }

    [Case("The call inside ReturnsForAnyArgs is not a received call")]
    public static void Returns_for_any_args_setup_call_is_not_received(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).ReturnsForAnyArgs(3);

        observe.Try("DidNotReceiveWithAnyArgs().Add(0, 0)", () => calc.DidNotReceiveWithAnyArgs().Add(0, 0));
    }

    [Case("ReceivedWithAnyArgs passes for a call with other arguments")]
    public static void Received_with_any_args(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);

        observe.Try("ReceivedWithAnyArgs().Add(0, 0)", () => calc.ReceivedWithAnyArgs().Add(0, 0));
        observe.Try("ReceivedWithAnyArgs().Divide(0, 0)", () => calc.ReceivedWithAnyArgs().Divide(0, 0));
    }

    [Case("ReceivedWithAnyArgs with a count")]
    public static void Received_with_any_args_and_a_count(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);
        calc.Add(3, 4);

        observe.Try("ReceivedWithAnyArgs(2).Add(0, 0)", () => calc.ReceivedWithAnyArgs(2).Add(0, 0));
        observe.Try("ReceivedWithAnyArgs(1).Add(0, 0)", () => calc.ReceivedWithAnyArgs(1).Add(0, 0));
        observe.Try("ReceivedWithAnyArgs(3).Add(0, 0)", () => calc.ReceivedWithAnyArgs(3).Add(0, 0));
        observe.Try("ReceivedWithAnyArgs(0).Divide(0, 0)", () => calc.ReceivedWithAnyArgs(0).Divide(0, 0));
    }

    [Case("DidNotReceiveWithAnyArgs")]
    public static void Did_not_receive_with_any_args(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        observe.Try("DidNotReceiveWithAnyArgs().Add(0, 0) before a call", () => calc.DidNotReceiveWithAnyArgs().Add(0, 0));

        calc.Add(5, 6);
        observe.Try("DidNotReceiveWithAnyArgs().Add(0, 0) after Add(5, 6)", () => calc.DidNotReceiveWithAnyArgs().Add(0, 0));
        observe.Try("DidNotReceiveWithAnyArgs().Divide(0, 0)", () => calc.DidNotReceiveWithAnyArgs().Divide(0, 0));
    }

    [Case("ReceivedWithAnyArgs ignores the matchers in its check")]
    public static void Received_with_any_args_ignores_matchers(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);

        observe.Try("ReceivedWithAnyArgs().Add(Arg.Is<int>(x => x > 100), 2)", () => calc.ReceivedWithAnyArgs().Add(Arg.Is<int>(x => x > 100), 2));
        observe.Try("DidNotReceiveWithAnyArgs().Add(Arg.Is<int>(x => x > 100), 2)", () => calc.DidNotReceiveWithAnyArgs().Add(Arg.Is<int>(x => x > 100), 2));
    }

    [Case("ReceivedWithAnyArgs on a property set, an out argument and a params argument")]
    public static void Received_with_any_args_on_other_shapes(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Mode = 3;
        calc.TryParse("7", out _);
        calc.Sum(1, 2);

        observe.Try("ReceivedWithAnyArgs().Mode = 0", () => calc.ReceivedWithAnyArgs().Mode = 0);
        observe.Try("DidNotReceiveWithAnyArgs().Mode = 0", () => calc.DidNotReceiveWithAnyArgs().Mode = 0);
        observe.Try("ReceivedWithAnyArgs(1).TryParse(\"\", out _)", () => calc.ReceivedWithAnyArgs(1).TryParse("", out _));
        observe.Try("ReceivedWithAnyArgs(1).Sum()", () => calc.ReceivedWithAnyArgs(1).Sum());
    }

    [Case("A WithAnyArgs check is not a received call")]
    public static void Received_with_any_args_is_not_a_call(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);
        calc.ReceivedWithAnyArgs().Add(0, 0);
        calc.DidNotReceiveWithAnyArgs().Divide(0, 0);

        observe.Try("Received(1).Add(1, 2)", () => calc.Received(1).Add(1, 2));
        observe.Try("DidNotReceive().Divide(0, 0)", () => calc.DidNotReceive().Divide(0, 0));
    }
}
