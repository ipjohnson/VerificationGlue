using Shapes.RefStruct;
using VerificationGlue.Mocks;

namespace Hardening.Specs.ShapeConsumers;

/// <summary>
/// RefStruct.cs: members with <c>Span&lt;T&gt;</c> and <c>ReadOnlySpan&lt;T&gt;</c> parameters, return
/// values, properties, indexers and event arguments. Each span travels as a copy in an array, and a
/// writable span gets the copy's items back after the call (SHAPE-011).
/// </summary>
[Trait("Step", "3")]
public class SpanMemberConsumerSpecs
{
    [VerifyTest]
    public void Span_members_are_set_up_called_and_checked([Mock] ISpans parameter) =>
        Paths.Each(Mock.Of<ISpans>(), parameter, mock =>
        {
            var bytes = new byte[4];
            mock.Parse("12").Returns(12);
            mock.Setup().Parse(SpanArg<char>.Is(text => text.Length > 3)).Returns(-1);
            mock.Buffer(4).Returns(bytes);
            mock.Values.Returns([1, 2]);
            mock[new[] { 5 }].Returns(50);
            mock.Sum(1, 2).Returns(3);
            mock.Setup().First<int>(SpanArg<int>.Is(items => items.Length == 2)).Returns(7);
            mock.Repeat("a", 2).Returns(["a", "a"]);
            mock.Setup().TryWrite(SpanArg<char>.Any(), Arg<int>.Any()).Returns(call =>
            {
                "ok".CopyTo(call.ArgAt<char[]>(0));
                call[1] = 2;
                return true;
            });

            Assert.Equal(12, mock.Parse("12"));
            Assert.Equal(-1, mock.Parse("long text"));
            Assert.Equal(0, mock.Parse("1"));
            mock.Buffer(4)[1] = 9;
            Assert.Equal(9, bytes[1]);
            Assert.Equal(0, mock.Buffer(1).Length);
            Assert.Equal([1, 2], mock.Values.ToArray());
            Assert.Equal(50, mock[new[] { 5 }]);
            Assert.Equal(3, mock.Sum(1, 2));
            Assert.Equal(0, mock.Sum());
            Assert.Equal(7, mock.First<int>(new[] { 1, 2 }));
            Assert.Equal(["a", "a"], mock.Repeat("a", 2).ToArray());

            Span<char> destination = stackalloc char[4];
            Assert.True(mock.TryWrite(destination, out var written));
            Assert.Equal("ok", destination[..written].ToString());

            mock.Window = new[] { 3, 4 };
            Assert.Equal([3, 4], mock.Window.ToArray());
            mock.Name = "name";

            mock.Received(1).Parse("12");
            mock.Received().Name = "name";
            Assert.True(mock.Calls().Parse(SpanArg<char>.Is("long text")) == 1);
            Assert.True(mock.Calls().Parse(SpanArg<char>.Any()) == 3);
            Assert.True(mock.Calls().Sum(new[] { 1, 2 }) == 1);
        });

    [VerifyTest]
    public void Span_arguments_with_each_modifier_are_written_back([Mock] ISpans parameter) =>
        Paths.Each(Mock.Of<ISpans>(), parameter, mock =>
        {
            mock.Setup().Modifiers(SpanArg<char>.Is("in"), SpanArg<int>.Any(), SpanArg<int>.Any(), SpanArg<char>.Any(), SpanArg<byte>.Any()).Does(call =>
            {
                call.ArgAt<int[]>(1)[0] = 9;
                call[2] = new[] { 7, 8, 9 };
                call[3] = "out".ToCharArray();
            });

            Span<int> numbers = new[] { 1, 2 };
            Span<int> window = new[] { 1 };
            ReadOnlySpan<byte> bytes = new byte[] { 1 };
            mock.Modifiers("in", in numbers, ref window, out var name, in bytes);

            Assert.Equal([9, 2], numbers.ToArray());
            Assert.Equal([7, 8, 9], window.ToArray());
            Assert.Equal("out", name.ToString());

            mock.Modifiers("other", in numbers, ref window, out name, in bytes);
            Assert.Equal([9, 2], numbers.ToArray());
            Assert.Equal([7, 8, 9], window.ToArray());
            Assert.True(name.IsEmpty);
        });

    [VerifyTest]
    public void Events_with_span_arguments_are_raised([Mock] ISpans parameter) =>
        Paths.Each(Mock.Of<ISpans>(), parameter, mock =>
        {
            var texts = new List<string>();
            var buffer = new byte[2];
            mock.Text += text => texts.Add(text.ToString());
            mock.Buffered += (Span<byte> written, in ReadOnlySpan<int> values) => written[0] = (byte)values[0];

            mock.Text += Raise.Event<SpanHandler>("hello".ToCharArray());
            mock.Buffered += Raise.Event<BufferHandler>(buffer, new[] { 5 });

            Assert.Equal(["hello"], texts);
            Assert.Equal([5, 0], buffer);
        });

    [VerifyTest]
    public void A_generic_interface_closed_over_int_writes_into_the_callers_span([Mock] ISpansOf<int> parameter) =>
        Paths.Each(Mock.Of<ISpansOf<int>>(), parameter, mock =>
        {
            mock.Items.Returns([4, 5]);
            mock.Setup().Fill(SpanArg<int>.Any()).Does(call => call.ArgAt<int[]>(0).AsSpan().Fill(3));

            Span<int> destination = stackalloc int[2];
            mock.Fill(destination);

            Assert.Equal([4, 5], mock.Items.ToArray());
            Assert.Equal([3, 3], destination.ToArray());
            // The record holds the array the setup wrote to.
            Assert.True(mock.Calls().Fill(new[] { 3, 3 }) == 1);
        });
}
