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
}
