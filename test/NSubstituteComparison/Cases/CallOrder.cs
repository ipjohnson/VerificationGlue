namespace NSubstituteComparison.Cases;

[Area("Call order", 9)]
public static class CallOrder
{
    [Case("Calls to two mocks in the order the check expects, and reversed")]
    public static void Two_mocks_in_order_and_reversed(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var notifier = Mock.Of<INotifier>();
        calc.Add(1, 2);
        notifier.Notify(3);

        observe.Check("Add(1, 2) then Notify(3)", () => Received.InOrder(() =>
        {
            calc.Add(1, 2);
            notifier.Notify(3);
        }));
        observe.Check("Notify(3) then Add(1, 2)", () => Received.InOrder(() =>
        {
            notifier.Notify(3);
            calc.Add(1, 2);
        }));
    }

    [Case("A call received twice and expected once or twice")]
    public static void Repeated_call(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var notifier = Mock.Of<INotifier>();
        calc.Reset();
        calc.Reset();
        notifier.Notify(1);

        observe.Check("Reset() then Notify(1)", () => Received.InOrder(() =>
        {
            calc.Reset();
            notifier.Notify(1);
        }));
        observe.Check("Reset() twice then Notify(1)", () => Received.InOrder(() =>
        {
            calc.Reset();
            calc.Reset();
            notifier.Notify(1);
        }));
    }

    [Case("Arg matchers in the expected calls")]
    public static void Matchers(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var notifier = Mock.Of<INotifier>();
        calc.Add(1, 2);
        notifier.Notify(3);
        calc.Add(5, 6);

        observe.Check("Add(any, 2) then Notify(any)", () => Received.InOrder(() =>
        {
            calc.Add(Arg.Any<int>(), 2);
            notifier.Notify(Arg.Any<int>());
        }));
        observe.Check("Add(any, any) then Notify(any)", () => Received.InOrder(() =>
        {
            calc.Add(Arg.Any<int>(), Arg.Any<int>());
            notifier.Notify(Arg.Any<int>());
        }));
        observe.Check("Notify(> 0) then Add(5, any)", () => Received.InOrder(() =>
        {
            notifier.Notify(Arg.Is<int>(id => id > 0));
            calc.Add(5, Arg.Any<int>());
        }));
    }

    [Case("Calls that no expected call matches, to the same mocks and to another mock")]
    public static void Unrelated_calls(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var notifier = Mock.Of<INotifier>();
        var other = Mock.Of<INotifier>();
        notifier.Notify(9);
        other.Notify(3);
        calc.Add(1, 2);
        calc.Reset();
        other.Notify(3);
        notifier.Notify(3);
        calc.Add(7, 8);

        observe.Check("Add(1, 2) then Notify(3)", () => Received.InOrder(() =>
        {
            calc.Add(1, 2);
            notifier.Notify(3);
        }));
    }

    [Case("Property reads, outside the check and inside it")]
    [Difference(
        "Both libraries leave property reads out of the order. VerificationGlue.Mocks answers a read inside the check from its setups, " +
        "so Notify(calc.Mode) expects Notify(4). NSubstitute answers it with the default value and expects Notify(0).")]
    public static void Property_reads(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var notifier = Mock.Of<INotifier>();
        calc.Mode.Returns(4);
        calc.Reset();
        _ = calc.Mode;
        notifier.Notify(4);

        observe.Check("Reset() then Notify(calc.Mode)", () => Received.InOrder(() =>
        {
            calc.Reset();
            notifier.Notify(calc.Mode);
        }));
        observe.Check("Mode read then Reset()", () => Received.InOrder(() =>
        {
            _ = calc.Mode;
            calc.Reset();
        }));
    }

    [Case("The calls in the check are not recorded")]
    public static void Calls_in_the_check_are_not_recorded(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var notifier = Mock.Of<INotifier>();
        calc.Reset();
        notifier.Notify(1);

        observe.Check("Reset() then Notify(1)", () => Received.InOrder(() =>
        {
            calc.Reset();
            notifier.Notify(1);
        }));
        observe.Check("Received(1).Reset()", () => calc.Received(1).Reset());
        observe.Check("Received(1).Notify(1)", () => notifier.Received(1).Notify(1));
    }

    [Case("Two mocks of one type")]
    public static void Two_mocks_of_one_type(Observations observe)
    {
        var first = Mock.Of<INotifier>();
        var second = Mock.Of<INotifier>();
        second.Notify(1);
        first.Notify(1);

        observe.Check("second then first", () => Received.InOrder(() =>
        {
            second.Notify(1);
            first.Notify(1);
        }));
        observe.Check("first then second", () => Received.InOrder(() =>
        {
            first.Notify(1);
            second.Notify(1);
        }));
    }
}
