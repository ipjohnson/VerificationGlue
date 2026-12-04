using System.Runtime.CompilerServices;
using VerificationGlue;
using static VerificationGlue.VerifySyntax;

// The project removes the VerificationGlue generator, so no interceptor replaces these calls and no
// message has a line for the shape of its condition. Each message still ends with the file and line,
// which the compiler passes to the call.
var wrong = 0;

void Expect(VerifyException failure, string expected, int line)
{
    var text = expected + $"\n  at Program.cs:{line}";
    if (failure.Message != text)
    {
        Console.Error.WriteLine($"Expected:\n{text}\nFound:\n{failure.Message}\n");
        wrong++;
    }
}

static int Next([CallerLineNumber] int line = 0) => line + 1;

var total = 40;
var line = Next();
var failure = Throws<VerifyException>(() => Verify(total == 30));
Console.WriteLine(failure.Message);
Expect(failure, "Verify failed: total == 30", line);

line = Next();
failure = Throws<VerifyException>(() => Verify(total == 30, $"total is {total}"));
Expect(failure, "Verify failed: total == 30\n  total is 40", line);

var scope = VerifyScope.Begin();
line = Next();
Check(total == 30, "the first check");
failure = Throws<VerifyException>(scope.Dispose);
Expect(failure, "1 check failed\n\nCheck failed: total == 30\n  the first check", line);

line = Next();
failure = Throws<VerifyException>(() => Throws<InvalidOperationException>(() => throw new FormatException("bad digit")));
Expect(failure, "Throws failed: () => throw new FormatException(\"bad digit\")\n  expected InvalidOperationException\n  it threw System.FormatException: bad digit", line);

line = Next();
failure = await ThrowsAsync<VerifyException>(() => ThrowsAsync<TimeoutException>(() => Task.CompletedTask));
Expect(failure, "ThrowsAsync failed: () => Task.CompletedTask\n  expected TimeoutException\n  no exception was thrown", line);

line = Next();
failure = Throws<VerifyException>(() => ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("name")));
Expect(failure, "ThrowsExactly failed: () => throw new ArgumentNullException(\"name\")\n  expected exactly ArgumentException, but ArgumentNullException was thrown", line);

line = Next();
failure = await ThrowsAsync<VerifyException>(() => ThrowsExactlyAsync<ArgumentException>(() => Task.FromException(new ArgumentNullException("name"))));
Expect(failure, "ThrowsExactlyAsync failed: () => Task.FromException(new ArgumentNullException(\"name\"))\n  expected exactly ArgumentException, but ArgumentNullException was thrown", line);

List<string> names = ["Ann", "Bo"];
line = Next();
failure = Throws<VerifyException>(() => Single(names));
Expect(failure, "Single failed: names\n  expected one item, but found 2: [\"Ann\", \"Bo\"]", line);

line = Next();
failure = Throws<VerifyException>(() => Single(names, n => n.Length > 5));
Expect(failure, "Single failed: names, n => n.Length > 5\n  expected one match, but found 0", line);

object shape = new List<int>();
line = Next();
failure = Throws<VerifyException>(() => Is<Dictionary<string, int>>(shape));
Expect(failure, "Is failed: shape\n  expected Dictionary<String, Int32>, but it was List<Int32>", line);

object error = new ArgumentNullException("name");
line = Next();
failure = Throws<VerifyException>(() => IsExactly<ArgumentException>(error));
Expect(failure, "IsExactly failed: error\n  expected exactly ArgumentException, but it was ArgumentNullException", line);

string? label = null;
line = Next();
failure = Throws<VerifyException>(() => NotNull(label));
Expect(failure, "NotNull failed: label", line);

int? count = null;
line = Next();
failure = Throws<VerifyException>(() => NotNull(count));
Expect(failure, "NotNull failed: count", line);

var actual = new Point(1, 2);
line = Next();
failure = Throws<VerifyException>(() => VerifyEquivalent(actual, new Point(1, 3)));
Expect(failure, "VerifyEquivalent failed: actual is not equivalent to new Point(1, 3)\n  expected Point { X = 1, Y = 3 }, found Point { X = 1, Y = 2 }\n  compared with Equals, because the VerificationGlue generator did not run", line);

scope = VerifyScope.Begin();
line = Next();
CheckEquivalent(actual, new Point(1, 3));
failure = Throws<VerifyException>(scope.Dispose);
Expect(failure, "1 check failed\n\nCheckEquivalent failed: actual is not equivalent to new Point(1, 3)\n  expected Point { X = 1, Y = 3 }, found Point { X = 1, Y = 2 }\n  compared with Equals, because the VerificationGlue generator did not run", line);

line = Next();
failure = Throws<VerifyException>(() => Fail("no order has id 7"));
Expect(failure, "Fail: no order has id 7", line);

Console.WriteLine(wrong == 0 ? "Every message names its file and line." : $"{wrong} messages were wrong.");
return wrong == 0 ? 0 : 1;

internal sealed record Point(int X, int Y);
