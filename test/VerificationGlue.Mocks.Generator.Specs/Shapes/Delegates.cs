// case: mocks-shape-0021
// layer: shape
// origin: guide, Mock a delegate: BCL and declared delegates, with by-ref, params, async and interface returns
// expect: VGM0003

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Shapes.Delegates;

public interface IService
{
    int Value();
}

public delegate string Formatter(int value);

public delegate bool TryRead(string text, ref int position, out int value, in DateTime at);

public delegate int Sum(params int[] values);

public delegate ref int Slot(int index);

public delegate Task<int> LoadAsync(string key);

public delegate IService? Resolve();

public delegate IReadOnlyList<string> Names();

public delegate TOut Convert<in TIn, out TOut>(TIn value);

public delegate void SpanHandler(ReadOnlySpan<char> text);

// The parameter names Invoke reserves for its locals.
public delegate int Collides(int __args, int __result);

public class MockTargets
{
    public Func<int, string>? Format;
    public Action<string>? Log;
    public Action? Tick;
    public Func<string?, int?>? Nullable;
    public Formatter? Formatter;
    public TryRead? TryRead;
    public Sum? Sum;
    public Slot? Slot;
    public LoadAsync? LoadAsync;
    public Resolve? Resolve;
    public Names? Names;
    public Convert<int, string>? Convert;
    public Collides? Collides;
    public EventHandler<int>? Changed;

    // VGM0003: the ref struct cannot be boxed into the argument array, so Invoke throws.
    public SpanHandler? SpanHandler;
}
