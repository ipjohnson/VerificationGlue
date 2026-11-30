using System.Globalization;

namespace MockSpanSpike;

// Question: can a generated mock support members with Span<T> and ReadOnlySpan<T> parameters?
// A ref struct cannot go into the object?[] that MockAdapter.Call takes, so VGM0003 makes such a member throw today.
//
// SpanFormattableMock and ChecksumMock are written by hand in a shape a generator could emit:
// each member matches its arguments itself, with one typed setup list and one typed handler delegate.

public interface IChecksum
{
    int Compute(ReadOnlySpan<byte> data); // a ref struct parameter

    ReadOnlySpan<byte> Header { get; } // a ref struct return value
}

internal static class Program
{
    private static int Main()
    {
        var failures = 0;

        // 1. What the language allows.
        Func<ReadOnlySpan<char>, bool> startsWithN = static format => format.StartsWith("N");
        failures += Check("a Func over a span compiles and runs", startsWithN("N2"));
        failures += Check("a generic method can take a ref struct type argument", AnyRefStruct<ReadOnlySpan<char>>().IsEmpty);

        // 2. ISpanFormattable.TryFormat from the BCL: a writable span, an out parameter and a read-only span.
        var number = new SpanFormattableMock();
        number.Setup.TryFormat(SpanArg<char>.Any(), SpanArg<char>.Is(static format => format.SequenceEqual("N2")), Arg<IFormatProvider?>.Any())
            .Does(static (Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) =>
            {
                "42.00".CopyTo(destination);
                charsWritten = 5;
                return true;
            });

        ISpanFormattable formattable = number;
        Span<char> buffer = stackalloc char[16];
        bool formatted = formattable.TryFormat(buffer, out int written, "N2", CultureInfo.InvariantCulture);
        failures += Check("the handler wrote into the caller's stack buffer", formatted && buffer[..written].SequenceEqual("42.00"));

        bool unmatched = formattable.TryFormat(buffer, out int none, "X", null);
        failures += Check("a call that no setup matches gets the auto-value", !unmatched && none == 0);

        failures += Check("string interpolation reaches the mock through the span member", $"{number:N2}" == "42.00");

        failures += Check("each call is recorded with a copy of its read-only span",
            number.Calls.TryFormat("N2".ToCharArray(), Arg<IFormatProvider?>.Any()) == 2
            && number.Calls.TryFormat("X".ToCharArray(), Arg<IFormatProvider?>.Any()) == 1
            && number.Calls.TryFormat(SpanArg<char>.Any(), Arg<IFormatProvider?>.Any()) == 3);

        // 3. A read-only span matched by content or by predicate, and a span return value.
        var checksum = new ChecksumMock();
        checksum.Setup.Compute(new byte[] { 1, 2, 3 }).Returns(6);
        checksum.Setup.Compute(SpanArg<byte>.Is(static data => data.Length > 100)).Returns(-1);
        checksum.Setup.Header.Returns([0xCA, 0xFE]);

        IChecksum sut = checksum;
        failures += Check("an exact span match compares the content", sut.Compute([1, 2, 3]) == 6 && sut.Compute([1, 2, 4]) == 0);
        failures += Check("a predicate sees the live span", sut.Compute(new byte[200]) == -1);
        failures += Check("a span return value comes from an array the setup holds", sut.Header.SequenceEqual(new byte[] { 0xCA, 0xFE }));
        failures += Check("the calls can be counted by content", checksum.Calls.Compute(new byte[] { 1, 2, 3 }) == 1 && checksum.Calls.Compute(SpanArg<byte>.Any()) == 3);

        Console.WriteLine(failures == 0 ? "All checks passed." : $"{failures} checks failed.");
        return failures;
    }

    // Arg.Any<T>() returns ref T today, which needs a place to store a T. A ref struct needs a method that returns it by value.
    private static T AnyRefStruct<T>()
        where T : allows ref struct => default!;

    private static int Check(string what, bool passed)
    {
        Console.WriteLine($"{(passed ? "ok  " : "FAIL")} {what}");
        return passed ? 0 : 1;
    }
}

/// <summary>A matcher for a span parameter. It holds a predicate or a copy of the expected items, never a span.</summary>
public readonly struct SpanArg<T>
    where T : IEquatable<T>
{
    private readonly Func<ReadOnlySpan<T>, bool>? _predicate;
    private readonly T[]? _expected;

    private SpanArg(Func<ReadOnlySpan<T>, bool>? predicate, T[]? expected)
    {
        _predicate = predicate;
        _expected = expected;
    }

    public static SpanArg<T> Any() => default;

    public static SpanArg<T> Is(Func<ReadOnlySpan<T>, bool> predicate) => new(predicate, null);

    public static implicit operator SpanArg<T>(T[] expected) => new(null, expected);

    public bool Matches(ReadOnlySpan<T> value) =>
        _predicate is not null ? _predicate(value) : _expected is null || value.SequenceEqual(_expected);
}

