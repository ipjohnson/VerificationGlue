// case: mocks-behaviour-0012
// layer: behaviour
// origin: migrate-from-nsubstitute.md, ReturnsForAnyArgs, ReceivedWithAnyArgs, DidNotReceiveWithAnyArgs and ThrowsAsync
// expect: pass

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class AnyArguments
{
    [VerifyTest]
    public void ReceivedWithAnyArgs_fails_with_any_for_each_argument_and_the_calls_received()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(3, 4);

        var error = Assert.Throws<ReceivedCallsException>(() => calc.ReceivedWithAnyArgs().Divide(1, 2));
        Assert.Equal(
            """
            Expected at least one call to VerificationGlue_Mocks_Specs_Behaviour_ICalculator_Mock.Divide(any, any), but received 0.
            Calls received:
              Add(3, 4)
            """.ReplaceLineEndings("\n"),
            error.Message);
        Assert.StartsWith("Expected exactly 2 calls to", Assert.Throws<ReceivedCallsException>(() => calc.ReceivedWithAnyArgs(2).Add(0, 0)).Message);
        Assert.StartsWith("Expected no calls to", Assert.Throws<ReceivedCallsException>(() => calc.DidNotReceiveWithAnyArgs().Add(0, 0)).Message);
    }

    [VerifyTest]
    public void ReceivedWithAnyArgs_with_a_negative_count_fails_and_leaves_no_pending_check()
    {
        var calc = Mock.Of<ICalculator>();

#pragma warning disable VGM0005 // The check fails before a mock call could follow it.
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.ReceivedWithAnyArgs(-1));
#pragma warning restore VGM0005
        calc.Add(1, 2);

        Assert.Single(((IMock)calc).Adapter.ReceivedCalls());
    }

    [VerifyTest]
    public void ReturnsForAnyArgs_and_ThrowsAsync_with_no_mock_call_before_them_fail()
    {
#pragma warning disable VGM0005 // The receivers are not mock calls on purpose.
        Assert.Throws<MockSetupException>(() => 5.ReturnsForAnyArgs(6));
        Assert.Throws<MockSetupException>(() => Task.CompletedTask.ThrowsAsync(new InvalidOperationException()));
#pragma warning restore VGM0005
    }

    [VerifyTest]
    public void The_any_argument_forms_keep_the_type_arguments_of_a_generic_call()
    {
        var calc = Mock.Of<ICalculator>();
        calc.Echo(1).ReturnsForAnyArgs(5);

        Assert.Equal(5, calc.Echo(9));
        Assert.Equal("", calc.Echo<string?>("a"));
        calc.ReceivedWithAnyArgs(1).Echo(0);
        calc.ReceivedWithAnyArgs(1).Echo<string?>(null);
        calc.DidNotReceiveWithAnyArgs().Echo(0L);
    }

    [VerifyTest]
    public async Task ReturnsForAnyArgs_after_an_await_applies_to_the_call_before_it()
    {
        var calc = Mock.Of<ICalculator>();
        var call = calc.Add(1, 2);
        await Task.Yield();
#pragma warning disable VGM0005 // The receiver is a local on purpose: the setup crosses the await.
        call.ReturnsForAnyArgs(8);
#pragma warning restore VGM0005

        Assert.Equal(8, calc.Add(5, 6));
    }

    [VerifyTest]
    public async Task ThrowsAsync_faults_a_ValueTask_of_string_member()
    {
        var calc = Mock.Of<ICalculator>();
        calc.NameAsync().ThrowsAsync(new TimeoutException("slow"));

        var task = calc.NameAsync();

        Assert.True(task.IsFaulted);
        Assert.Equal("slow", (await Assert.ThrowsAsync<TimeoutException>(async () => await calc.NameAsync())).Message);
    }
}
