using System.Runtime.CompilerServices;
using VerificationGlue;
using VerificationGlue.Fluent;

// Each call of the first set of fluent checks fails once here. Its failure must name this file and the
// line of the call, and hold both values, with no generator and no stack trace.
internal static class FluentChecks
{
    private static int _wrong;

    public static async Task<int> RunAsync()
    {
        var total = 27m;
        var line = Next();
        var failure = Fails(() => total.Should().Be(30, "a refund restores the total"), line);
        var expected = $"check     total.Should().Be(30)\nat        FluentChecks.cs:{line}\nactual    total = 27\nexpected  30\nbecause   a refund restores the total\ndetail    3 less than expected";
        if (failure?.Message != expected)
        {
            Report($"Expected:\n{expected}\nFound:\n{failure?.Message}\n");
        }

        Point point = new(1, 2);
        Point? none = null;
        object shape = new List<int>();
        Expect(() => point.Should().Be(new Point(1, 3)), "Point { X = 1, Y = 2 }", "Point { X = 1, Y = 3 }");
        Expect(() => point.Should().NotBe(new Point(1, 2)), "Point { X = 1, Y = 2 }", "not Point { X = 1, Y = 2 }");
        Expect(() => point.Should().BeNull(), "Point { X = 1, Y = 2 }", "null");
        Expect(() => none.Should().NotBeNull(), "null", "not null");
        Expect(() => point.Should().BeSameAs(new Point(1, 2)), "Point { X = 1, Y = 2 }", "the same instance as Point { X = 1, Y = 2 }");
        Expect(() => point.Should().NotBeSameAs(point), "Point { X = 1, Y = 2 }", "another instance than Point { X = 1, Y = 2 }");
        Expect(() => shape.Should().BeOfType<Dictionary<string, int>>(), "List<Int32>", "Dictionary<String, Int32>");
        Expect(() => shape.Should().BeAssignableTo<IDisposable>(), "List<Int32>", "IDisposable");

        var ready = false;
        bool? done = null;
        Expect(() => ready.Should().BeTrue(), "false", "true");
        Expect(() => done.Should().BeFalse(), "null", "false");
        Expect(() => ready.Should().Be(true), "false", "true");

        var count = 3;
        Expect(() => count.Should().Be(5), "3", "5", "2 less than expected");
        Expect(() => count.Should().NotBe(3), "3", "not 3");
        Expect(() => count.Should().BeGreaterThan(3), "3", "greater than 3");
        Expect(() => count.Should().BeGreaterThanOrEqualTo(4), "3", "greater than or equal to 4");
        Expect(() => count.Should().BeLessThan(3), "3", "less than 3");
        Expect(() => count.Should().BeLessThanOrEqualTo(2), "3", "less than or equal to 2");
        Expect(() => count.Should().BeInRange(4, 9), "3", "between 4 and 9");
        Expect(() => count.Should().BeNegative(), "3", "less than 0");
        var debt = -2L;
        Expect(() => debt.Should().BePositive(), "-2", "greater than 0");
        short small = 1;
        byte size = 1;
        sbyte step = 1;
        ushort port = 1;
        uint id = 1;
        ulong big = 1;
        float ratio = 0.5f;
        var price = 29.5d;
        Expect(() => small.Should().Be(2), "1", "2", "1 less than expected");
        Expect(() => size.Should().Be(2), "1", "2", "1 less than expected");
        Expect(() => step.Should().Be(2), "1", "2", "1 less than expected");
        Expect(() => port.Should().Be(2), "1", "2", "1 less than expected");
        Expect(() => id.Should().Be(2), "1", "2", "1 less than expected");
        Expect(() => big.Should().Be(2), "1", "2", "1 less than expected");
        Expect(() => ratio.Should().BeApproximately(1f, 0.25f), "0.5", "1 within 0.25", "differs by 0.5");
        Expect(() => price.Should().BeApproximately(30d, 0.01d), "29.5", "30 within 0.01", "differs by 0.5");
        Expect(() => total.Should().BeApproximately(30m, 0.01m), "27", "30 within 0.01", "differs by 3");
        int? missing = null;
        int? three = 3;
        Expect(() => missing.Should().HaveValue(), "null", "a value");
        Expect(() => three.Should().NotHaveValue(), "3", "null");
        Expect(() => missing.Should().BeGreaterThan(0), "null", "greater than 0");

        var name = "order-7";
        string? nothing = null;
        Expect(() => name.Should().Be("order-8"), "\"order-7\"", "\"order-8\"", "first difference at index 6: '7' in actual, '8' in expected");
        Expect(() => name.Should().NotBe("order-7"), "\"order-7\"", "not \"order-7\"");
        Expect(() => name.Should().BeNull(), "\"order-7\"", "null");
        Expect(() => nothing.Should().NotBeNull(), "null", "not null");
        Expect(() => name.Should().BeEmpty(), "\"order-7\"", "\"\"");
        Expect(() => nothing.Should().NotBeEmpty(), "null", "not empty");
        Expect(() => name.Should().BeNullOrEmpty(), "\"order-7\"", "null or empty");
        Expect(() => nothing.Should().NotBeNullOrEmpty(), "null", "not null or empty");
        Expect(() => name.Should().BeNullOrWhiteSpace(), "\"order-7\"", "null or white space");
        Expect(() => nothing.Should().NotBeNullOrWhiteSpace(), "null", "not null or white space");
        Expect(() => name.Should().StartWith("item"), "\"order-7\"", "starts with \"item\"");
        Expect(() => name.Should().EndWith("-8"), "\"order-7\"", "ends with \"-8\"");
        Expect(() => name.Should().Contain("x"), "\"order-7\"", "contains \"x\"");
        Expect(() => name.Should().NotContain("-"), "\"order-7\"", "does not contain \"-\"", "found at index 5");
        Expect(() => name.Should().HaveLength(5), "\"order-7\"", "length 5", "length 7");

        int[] lines = [10, 20];
        List<int>? noLines = null;
        IEnumerable<int> lazy = lines.Select(item => item);
        Expect(() => lines.Should().HaveCount(3), "[10, 20]", "count 3", "count 2");
        Expect(() => lines.Should().BeEmpty(), "[10, 20]", "empty", "count 2");
        Expect(() => Array.Empty<int>().Should().NotBeEmpty(), "[]", "not empty");
        Expect(() => lines.Should().Contain(30), "[10, 20]", "contains 30");
        Expect(() => lines.Should().NotContain(20), "[10, 20]", "does not contain 20", "found at index 1");
        Expect(() => lazy.Should().ContainSingle(), "[10, 20]", "one item", "count 2");
        Expect(() => lines.Should().Equal([10, 30]), "[10, 20]", "[10, 30]", "first difference at index 1: 20 in actual, 30 in expected");
        Expect(() => lines.Should().BeNull(), "[10, 20]", "null");
        Expect(() => noLines.Should().NotBeNull(), "null", "not null");

        var prices = new Dictionary<string, int> { ["b"] = 2 };
        Expect(() => prices.Should().ContainKey("a"), "[\"b\"]", "contains key \"a\"");
        Expect(() => prices.Should().NotContainKey("b"), "[\"b\"]", "does not contain key \"b\"");
        Expect(() => prices.Should().HaveCount(2), "[\"b\": 2]", "count 2", "count 1");

        Action refund = () => throw new FormatException("bad digit");
        Action quiet = () => { };
        Action wrapped = () => throw new InvalidOperationException("outer", new FormatException("inner"));
        Expect(() => refund.Should().Throw<ArgumentException>(), "FormatException: bad digit", "ArgumentException");
        Expect(() => quiet.Should().ThrowExactly<ArgumentException>(), "nothing thrown", "exactly ArgumentException");
        Expect(() => refund.Should().NotThrow(), "FormatException: bad digit", "nothing thrown");
        Expect(() => refund.Should().Throw<FormatException>().WithMessage("good*"), "\"bad digit\"", "\"good*\"");
        Expect(() => wrapped.Should().Throw<InvalidOperationException>().WithInnerException<ArgumentException>(), "FormatException: inner", "ArgumentException");
        if (refund.Should().Throw<FormatException>().Which.Message != "bad digit")
        {
            Report("Which did not give the exception that was thrown.");
        }

        Func<Task> later = async () =>
        {
            await Task.Yield();
            throw new FormatException("bad digit");
        };
        Func<Task> fine = () => Task.CompletedTask;
        await ExpectAsync(() => later.Should().ThrowAsync<ArgumentException>(), "FormatException: bad digit", "ArgumentException");
        await ExpectAsync(() => fine.Should().ThrowExactlyAsync<ArgumentException>(), "nothing thrown", "exactly ArgumentException");
        await ExpectAsync(() => later.Should().NotThrowAsync(), "FormatException: bad digit", "nothing thrown");
        await ExpectAsync(() => later.Should().ThrowAsync<FormatException>().WithMessage("good*"), "\"bad digit\"", "\"good*\"");

        Console.WriteLine(_wrong == 0 ? "Every fluent check gave both values, its file and its line." : $"{_wrong} fluent checks were wrong.");
        return _wrong;
    }

