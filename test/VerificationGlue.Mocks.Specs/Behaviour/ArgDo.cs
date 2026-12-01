// case: mocks-behaviour-0015
// layer: behaviour
// origin: migrate-from-nsubstitute.md, Arg.Do: a matcher that captures the argument of each matching call
// expect: pass

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class ArgDo
{
    [VerifyTest]
    public void Do_captures_the_argument_of_each_matching_call()
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        calc.Add(Arg.Do<int>(seen.Add), 1);

        calc.Add(4, 1);
        calc.Add(5, 2);
        calc.Add(6, 1);

        Assert.Equal([4, 6], seen);
    }

    [VerifyTest]
    public void The_call_that_holds_Do_is_not_a_received_call()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(Arg.Do<int>(_ => { }), 1);

        calc.Add(4, 1);

        calc.Received(1).Add(Arg.Any<int>(), 1);
        Assert.Single(((IMock)calc).Adapter.ReceivedCalls());
    }

    [VerifyTest]
    public void Do_reads_the_argument_when_the_call_is_made()
    {
        var calc = Mock.Of<ICalculator>();
        var firsts = new List<string?>();
        calc.Echo(Arg.Do<List<string>>(list => firsts.Add(list.FirstOrDefault())));

        var names = new List<string> { "a" };
        calc.Echo(names);
        names[0] = "b";
        calc.Echo(names);

        Assert.Equal(["a", "b"], firsts);
    }

    [VerifyTest]
    public void Do_with_Returns_captures_and_answers()
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        calc.Add(Arg.Do<int>(seen.Add), Arg.Any<int>()).Returns(10);

        Assert.Equal(10, calc.Add(3, 4));
        Assert.Equal(10, calc.Add(5, 6));
        Assert.Equal([3, 5], seen);
        calc.Received(2).Add(Arg.Any<int>(), Arg.Any<int>());
    }

    [VerifyTest]
    public void Do_binds_to_the_argument_it_is_written_in_when_another_argument_holds_the_default()
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        calc.Add(0, Arg.Do<int>(seen.Add));

        calc.Add(0, 5);
        calc.Add(1, 6);

        Assert.Equal([5], seen);
    }

    [VerifyTest]
    public void Do_in_When_runs_with_the_callback()
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        var callbacks = 0;
        calc.When(c => c.Add(Arg.Do<int>(seen.Add), 2)).Do(_ => callbacks++);

        calc.Add(3, 2);
        calc.Add(4, 3);

        Assert.Equal([3], seen);
        Assert.Equal(1, callbacks);
    }

    [VerifyTest]
    public void Do_in_Received_does_not_run_its_action()
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        calc.Add(3, 1);

        calc.Received(1).Add(Arg.Do<int>(seen.Add), 1);
        calc.Add(4, 1);

        Assert.Empty(seen);
    }

    [VerifyTest]
    public void Typed_Setup_with_Arg_Do_captures_each_matching_call()
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        calc.Setup().Add(Arg<int>.Do(seen.Add), 1).Returns(7);

        Assert.Equal(7, calc.Add(8, 1));
        Assert.Equal(0, calc.Add(9, 2));
        Assert.Equal([8], seen);
        Assert.True(calc.Calls().Add(Arg<int>.Do(seen.Add), Arg<int>.Any()) == 2);
        Assert.Equal([8], seen);
    }

    [VerifyTest]
    public void Do_captures_a_null_argument()
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<string?>();
        calc.Echo(Arg.Do<string?>(seen.Add));

        calc.Echo<string?>(null);
        calc.Echo<string?>("a");

        Assert.Equal([null, "a"], seen);
    }

    [VerifyTest]
    public void Do_with_AnyType_matches_any_type_and_gives_the_action_only_its_own_type()
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<object>();
        calc.Echo(Arg.Do<object>(seen.Add));
        calc.Echo(Arg.Do<Arg.AnyType>(value => seen.Add(value)));

        calc.Echo<object>("a");
        calc.Echo(1);

        Assert.Equal(["a"], seen);
        calc.Received(2).Echo(Arg.Any<Arg.AnyType>());
    }
}
