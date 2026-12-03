// case: mocks-behaviour-0020
// layer: behaviour
// origin: arguments-and-matchers.md, Span<T> and ReadOnlySpan<T> parameters and return values of BCL interfaces, a class and a delegate
// expect: pass

using System.Buffers;
using System.Globalization;

namespace VerificationGlue.Mocks.Specs.Behaviour;

public delegate int CountChars(ReadOnlySpan<char> text);

public class Checksum
{
    public virtual int Compute(ReadOnlySpan<byte> data)
    {
        var sum = 0;
        foreach (var item in data)
        {
            sum += item;
        }

        return sum;
    }
}

public class Spans
{
    [VerifyTest]
    public void A_setup_writes_into_the_destination_of_ISpanFormattable_and_a_predicate_matches_the_format()
    {
        var number = Mock.Of<ISpanFormattable>();
        number.Setup().TryFormat(SpanArg<char>.Any(), Arg<int>.Any(), SpanArg<char>.Is(format => format.SequenceEqual("N2")), Arg<IFormatProvider?>.Any())
            .Returns(call =>
            {
                "42.00".CopyTo(call.ArgAt<char[]>(0));
                call[1] = 5;
                return true;
            });

        Span<char> buffer = stackalloc char[16];
        var formatted = number.TryFormat(buffer, out var written, "N2", CultureInfo.InvariantCulture);
        var unmatched = number.TryFormat(buffer, out var none, "X", null);

        Assert.True(formatted);
        Assert.Equal("42.00", buffer[..written].ToString());
        Assert.False(unmatched);
        Assert.Equal(0, none);
        Assert.Equal("42.00", $"{number:N2}");
        Assert.True(number.Calls().TryFormat(SpanArg<char>.Any(), Arg<int>.Any(), SpanArg<char>.Is("N2"), Arg<IFormatProvider?>.Any()) == 2);
        Assert.True(number.Calls().TryFormat(SpanArg<char>.Any(), Arg<int>.Any(), SpanArg<char>.Any(), Arg<IFormatProvider?>.Any()) == 3);
    }

    [VerifyTest]
    public void A_ForAnyArgs_setup_answers_IUtf8SpanFormattable_and_a_check_counts_the_calls()
    {
        var utf8 = Mock.Of<IUtf8SpanFormattable>();
        utf8.TryFormat(default, out Arg.Any<int>(), default, null).ReturnsForAnyArgs(call =>
        {
            "hi"u8.CopyTo(call.ArgAt<byte[]>(0));
            call[1] = 2;
            return true;
        });

        Span<byte> buffer = stackalloc byte[8];
        Assert.True(utf8.TryFormat(buffer, out var written, "G", null));

        Assert.Equal("hi"u8.ToArray(), buffer[..written].ToArray());
        utf8.ReceivedWithAnyArgs(1).TryFormat(default, out _, default, null);
        utf8.Received(1).TryFormat(new byte[] { (byte)'h', (byte)'i', 0, 0, 0, 0, 0, 0 }, out Arg.Any<int>(), "G", null);
    }

    [VerifyTest]
    public void GetSpan_of_IBufferWriter_returns_a_span_over_the_array_the_setup_holds()
    {
        var writer = Mock.Of<IBufferWriter<byte>>();
        var buffer = new byte[8];
        writer.Setup().GetSpan(Arg<int>.Is(size => size <= buffer.Length)).Returns(buffer);

        var span = writer.GetSpan(3);
        "abc"u8.CopyTo(span);
        writer.Advance(3);

        Assert.Equal(8, span.Length);
        Assert.Equal("abc"u8.ToArray(), buffer[..3]);
        Assert.Equal(0, writer.GetSpan(100).Length);
        writer.Received(1).Advance(3);
    }

    [VerifyTest]
    public void A_span_return_value_is_set_up_in_the_NSubstitute_style_and_an_unconfigured_one_is_empty()
    {
        var writer = Mock.Of<IBufferWriter<char>>();
        var buffer = new char[4];
        writer.GetSpan(4).Returns(buffer);

        writer.GetSpan(4)[0] = 'x';

        Assert.Equal('x', buffer[0]);
        Assert.True(writer.GetSpan(5).IsEmpty);
    }

    [VerifyTest]
    public void A_predicate_that_throws_does_not_match_and_a_check_shows_the_span_items()
    {
        var count = Mock.Of<CountChars>();
        count.Setup().Invoke(SpanArg<char>.Is(text => text[3] == 'd')).Returns(4);

        Assert.Equal(0, count("abc"));
        Assert.Equal(4, count("abcd"));

        var error = Assert.Throws<ReceivedCallsException>(() => count.Received()("xyz"));
        Assert.Equal(
            """
            Expected at least one call to VerificationGlue_Mocks_Specs_Behaviour_CountChars_Mock.Invoke([x, y, z]), but received 0.
            Calls received:
              Invoke([a, b, c])
              Invoke([a, b, c, d])
            """.ReplaceLineEndings("\n"),
            error.Message);
    }

    [VerifyTest]
    public void A_class_mock_calls_the_base_member_with_the_callers_span_unless_a_setup_answers()
    {
        var checksum = Mock.Of<Checksum>();
        checksum.Setup().Compute(SpanArg<byte>.Is(data => data.Length > 3)).Returns(-1);

        Assert.Equal(6, checksum.Compute(new byte[] { 1, 2, 3 }));
        Assert.Equal(-1, checksum.Compute(new byte[4]));
        Assert.True(checksum.Calls().Compute(new byte[] { 1, 2, 3 }) == 1);
    }

    [VerifyTest]
    public void A_mock_of_two_span_interfaces_answers_each_one()
    {
        var both = Mock.Of<ISpanFormattable, IUtf8SpanFormattable>();
        ((ISpanFormattable)both).Setup().TryFormat(SpanArg<char>.Any(), Arg<int>.Any(), SpanArg<char>.Any(), Arg<IFormatProvider?>.Any()).Returns(true);
        ((IUtf8SpanFormattable)both).Setup().TryFormat(SpanArg<byte>.Any(), Arg<int>.Any(), SpanArg<char>.Any(), Arg<IFormatProvider?>.Any()).Returns(false);

        Assert.True(((ISpanFormattable)both).TryFormat(new char[1], out _, default, null));
        Assert.False(((IUtf8SpanFormattable)both).TryFormat(new byte[1], out _, default, null));
    }
}