public readonly struct Arg<T>
{
    private readonly Func<T, bool>? _predicate;

    private Arg(Func<T, bool> predicate) => _predicate = predicate;

    public static Arg<T> Any() => default;

    public static Arg<T> Is(Func<T, bool> predicate) => new(predicate);

    public bool Matches(T value) => _predicate is null || _predicate(value);
}

// One delegate per member with a ref struct parameter, because Func and Action have no out parameters.
public delegate bool TryFormatHandler(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider);

public sealed class SpanFormattableMock : ISpanFormattable
{
    private readonly List<TryFormatSetup> _setups = [];
    private readonly List<(int DestinationLength, char[] Format, IFormatProvider? Provider)> _calls = [];

    public SetupSurface Setup => new(this);

    public CallsSurface Calls => new(this);

    bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        // A writable span is a buffer for output, so the record keeps its length. A read-only span is input, so the record keeps a copy.
        _calls.Add((destination.Length, format.ToArray(), provider));
        for (int i = _setups.Count - 1; i >= 0; i--)
        {
            TryFormatSetup setup = _setups[i];
            if (setup.Destination.Matches(destination) && setup.Format.Matches(format) && setup.Provider.Matches(provider))
            {
                if (setup.Handler is { } handler)
                {
                    return handler(destination, out charsWritten, format, provider);
                }

                charsWritten = 0;
                return setup.Result;
            }
        }

        charsWritten = 0;
        return false;
    }

    string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => string.Empty;

    public sealed class TryFormatSetup(SpanArg<char> destination, SpanArg<char> format, Arg<IFormatProvider?> provider)
    {
        public SpanArg<char> Destination { get; } = destination;

        public SpanArg<char> Format { get; } = format;

        public Arg<IFormatProvider?> Provider { get; } = provider;

        public TryFormatHandler? Handler { get; private set; }

        public bool Result { get; private set; }

        public void Does(TryFormatHandler handler) => Handler = handler;

        public void Returns(bool result) => Result = result;
    }

    public readonly struct SetupSurface(SpanFormattableMock mock)
    {
        public TryFormatSetup TryFormat(SpanArg<char> destination, SpanArg<char> format, Arg<IFormatProvider?> provider)
        {
            var setup = new TryFormatSetup(destination, format, provider);
            mock._setups.Add(setup);
            return setup;
        }
    }

    public readonly struct CallsSurface(SpanFormattableMock mock)
    {
        public int TryFormat(SpanArg<char> format, Arg<IFormatProvider?> provider)
        {
            var count = 0;
            foreach (var call in mock._calls)
            {
                if (format.Matches(call.Format) && provider.Matches(call.Provider))
                {
                    count++;
                }
            }

            return count;
        }
    }
}

public sealed class ChecksumMock : IChecksum
{
    private readonly List<ComputeSetup> _setups = [];
    private readonly List<byte[]> _calls = [];
    private byte[] _header = [];

    public SetupSurface Setup => new(this);

    public CallsSurface Calls => new(this);

    int IChecksum.Compute(ReadOnlySpan<byte> data)
    {
        _calls.Add(data.ToArray());
        for (int i = _setups.Count - 1; i >= 0; i--)
        {
            if (_setups[i].Data.Matches(data))
            {
                return _setups[i].Result;
            }
        }

        return 0;
    }

    ReadOnlySpan<byte> IChecksum.Header => _header;

    public sealed class ComputeSetup(SpanArg<byte> data)
    {
        public SpanArg<byte> Data { get; } = data;

        public int Result { get; private set; }

        public void Returns(int result) => Result = result;
    }

    public readonly struct HeaderSetup(ChecksumMock mock)
    {
        public void Returns(byte[] header) => mock._header = header;
    }

    public readonly struct SetupSurface(ChecksumMock mock)
    {
        public HeaderSetup Header => new(mock);

        public ComputeSetup Compute(SpanArg<byte> data)
        {
            var setup = new ComputeSetup(data);
            mock._setups.Add(setup);
            return setup;
        }
    }

    public readonly struct CallsSurface(ChecksumMock mock)
    {
        public int Compute(SpanArg<byte> data)
        {
            var count = 0;
            foreach (byte[] call in mock._calls)
            {
                if (data.Matches(call))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
