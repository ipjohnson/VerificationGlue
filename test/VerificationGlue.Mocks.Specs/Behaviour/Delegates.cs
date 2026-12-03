// case: mocks-behaviour-0018
// layer: behaviour
// origin: mock-a-delegate.md, a mock of Func<T, TResult>, Action<T> and a declared delegate type
// expect: pass

[assembly: VerificationGlue.Mocks.GenerateMock(typeof(System.Func<int, int>))]

namespace VerificationGlue.Mocks.Specs.Behaviour;

public delegate int ParseNumber(string text, out int consumed);

public class Delegates
{
    private static readonly Attribute[] NoAttributes = [];

    [Mock]
    public Action<int>? Ticked { get; set; }

    [VerifyTest]
    public void Returns_answers_a_call_of_a_Func_and_leaves_other_arguments_unconfigured()
    {
        var format = Mock.Of<Func<int, string>>();

        format(1).Returns("one");

        Assert.Equal("one", format(1));
        Assert.Equal("one", format.Invoke(1));
        Assert.Equal("", format(2));
    }

    [VerifyTest]
    public void Received_and_DidNotReceive_check_the_calls_of_an_Action()
    {
        var log = Mock.Of<Action<string>>();

        log("started");
        log("started");

        log.Received(2)("started");
        log.Received().Invoke("started");
        log.DidNotReceive()("stopped");
        log.ReceivedWithAnyArgs(2)(default!);
    }

    [VerifyTest]
    public void Received_fails_with_the_expected_call_and_the_calls_received()
    {
        var log = Mock.Of<Action<string>>();

        log("started");

        var error = Assert.Throws<ReceivedCallsException>(() => log.Received()("stopped"));
        Assert.Equal(
            """
            Expected at least one call to System_Action_1_System_String_Mock.Invoke(stopped), but received 0.
            Calls received:
              Invoke(started)
            """.ReplaceLineEndings("\n"),
            error.Message);
    }

    [VerifyTest]
    public void A_declared_delegate_sets_an_out_argument_from_a_Returns_factory()
    {
        var parse = Mock.Of<ParseNumber>();

        parse("42", out Arg.Any<int>()).Returns(call =>
        {
            call[1] = 2;
            return 42;
        });

        Assert.Equal(42, parse("42", out var consumed));
        Assert.Equal(2, consumed);
        parse.Received(1)("42", out Arg.Any<int>());
    }

    [VerifyTest]
    public void Arg_matchers_bind_to_the_argument_they_are_written_in()
    {
        var add = Mock.Of<Func<int, int, int>>();

        add(0, Arg.Any<int>()).Returns(9);
        add(Arg.Is<int>(a => a > 100), 1).Returns(-1);

        Assert.Equal(9, add(0, 5));
        Assert.Equal(0, add(5, 0));
        Assert.Equal(-1, add(101, 1));
    }

    [VerifyTest]
    public void Throws_and_When_Do_run_on_a_matching_call()
    {
        var format = Mock.Of<Func<int, string>>();
        var log = Mock.Of<Action<string>>();
        var logged = new List<string>();

        format(0).Throws(new ArgumentOutOfRangeException());
        log.When(l => l(Arg.Any<string>())).Do(call => logged.Add((string)call[0]!));

        Assert.Throws<ArgumentOutOfRangeException>(() => format(0));
        log("a");
        Assert.Equal(["a"], logged);
    }

    [VerifyTest]
    public void The_typed_surface_sets_up_and_counts_Invoke()
    {
        var format = Mock.Of<Func<int, string>>();

        format.Setup().Invoke(Arg<int>.Is(x => x > 0)).Returns("positive");
        format(3);

        Assert.Equal("positive", format(4));
        Assert.Equal(2, format.Calls().Invoke(Arg<int>.Any()).Count);
    }

    [VerifyTest]
    public void Each_mock_has_its_own_calls_and_ClearReceivedCalls_forgets_them()
    {
        var first = Mock.Of<Action<string>>();
        var second = Mock.Of<Action<string>>();

        first("a");
        second.DidNotReceive()("a");
        first.ClearReceivedCalls();

        first.DidNotReceive()("a");
    }

    [VerifyTest]
    public void An_unconfigured_delegate_that_returns_an_interface_returns_a_recursive_mock()
    {
        var resolve = Mock.Of<Func<IGreeter>>();

        resolve().Greet("Ada").Returns("Hello, Ada");

        Assert.Equal("Hello, Ada", resolve().Greet("Ada"));
    }

    [VerifyTest]
    public void Received_InOrder_checks_delegate_and_interface_calls_together()
    {
        var log = Mock.Of<Action<string>>();
        var notifier = Mock.Of<INotifier>();

        log("saving");
        notifier.Notify(1);

        Received.InOrder(() =>
        {
            log("saving");
            notifier.Notify(1);
        });
        Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            notifier.Notify(1);
            log("saving");
        }));
    }

    [VerifyTest]
    public void MockRegistry_creates_a_delegate_mock_named_in_a_Mock_attribute_or_GenerateMock()
    {
        var ticked = (Action<int>)MockRegistry.Create(typeof(Action<int>));
        var doubled = Make<Func<int, int>>();
        doubled(3).Returns(6);

        ticked(5);

        Assert.Equal(6, doubled(3));
        ticked.Received()(5);
    }

    [VerifyTest]
    public void An_unused_setup_on_a_delegate_mock_fails_the_unused_setup_check()
    {
        var format = Mock.Of<Func<int, string>>();
        format(1).Returns("one");

        var failure = Assert.Throws<UnusedSetupException>(() => UnusedSetups.Check(NoAttributes, [format]));

        Assert.Contains("System_Func_2_System_Int32_System_String_Mock.Invoke(1) at ", failure.Message);
    }

    [VerifyTest]
    public void A_delegate_mock_refuses_constructor_arguments()
    {
        object?[] arguments = [1];

        var error = Assert.Throws<ArgumentException>(() => Mock.Of<Action<string>>(arguments));

        Assert.Contains("System.Action`1[System.String] is a delegate, so its mock takes no constructor arguments", error.Message);
    }

    [VerifyTest]
    public void A_delegate_that_is_not_a_mock_fails_Received_with_a_message()
    {
        Action<string> notAMock = _ => { };

        var error = Assert.Throws<ArgumentException>(() => notAMock.Received()("a"));

        Assert.Contains("is not a generated mock", error.Message);
    }

    private static T Make<T>()
        where T : class => Mock.Of<T>();
}
