using Microsoft.Extensions.Logging;

namespace NSubstituteComparison.Cases;

[Area("Argument matching", 1)]
public static class Matching
{
    [Case("Exact arguments match only the same values")]
    public static void Exact_arguments(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2).Returns(3);

        observe.Record("Add(1, 2)", calc.Add(1, 2));
        observe.Record("Add(2, 1)", calc.Add(2, 1));
    }

    [Case("Arg.Any matches every value")]
    public static void Any_for_every_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(Arg.Any<int>(), Arg.Any<int>()).Returns(7);

        observe.Record("Add(4, 5)", calc.Add(4, 5));
        observe.Record("Add(0, 0)", calc.Add(0, 0));
    }

    [Case("Arg.Is with a predicate")]
    public static void Is_with_a_predicate(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(Arg.Is<int>(x => x > 10), 1).Returns(9);

        observe.Record("Add(11, 1)", calc.Add(11, 1));
        observe.Record("Add(10, 1)", calc.Add(10, 1));
    }

    [Case("Arg.Is with a value next to Arg.Any")]
    public static void Is_with_a_value(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(Arg.Is(3), Arg.Any<int>()).Returns(4);

        observe.Record("Add(3, 8)", calc.Add(3, 8));
        observe.Record("Add(4, 8)", calc.Add(4, 8));
    }

    [Case("A matcher after an argument that holds the default value")]
    [Difference(
        "VerificationGlue.Mocks gives each matcher the argument it is written at, which a generated interceptor reads from the source. " +
        "NSubstitute cannot tell which of the two zero arguments the matcher stands for.")]
    public static void Matcher_after_a_default_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        observe.Try("Add(0, Arg.Any<int>()).Returns(5)", () => calc.Add(0, Arg.Any<int>()).Returns(5));

        observe.Record("Add(0, 9)", calc.Add(0, 9));
        observe.Record("Add(9, 0)", calc.Add(9, 0));
    }

    [Case("A matcher before an argument that holds the default value")]
    [Difference(
        "VerificationGlue.Mocks gives each matcher the argument it is written at. " +
        "NSubstitute rejects the setup, because the 0 in the second argument could also be the value a matcher returned.")]
    public static void Matcher_before_a_default_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        observe.Try("Add(Arg.Any<int>(), 0).Returns(5)", () => calc.Add(Arg.Any<int>(), 0).Returns(5));

        observe.Record("Add(9, 0)", calc.Add(9, 0));
        observe.Record("Add(9, 1)", calc.Add(9, 1));
    }

    [Case("A null argument")]
    public static void Null_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Describe(null).Returns("none");

        observe.Record("Describe(null)", calc.Describe(null));
        observe.Record("Describe(\"a\")", calc.Describe("a"));
    }

    [Case("Arg.Any matches null")]
    public static void Any_matches_null(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Describe(Arg.Any<string?>()).Returns("any");

        observe.Record("Describe(null)", calc.Describe(null));
        observe.Record("Describe(\"a\")", calc.Describe("a"));
    }

    [Case("A params argument matches the same values in a new array")]
    public static void Params_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Sum(1, 2).Returns(3);

        observe.Record("Sum(1, 2)", calc.Sum(1, 2));
        observe.Record("Sum(1, 2, 3)", calc.Sum(1, 2, 3));
    }

    [Case("An array argument that is not params matches the same values in a new array")]
    [Difference(
        "VerificationGlue.Mocks compares every array argument by its elements. " +
        "NSubstitute does that only for a params argument, and compares other arrays by reference.")]
    public static void Array_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Count(new[] { 1, 2 }).Returns(2);

        observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
    }

    // The region is outside the method, so the differences page, which shows the method body, leaves it out.
    #region mocks-array-setup-over-any
    [Case("An array setup after an Arg.Any setup, called with a new array of the same values")]
    [Difference(
        "The call returns a different value with no error. NSubstitute skips the array setup, because the new array is not the same object, and the Arg.Any setup answers. " +
        "VerificationGlue.Mocks matches the array setup by its elements. [Array arguments](nsubstitute-array-arguments.md) shows how to ask for either comparison.")]
    public static void Array_setup_over_any(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var values = new[] { 1, 2 };
        calc.Count(Arg.Any<int[]>()).Returns(1);
        calc.Count(values).Returns(2);

        observe.Record("Count(values)", calc.Count(values));
        observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
    }
    #endregion

    [Case("Received with a new array of the same values")]
    [Difference(
        "VerificationGlue.Mocks compares the array in a check by its elements, so the check passes. NSubstitute compares it by reference and throws.")]
    public static void Received_array_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Count(new[] { 1, 2 });

        observe.Try("Received().Count(new[] { 1, 2 })", () => calc.Received().Count(new[] { 1, 2 }));
    }

    [Case("A ReferenceEquals predicate matches only the same array")]
    public static void Array_by_reference(Observations observe)
    {
        #region mocks-array-by-reference
        var calc = Mock.Of<ICalculator>();
        var values = new[] { 1, 2 };
        calc.Count(Arg.Is<int[]>(candidate => ReferenceEquals(candidate, values))).Returns(2);

        observe.Record("Count(values)", calc.Count(values));
        observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
        #endregion
    }

    [Case("Arg.Is with an array value matches only the same array")]
    public static void Is_array_value(Observations observe)
    {
        #region mocks-array-arg-is-value
        var calc = Mock.Of<ICalculator>();
        var values = new[] { 1, 2 };
        calc.Count(Arg.Is(values)).Returns(2);

        observe.Record("Count(values)", calc.Count(values));
        observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
        #endregion
    }

    [Case("A SequenceEqual predicate matches a new array of the same values")]
    public static void Array_by_elements(Observations observe)
    {
        #region mocks-array-by-elements
        var calc = Mock.Of<ICalculator>();
        var values = new[] { 1, 2 };
        calc.Count(Arg.Is<int[]>(candidate => candidate.SequenceEqual(values))).Returns(2);

        observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
        observe.Record("Count(new[] { 2, 1 })", calc.Count(new[] { 2, 1 }));
        #endregion
    }

    [Case("Received with matchers")]
    public static void Received_with_matchers(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(1, 2);

        observe.Try("Received().Add(Arg.Any<int>(), 2)", () => calc.Received().Add(Arg.Any<int>(), 2));
        observe.Try("Received().Add(Arg.Is<int>(x => x > 5), 2)", () => calc.Received().Add(Arg.Is<int>(x => x > 5), 2));
        observe.Try("DidNotReceive().Add(2, Arg.Any<int>())", () => calc.DidNotReceive().Add(2, Arg.Any<int>()));
    }

    [Case("An out argument in a setup")]
    public static void Out_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.TryParse("7", out _).Returns(x =>
        {
            x[1] = 7;
            return true;
        });

        observe.Record("TryParse(\"7\", out value)", calc.TryParse("7", out var value));
        observe.Record("value", value);
        observe.Record("TryParse(\"8\", out other)", calc.TryParse("8", out var other));
        observe.Record("other", other);
    }

    [Case("A factory sets a ref argument")]
    public static void Ref_argument(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var four = 4;
        calc.Scale(ref four).Returns(x =>
        {
            x[0] = (int)x[0]! * 2;
            return 1;
        });

        var value = 4;
        observe.Record("Scale(ref 4)", calc.Scale(ref value));
        observe.Record("value", value);
        var other = 5;
        observe.Record("Scale(ref 5)", calc.Scale(ref other));
        observe.Record("other", other);
    }

    [Case("An Arg.Is predicate that throws does not match")]
    public static void Predicate_that_throws(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.Add(Arg.Any<int>(), 1).Returns(1);
        calc.Add(Arg.Is<int>(x => 10 / x > 1), 1).Returns(2);

        observe.TryValue("Add(2, 1)", () => calc.Add(2, 1));
        observe.TryValue("Add(0, 1)", () => calc.Add(0, 1));
        observe.Try("Received(1).Add(Arg.Is<int>(x => 10 / x > 1), 1)", () => calc.Received(1).Add(Arg.Is<int>(x => 10 / x > 1), 1));
    }

    [Case("Arg.AnyType checks that an ILogger<T> logged an error")]
    public static void Any_type_checks_a_logger(Observations observe)
    {
        var logger = Mock.Of<ILogger<ICalculator>>();
        logger.LogError(new InvalidOperationException("boom"), "Order {Id} failed", 7);
        logger.LogInformation("Order {Id} saved", 8);

        observe.Try(
            "Received(1).Log<Arg.AnyType>(LogLevel.Error, ...)",
            () => logger.Received(1).Log<Arg.AnyType>(
                LogLevel.Error, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<InvalidOperationException>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()));
        observe.Try(
            "Received(2).Log<Arg.AnyType>(Arg.Any<LogLevel>(), ...)",
            () => logger.Received(2).Log<Arg.AnyType>(
                Arg.Any<LogLevel>(), Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()));
        observe.Try(
            "DidNotReceive().Log<Arg.AnyType>(LogLevel.Warning, ...)",
            () => logger.DidNotReceive().Log<Arg.AnyType>(
                LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()));
        observe.Try(
            "Received().Log<Arg.AnyType>(LogLevel.Error, ..., Arg.Any<ArgumentException>(), ...)",
            () => logger.Received().Log<Arg.AnyType>(
                LogLevel.Error, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<ArgumentException>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()));
    }

    [Case("Arg.AnyType in a setup matches a generic call for each type argument")]
    public static void Any_type_in_a_setup(Observations observe)
    {
        var converter = Mock.Of<IConverter>();
        converter.Convert(Arg.Any<Arg.AnyType>()).Returns("any");
        converter.Convert(Arg.Any<int>()).Returns("int");

        observe.Record("Convert(1)", converter.Convert(1));
        observe.Record("Convert(\"a\")", converter.Convert("a"));
        observe.Record("Convert(new List<int>())", converter.Convert(new List<int>()));
        observe.Try("Received(3).Convert(Arg.Any<Arg.AnyType>())", () => converter.Received(3).Convert(Arg.Any<Arg.AnyType>()));
        observe.Try("Received(1).Convert(Arg.Any<string>())", () => converter.Received(1).Convert(Arg.Any<string>()));
    }

    [Case("Arg.Do captures the argument of each matching call")]
    public static void Do_captures_each_call(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        calc.Add(Arg.Do<int>(seen.Add), 1);

        calc.Add(4, 1);
        calc.Add(5, 2);
        calc.Add(6, 1);

        observe.Record("seen", string.Join(", ", seen));
        observe.Try("Received(3).Add(Arg.Any<int>(), 1)", () => calc.Received(3).Add(Arg.Any<int>(), 1));
        observe.Try("Received(2).Add(Arg.Any<int>(), 1)", () => calc.Received(2).Add(Arg.Any<int>(), 1));
    }

    [Case("A second Arg.Do setup of the same call")]
    public static void Do_twice(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        calc.Add(Arg.Do<int>(seen.Add), 1).Returns(3);
        calc.Add(Arg.Do<int>(seen.Add), 1).Returns(4);

        observe.Record("Add(9, 1)", calc.Add(9, 1));
        observe.Record("seen", string.Join(", ", seen));
    }

    [Case("Arg.Do with Returns")]
    public static void Do_with_returns(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var seen = new List<int>();
        calc.Add(Arg.Do<int>(seen.Add), Arg.Any<int>()).Returns(10);

        observe.Record("Add(3, 4)", calc.Add(3, 4));
        observe.Record("Add(5, 6)", calc.Add(5, 6));
        observe.Record("seen", string.Join(", ", seen));
    }

    [Case("Arg.Do reads the argument when the call is made")]
    public static void Do_at_the_moment_of_the_call(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var firsts = new List<int>();
        calc.Count(Arg.Do<int[]>(values => firsts.Add(values[0])));

        var values = new[] { 1, 2 };
        calc.Count(values);
        values[0] = 9;
        calc.Count(values);

        observe.Record("firsts", string.Join(", ", firsts));
    }

    [Case("Arg.Do in When")]
    public static void Do_in_when(Observations observe)
    {
        var notifier = Mock.Of<INotifier>();
        var seen = new List<int>();
        var callbacks = 0;
        notifier.When(n => n.Notify(Arg.Do<int>(seen.Add))).Do(_ => callbacks++);

        notifier.Notify(3);
        notifier.Notify(4);

        observe.Record("seen", string.Join(", ", seen));
        observe.Record("callbacks", callbacks);
    }

    [Case("Arg.Do in Received")]
    public static void Do_in_received(Observations observe)
    {
        var notifier = Mock.Of<INotifier>();
        var seen = new List<int>();
        notifier.Notify(3);

        observe.Try("Received().Notify(Arg.Do<int>(seen.Add))", () => notifier.Received().Notify(Arg.Do<int>(seen.Add)));
        notifier.Notify(4);

        observe.Record("seen", string.Join(", ", seen));
    }
}
