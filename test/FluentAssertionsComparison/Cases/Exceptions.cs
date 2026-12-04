namespace FluentAssertionsComparison.Cases;

[Area("Exceptions", 9)]
public static class Exceptions
{
    [Case("Throw passes for the type and a derived type")]
    public static void Throw(Observations observe)
    {
        Action refund = () => throw new ArgumentOutOfRangeException("line", "Line 9 is not on the order.");

        observe.Check("refund.Should().Throw<ArgumentOutOfRangeException>()", () => refund.Should().Throw<ArgumentOutOfRangeException>());
        observe.Check("refund.Should().Throw<ArgumentException>()", () => refund.Should().Throw<ArgumentException>());
        observe.Check("refund.Should().Throw<InvalidOperationException>()", () => refund.Should().Throw<InvalidOperationException>());
    }

    [Case("ThrowExactly passes for the type only")]
    public static void ThrowExactly(Observations observe)
    {
        Action refund = () => throw new ArgumentOutOfRangeException("line", "Line 9 is not on the order.");

        observe.Check("refund.Should().ThrowExactly<ArgumentOutOfRangeException>()", () => refund.Should().ThrowExactly<ArgumentOutOfRangeException>());
        observe.Check("refund.Should().ThrowExactly<ArgumentException>()", () => refund.Should().ThrowExactly<ArgumentException>());
    }

    [Case("NotThrow")]
    public static void NotThrow(Observations observe)
    {
        Action quiet = () => { };
        Action refund = () => throw new InvalidOperationException("Order 7 has no line 9.");

        observe.Check("quiet.Should().NotThrow()", () => quiet.Should().NotThrow());
        observe.Check("refund.Should().NotThrow()", () => refund.Should().NotThrow());
        observe.Check("quiet.Should().Throw<Exception>()", () => quiet.Should().Throw<Exception>());
    }

    [Case("Which and And are the exception")]
    public static void Which_is_the_exception(Observations observe)
    {
        Action refund = () => throw new InvalidOperationException("Order 7 has no line 9.");

        observe.Value("refund.Should().Throw<InvalidOperationException>().Which.Message", () => refund.Should().Throw<InvalidOperationException>().Which.Message);
        observe.Value("refund.Should().Throw<Exception>().And", () => refund.Should().Throw<Exception>().And);
    }

    [Case("WithMessage matches a pattern")]
    public static void WithMessage(Observations observe)
    {
        Action refund = () => throw new InvalidOperationException("Order 7 has no line 9.");

        observe.Check("WithMessage(\"Order 7 has no line 9.\")", () => refund.Should().Throw<InvalidOperationException>().WithMessage("Order 7 has no line 9."));
        observe.Check("WithMessage(\"*line 9*\")", () => refund.Should().Throw<InvalidOperationException>().WithMessage("*line 9*"));
        observe.Check("WithMessage(\"Order ? has*\")", () => refund.Should().Throw<InvalidOperationException>().WithMessage("Order ? has*"));
        observe.Check("WithMessage(\"*line 8*\")", () => refund.Should().Throw<InvalidOperationException>().WithMessage("*line 8*"));
        observe.Check("WithMessage(\"Order 7\")", () => refund.Should().Throw<InvalidOperationException>().WithMessage("Order 7"));
    }

    [Case("WithMessage with another case")]
    [Difference(
        "VerificationGlue.Fluent matches the message ordinally, as every string check does, so a pattern must match the case of the message. " +
        "FluentAssertions ignores case in `WithMessage`.")]
    public static void WithMessage_case(Observations observe)
    {
        Action refund = () => throw new InvalidOperationException("Order 7 has no line 9.");

        observe.Check("WithMessage(\"order 7 has no line 9.\")", () => refund.Should().Throw<InvalidOperationException>().WithMessage("order 7 has no line 9."));
    }

    [Case("WithMessage with other line endings")]
    public static void WithMessage_line_endings(Observations observe)
    {
        Action refund = () => throw new InvalidOperationException("Order 7\r\nhas no line 9.");

        observe.Check("WithMessage(\"Order 7\\nhas no line 9.\")", () => refund.Should().Throw<InvalidOperationException>().WithMessage("Order 7\nhas no line 9."));
    }

    [Case("WithMessage with a null pattern")]
    public static void WithMessage_null(Observations observe)
    {
        Action refund = () => throw new InvalidOperationException("Order 7 has no line 9.");

        observe.Check("WithMessage(null!)", () => refund.Should().Throw<InvalidOperationException>().WithMessage(null!));
    }

    [Case("WithInnerException")]
    public static void WithInnerException(Observations observe)
    {
        Action wrapped = () => throw new InvalidOperationException("outer", new FormatException("inner"));
        Action bare = () => throw new InvalidOperationException("outer");

        observe.Check("wrapped WithInnerException<FormatException>()", () => wrapped.Should().Throw<InvalidOperationException>().WithInnerException<FormatException>());
        observe.Check("wrapped WithInnerException<SystemException>()", () => wrapped.Should().Throw<InvalidOperationException>().WithInnerException<SystemException>());
        observe.Check("wrapped WithInnerException<ArgumentException>()", () => wrapped.Should().Throw<InvalidOperationException>().WithInnerException<ArgumentException>());
        observe.Check("bare WithInnerException<FormatException>()", () => bare.Should().Throw<InvalidOperationException>().WithInnerException<FormatException>());
        observe.Value("wrapped WithInnerException<FormatException>().Which.Message", () => wrapped.Should().Throw<InvalidOperationException>().WithInnerException<FormatException>().Which.Message);
    }

    [Case("Throw with an AggregateException")]
    [Difference(
        "VerificationGlue.Fluent checks the exception the action threw. FluentAssertions also passes when the type is inside an `AggregateException`. " +
        "Write `Throw<AggregateException>().WithInnerException<FormatException>()` to check the exception inside.")]
    public static void Aggregate(Observations observe)
    {
        Action aggregate = () => throw new AggregateException(new FormatException("bad digit"));

        observe.Check("aggregate.Should().Throw<AggregateException>()", () => aggregate.Should().Throw<AggregateException>());
        observe.Check("aggregate.Should().Throw<FormatException>()", () => aggregate.Should().Throw<FormatException>());
    }

    [Case("Throw on a null action")]
    public static void Null_action(Observations observe)
    {
        Action none = null!;

        observe.Check("none.Should().Throw<Exception>()", () => none.Should().Throw<Exception>());
    }
}
