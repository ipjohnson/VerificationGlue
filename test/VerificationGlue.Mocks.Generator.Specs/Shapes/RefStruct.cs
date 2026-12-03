// case: mocks-shape-0011
// layer: shape
// origin: mocks.md, Span<T> and ReadOnlySpan<T> members travel as copies in arrays; other ref structs warn with VGM0003 and the member throws
// expect: VGM0003

using System;

namespace Shapes.RefStruct;

public delegate void SpanHandler(ReadOnlySpan<char> text);

public delegate void BufferHandler(Span<byte> buffer, in ReadOnlySpan<int> values);

public delegate void CursorHandler(Cursor cursor);

public ref struct Cursor
{
    public int Position;
}

public interface ISpans
{
    int Parse(ReadOnlySpan<char> text);
    Span<byte> Buffer(int size);
    bool TryWrite(Span<char> destination, out int written);
    ReadOnlySpan<int> Values { get; }
    Span<int> Window { get; set; }
    ReadOnlySpan<char> Name { set; }
    int this[Span<int> key] { get; set; }
    void Modifiers(scoped ReadOnlySpan<char> text, in Span<int> numbers, ref Span<int> window, out ReadOnlySpan<char> name, ref readonly ReadOnlySpan<byte> bytes);
    int Sum(params ReadOnlySpan<int> values);
    T First<T>(ReadOnlySpan<T> items);
    ReadOnlySpan<T> Repeat<T>(T item, int count);

    event SpanHandler Text;
    event BufferHandler Buffered;
}

public interface ISpansOf<T>
{
    ReadOnlySpan<T> Items { get; }
    void Fill(Span<T> destination);
}

public interface IRefStructs
{
    // VGM0003: only Span<T> and ReadOnlySpan<T> travel as arrays, so these members throw.
    int Read(Cursor cursor);
    Cursor Current { get; }
    ref Span<int> Slot();

    // The event can be added and removed. Raising it throws, because its argument is a ref struct.
    event CursorHandler Moved;
}

public class MockTargets
{
    public SpanHandler? SpanHandler;
    public BufferHandler? BufferHandler;
    public ISpansOf<int>? Closed;
}
