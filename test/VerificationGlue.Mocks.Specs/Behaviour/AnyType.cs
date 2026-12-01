// case: mocks-behaviour-0014
// layer: behaviour
// origin: migrate-from-nsubstitute.md, Arg.AnyType: a check of ILogger.Log<TState> matches any TState
// expect: pass

using Microsoft.Extensions.Logging;

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class AnyTypeMatching
{
    [VerifyTest]
    public void Received_with_AnyType_checks_that_a_logger_logged_an_error()
    {
        var logger = Mock.Of<ILogger<ICalculator>>();

        logger.LogError(new InvalidOperationException("boom"), "Order {Id} failed", 7);
        logger.LogInformation("Order {Id} saved", 8);

        logger.Received(1).Log<Arg.AnyType>(
            LogLevel.Error, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<InvalidOperationException>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>());
        logger.Received(2).Log<Arg.AnyType>(
            Arg.Any<LogLevel>(), Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>());
        logger.DidNotReceive().Log<Arg.AnyType>(
            LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>());
    }

    [VerifyTest]
    public void A_failed_check_with_AnyType_names_AnyType_and_lists_the_calls()
    {
        var logger = Mock.Of<ILogger<ICalculator>>();
        logger.LogInformation("Order {Id} saved", 8);

        var error = Assert.Throws<ReceivedCallsException>(() => logger.Received().Log<Arg.AnyType>(
            LogLevel.Error, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()));

        Assert.Contains("Log<AnyType>(Error, Arg.Any<EventId>(), Arg.Any<AnyType>()", error.Message);
        Assert.Contains("Log<FormattedLogValues>(Information", error.Message);
    }

    [VerifyTest]
    public void Calls_counts_logger_calls_with_AnyType()
    {
        var logger = Mock.Of<ILogger<ICalculator>>();
        logger.LogError("Order {Id} failed", 7);
        logger.LogError("Order {Id} failed", 9);

        var count = logger.Calls().Log<Arg.AnyType>(
            LogLevel.Error, Arg<EventId>.Any(), Arg<Arg.AnyType>.Any(), Arg<Exception?>.Any(), Arg<Func<Arg.AnyType, Exception?, string>>.Any());

        Assert.True(count == 2);
    }

    [VerifyTest]
    public void A_setup_with_AnyType_answers_a_generic_call_for_each_type_argument()
    {
        var calc = Mock.Of<ICalculator>();
        var callbacks = 0;
        calc.When(c => c.Echo(Arg.Any<Arg.AnyType>())).Do(_ => callbacks++);

        calc.Echo(1);
        calc.Echo("a");
        calc.Echo(new List<int>());

        Assert.Equal(3, callbacks);
    }

    [VerifyTest]
    public void AnyType_matches_inside_an_array_or_a_generic_type_and_nowhere_else()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Echo(new[] { 1, 2 });
        calc.Echo(new List<string>());

        calc.Received(1).Echo(Arg.Any<Arg.AnyType[]>());
        calc.Received(1).Echo(Arg.Any<List<Arg.AnyType>>());
        calc.DidNotReceive().Echo(Arg.Any<Dictionary<string, Arg.AnyType>>());
        calc.DidNotReceive().Echo(Arg.Any<Arg.AnyType[,]>());
    }

    [VerifyTest]
    public void An_exact_type_argument_still_matches_only_that_type()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Echo(1);

        calc.Received(1).Echo(Arg.Any<int>());
        calc.DidNotReceive().Echo(Arg.Any<long>());
        calc.Received(1).Echo<Arg.AnyType>(Arg.Any<Arg.AnyType>());
    }

    [VerifyTest]
    public void Arg_Is_with_AnyType_does_not_match_a_value_of_another_type()
    {
        var calc = Mock.Of<ICalculator>();

        calc.Echo(1);

        calc.DidNotReceive().Echo(Arg.Is<Arg.AnyType>(_ => true));
    }
}
