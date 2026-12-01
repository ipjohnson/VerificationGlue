// case: mocks-behaviour-0016
// layer: behaviour
// origin: getting-started-mocks.md, Unused setups: a setup that no call matched fails the test at its end
// expect: pass

using System.Runtime.CompilerServices;

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class UnusedSetupCheck
{
    private static readonly Attribute[] NoAttributes = [];

    [VerifyTest]
    public void An_unused_setup_fails_with_its_file_and_line()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3); var line = Line();

        var failure = Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check(NoAttributes, [calc]));

        Assert.Equal(
            "1 setup on the test's mocks matched no call:\n" +
            $"  {MockName(calc)}.Add(1, 2) at {ThisFile()}:{line}\n" +
            "Remove the setup, call AllowUnused() on it, or add [AllowUnusedSetups] to the test, its class or its assembly.",
            failure.Message);
    }

    [VerifyTest]
    public void A_setup_that_answered_one_call_passes()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);

        calc.Add(1, 2);

        UnusedSetups.Check(NoAttributes, [calc]);
    }

    [VerifyTest]
    public void A_call_made_before_the_setup_does_not_use_it()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);
        calc.Add(1, 2).Returns(3);

        Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check(NoAttributes, [calc]));
    }

    [VerifyTest]
    public void A_call_that_another_setup_answered_still_uses_a_setup_it_matches()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(Arg.Any<int>(), 2).Returns(1);
        calc.Add(1, 2).Returns(3);

        calc.Add(1, 2);

        UnusedSetups.Check(NoAttributes, [calc]);
    }

    [VerifyTest]
    public void A_check_with_Received_does_not_use_a_setup()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);

        calc.DidNotReceive().Add(1, 2);

        Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check(NoAttributes, [calc]));
    }

    [VerifyTest]
    public void A_setup_stays_used_after_ClearReceivedCalls()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);
        calc.Add(1, 2);

        calc.ClearReceivedCalls();

        UnusedSetups.Check(NoAttributes, [calc]);
    }

    [VerifyTest]
    public void Each_kind_of_setup_is_checked()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Divide(1, 0).Throws(new DivideByZeroException()); var throws = Line();
        calc.ComputeAsync(2).ReturnsForAnyArgs(4); var forAnyArgs = Line();
        calc.Setup().Add(5, 6).Returns(11); var typed = Line();
        calc.Setup().Reset().Does(_ => { }); var typedDoes = Line();
        calc.When(c => c.Divide(9, 9)).Do(_ => { }); var when = Line();
        calc.Echo(Arg.Do<string>(_ => { })); var argDo = Line();

        var failure = Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check(NoAttributes, [calc]));

        Assert.StartsWith("6 setups on the test's mocks matched no call:", failure.Message);
        Assert.All(new[] { throws, forAnyArgs, typed, typedDoes, when, argDo }, line => Assert.Contains($"{ThisFile()}:{line}\n", failure.Message));
    }

    [VerifyTest]
    public void Each_kind_of_setup_is_used_by_a_matching_call()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Divide(1, 0).Throws(new DivideByZeroException());
        calc.ComputeAsync(2).ReturnsForAnyArgs(4);
        calc.Setup().Add(5, 6).Returns(11);
        calc.Setup().Reset().Does(_ => { });
        calc.When(c => c.Divide(9, 9)).Do(_ => { });
        calc.Echo(Arg.Do<string>(_ => { }));

        Assert.Throws<DivideByZeroException>(() => calc.Divide(1, 0));
        calc.ComputeAsync(7);
        calc.Add(5, 6);
        calc.Reset();
        calc.Divide(9, 9);
        calc.Echo("a");

        UnusedSetups.Check(NoAttributes, [calc]);
    }

    [VerifyTest]
    public void Arg_Do_with_Returns_is_one_setup()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(Arg.Do<int>(_ => { }), 1).Returns(2);

        var failure = Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check(NoAttributes, [calc]));

        Assert.StartsWith("1 setup on the test's mocks", failure.Message);
    }

    [VerifyTest]
    public void An_unused_setup_on_a_recursive_mock_is_reported()
    {
        var calc = Mock.Of<ICalculator>();
        calc.History.Last.Returns(5);

        var failure = Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check(NoAttributes, [calc]));

        // An optimized build can map this statement to the line before it, so only the file is checked.
        Assert.Contains($"{MockName(calc.History)}.get_Last() at {ThisFile()}:", failure.Message);
    }

    [VerifyTest]
    public void AllowUnused_lets_one_setup_go_unused()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3).AllowUnused();
        calc.Setup().Add(3, 4).AllowUnused().Returns(7);
        calc.Setup().Reset().Does(_ => { }).AllowUnused();
        calc.When(c => c.Reset()).Do(_ => { }).AllowUnused();
        calc.Add(5, 6).Returns(11); var line = Line();

        var failure = Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check(NoAttributes, [calc]));

        Assert.StartsWith("1 setup on the test's mocks", failure.Message);
        Assert.Contains($"Add(5, 6) at {ThisFile()}:{line}", failure.Message);
    }

    [VerifyTest]
    public void Values_that_are_not_mocks_and_a_null_list_are_ignored()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);

        UnusedSetups.Check(NoAttributes, ["text", 5, null]);
        UnusedSetups.Check(NoAttributes, null);
    }

    [VerifyTest]
    public void The_last_attribute_in_the_list_wins()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);

        UnusedSetups.Check([new AllowUnusedSetupsAttribute(false), new AllowUnusedSetupsAttribute()], [calc]);
        Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check([new AllowUnusedSetupsAttribute(), new AllowUnusedSetupsAttribute(false)], [calc]));
    }

    [VerifyTest]
    public void A_test_with_no_switch_in_an_assembly_with_none_is_checked() =>
        Assert.Throws<UnusedSetupException>(() => CheckUnused(typeof(Switches), nameof(Switches.No_attribute)));

    [VerifyTest]
    public void The_switch_on_the_method_allows_unused_setups() =>
        CheckUnused(typeof(Switches), nameof(Switches.Allowed_on_the_method));

    [VerifyTest]
    public void The_switch_on_the_class_allows_unused_setups() =>
        CheckUnused(typeof(AllowedSwitches), nameof(AllowedSwitches.No_attribute));

    [VerifyTest]
    public void The_switch_on_the_method_wins_over_the_class() =>
        Assert.Throws<UnusedSetupException>(() => CheckUnused(typeof(AllowedSwitches), nameof(AllowedSwitches.Checked_on_the_method)));

    [VerifyTest]
    public void A_derived_test_class_reads_the_switch_of_its_base() =>
        CheckUnused(typeof(DerivedSwitches), nameof(DerivedSwitches.No_attribute));

    [VerifyTest]
    public void A_nested_test_class_reads_the_switch_of_the_class_around_it() =>
        CheckUnused(typeof(AllowedSwitches.Nested), nameof(AllowedSwitches.Nested.No_attribute));

    /// <summary>Checks a mock with an unused setup as the arguments of <paramref name="testClass"/>.<paramref name="method"/>.</summary>
    private static void CheckUnused(Type testClass, string method)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);

        UnusedSetups.Check(testClass.GetMethod(method)!, [calc]);
    }

    private static int Line([CallerLineNumber] int line = 0) => line;

    private static string ThisFile([CallerFilePath] string file = "") => file;

    private static string MockName(object mock) => ((IMock)mock).Adapter.MockName;

    public class Switches
    {
        public void No_attribute()
        {
        }

        [AllowUnusedSetups]
        public void Allowed_on_the_method()
        {
        }
    }

    [AllowUnusedSetups]
    public class AllowedSwitches
    {
        public void No_attribute()
        {
        }

        [AllowUnusedSetups(false)]
        public void Checked_on_the_method()
        {
        }

        public class Nested
        {
            public void No_attribute()
            {
            }
        }
    }

    public class DerivedSwitches : AllowedSwitches;
}
