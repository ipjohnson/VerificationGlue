// case: mocks-behaviour-0021
// layer: behaviour
// origin: failure-record.md, What the runner already holds: each call with its arguments by parameter name and what it returned or threw
// expect: pass

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class CallResults
{
    [VerifyTest]
    public void A_call_keeps_what_the_mock_returned_and_its_arguments_by_name()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);

        calc.Add(1, 2);
        calc.Add(4, 5);

        var adapter = ((IMock)calc).Adapter;
        var calls = adapter.ReceivedCalls();
        Assert.Equal(2, calls.Count);
        Assert.True(calls[0].HasReturned);
        Assert.Equal(3, calls[0].Returned);
        Assert.Equal(0, calls[1].Returned);
        Assert.Equal(["a", "b"], adapter.ParameterNames(calls[0]));
    }

    [VerifyTest]
    public void A_call_whose_response_throws_keeps_the_exception()
    {
        var calc = Mock.Of<ICalculator>();
        var error = new DivideByZeroException();
        calc.Divide(Arg.Any<int>(), 0).Throws(error);

        Assert.Throws<DivideByZeroException>(() => calc.Divide(1, 0));

        var call = Assert.Single(((IMock)calc).Adapter.ReceivedCalls());
        Assert.Same(error, call.Threw);
        Assert.False(call.HasReturned);
    }

    [VerifyTest]
    public async Task A_task_that_ran_to_completion_keeps_its_result()
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(2).Returns(Task.FromResult(4));

        await calc.ComputeAsync(2);
        await calc.NameAsync();

        var calls = ((IMock)calc).Adapter.ReceivedCalls();
        Assert.True(calls[0].HasTaskResult);
        Assert.Equal(4, calls[0].TaskResult);
        Assert.True(calls[1].HasTaskResult);
        Assert.Equal("", calls[1].TaskResult);
    }

    [VerifyTest]
    public void A_void_call_returns_nothing_and_a_setter_names_its_value()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Reset();
        calc.Mode = default;

        var adapter = ((IMock)calc).Adapter;
        var calls = adapter.ReceivedCalls();
        Assert.False(calls[0].HasReturned);
        Assert.Empty(adapter.ParameterNames(calls[0]));
        Assert.Equal(["value"], adapter.ParameterNames(calls[1]));
    }

    [VerifyTest]
    public void A_response_that_calls_another_mock_records_each_result_on_its_own_call()
    {
        var inner = Mock.Of<ICalculator>();
        inner.Add(1, 1).Returns(2);
        var outer = Mock.Of<ICalculator>();
        outer.Add(Arg.Any<int>(), Arg.Any<int>()).Returns(_ => inner.Add(1, 1) * 10);

        outer.Add(3, 3);

        Assert.Equal(2, Assert.Single(((IMock)inner).Adapter.ReceivedCalls()).Returned);
        Assert.Equal(20, Assert.Single(((IMock)outer).Adapter.ReceivedCalls()).Returned);
    }
}