    private static int Next([CallerLineNumber] int line = 0) => line + 1;

    private static void Expect(Action check, string actual, string expected, string? detail = null, [CallerLineNumber] int line = 0) =>
        Compare(Fails(check, line), actual, expected, detail, line);

    private static async Task ExpectAsync(Func<Task> check, string actual, string expected, string? detail = null, [CallerLineNumber] int line = 0)
    {
        VerifyException? failure = null;
        try
        {
            await check();
        }
        catch (VerifyException thrown)
        {
            failure = thrown;
        }

        Compare(failure, actual, expected, detail, line);
    }

    private static VerifyException? Fails(Action check, int line)
    {
        try
        {
            check();
        }
        catch (VerifyException failure)
        {
            return failure;
        }

        Report($"The check on line {line} passed.");
        return null;
    }

    private static void Compare(VerifyException? failure, string actual, string expected, string? detail, int line)
    {
        if (failure?.Check is not { } check)
        {
            Report($"The check on line {line} gave no failed check.");
            return;
        }

        var found = $"{check.File?.EndsWith("FluentChecks.cs", StringComparison.Ordinal)} {check.Line} {check.Actual} | {check.Expected} | {string.Join("; ", check.Detail)}";
        var wanted = $"True {line} {actual} | {expected} | {detail}";
        if (found != wanted || !failure.Message.Contains($"\nat        FluentChecks.cs:{line}\n", StringComparison.Ordinal))
        {
            Report($"Line {line}:\nExpected: {wanted}\nFound:    {found}\n{failure.Message}\n");
        }
    }

    private static void Report(string text)
    {
        Console.Error.WriteLine(text);
        _wrong++;
    }

    private sealed record Point(int X, int Y);
}
