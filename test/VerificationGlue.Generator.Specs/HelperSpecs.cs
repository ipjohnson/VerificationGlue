using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// A failure inside a <c>[VerifyHelper]</c> method names each line that called it, from an
/// interceptor on each helper call in the user's source. A check inside a helper runs the library
/// method, which names its own file and line from caller info.
/// </summary>
public class HelperSpecs
{
    private const string Path = "/repo/Project/Tests/Helpers.cs";

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public partial class HelperCases
        {
            public static void Direct() => CheckTotal(35);

            public static void Nested() => CheckOrder(35);

            public static void Async() => CheckLaterAsync(35).GetAwaiter().GetResult();

            public static void Lambda() => new List<int> { 40, 35 }.ForEach(total => CheckTotal(total));

            public static void Instance() => new HelperCases().CheckOwnTotal(35);

            public static void Generic() => CheckSame(1, 2);

            public static void Value() => Verify(Checked(35) == 35);

            public static void Internal() => Checks.CheckCount(2);

            public static void Extension() => 2.CheckPositive(-1);

            public static void Conditional() => new HelperCases()?.CheckOwnTotal(35);

            public static void Caught()
            {
                Throws<VerifyException>(() => CheckTotal(35));
                var after = 1;
                Verify(after == 2);
            }

            public static void Scoped()
            {
                using (VerifyScope.Begin())
                {
                    CheckBoth(35);
                }
            }

            [VerifyHelper]
            private static void CheckTotal(int total)
            {
                Verify(total == 40);
            }

            [VerifyHelper]
            private static void CheckOrder(int total)
            {
                CheckTotal(total);
            }

            [VerifyHelper]
            private static async Task CheckLaterAsync(int total)
            {
                await Task.Yield();
                Verify(total == 40);
            }

            [VerifyHelper]
            private void CheckOwnTotal(int total) => Verify(total == 40);

            [VerifyHelper]
            public static void CheckSame<T>(T left, T right) => Verify(Equals(left, right));

            [VerifyHelper]
            private static int Checked(int total)
            {
                Verify(total >= 40);
                return total;
            }

            [VerifyHelper]
            private static void CheckBoth(int total)
            {
                Check(total == 40);
                Check(total > 50);
            }
        }

        internal static class Checks
        {
            [VerifyHelper]
            internal static void CheckCount(int count) => Verify(count == 3);

            [VerifyHelper]
            internal static void CheckPositive(this int value, int other) => Verify(other > 0);
        }
        """;

    private static readonly Lazy<Type> Direct = new(() => GeneratorHarness.Load((Path, Source)).GetType("Sample.HelperCases", throwOnError: true)!);

    private const string TotalFailed = "Verify failed: total == 40";

    private const string CheckedFailed = "Verify failed: total >= 40";

    private const string InCheckTotal = "Verify(total == 40);|CheckTotal(int total)";

    private const string InChecked = "Verify(total >= 40);";

    private const string InCheckLater = "Verify(total == 40);|CheckLaterAsync(int total)";

    /// <summary>Each row gives the lines that called the helper as patterns joined by <c>#</c>, the innermost first.</summary>
    public static IEnumerable<(string Method, string Failure, string At, string Callers)> DirectCases =>
    [
        ("Direct", TotalFailed, InCheckTotal, "Direct() => CheckTotal(35)"),
        ("Nested", TotalFailed, InCheckTotal, "CheckTotal(total);|CheckOrder(int total)#Nested() => CheckOrder(35)"),
        ("Async", TotalFailed, InCheckLater, "Async() => CheckLaterAsync"),
        ("Lambda", TotalFailed, InCheckTotal, "Lambda() => new List<int>"),
        ("Instance", TotalFailed, "CheckOwnTotal(int total) => Verify", "Instance() => new HelperCases()"),
        ("Generic", "Verify failed: Equals(left, right)", "CheckSame<T>(T left, T right) => Verify", "Generic() => CheckSame(1, 2)"),
        ("Value", CheckedFailed, InChecked, "Value() => Verify(Checked(35) == 35)"),
        ("Internal", "Verify failed: count == 3", "CheckCount(int count) => Verify", "Internal() => Checks.CheckCount(2)"),
        ("Extension", "Verify failed: other > 0", "CheckPositive(this int value", "Extension() => 2.CheckPositive(-1)"),
        ("Conditional", TotalFailed, "CheckOwnTotal(int total) => Verify", "Conditional() => new HelperCases()?.CheckOwnTotal(35)"),
    ];

    [VerifyTest]
    [RowSource(nameof(DirectCases))]
    public void A_failure_in_a_helper_names_each_line_that_called_it(string method, string failure, string at, string callers)
    {
        var thrown = Throw(Direct.Value, method);

        Assert.Equal(Expected(failure, at, callers), thrown.Message);
    }

    [VerifyTest]
    public void A_helper_call_that_threw_adds_no_line_to_a_later_failure()
    {
        var thrown = Throw(Direct.Value, "Caught");

        Assert.Equal($"Verify failed: after == 2\n  at Helpers.cs:{LineOf("Verify(after == 2);", after: "Caught()")}", thrown.Message);
    }

    [VerifyTest]
    public void A_check_in_a_helper_names_the_line_that_called_it_in_the_scope_message()
    {
        var thrown = Throw(Direct.Value, "Scoped");

        var caller = $"\n  called from Tests/Helpers.cs:{LineOf("CheckBoth(35);")}";
        Assert.Equal(
            "2 checks failed\n\n" +
            $"Check failed: total == 40\n  at Helpers.cs:{LineOf("Check(total == 40);")}{caller}\n\n" +
            $"Check failed: total > 50\n  at Helpers.cs:{LineOf("Check(total > 50);")}{caller}",
            thrown.Message);
    }

    [VerifyTest]
    public void A_private_helper_is_called_through_an_unsafe_accessor()
    {
        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _);
        var interceptors = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Helpers.g.cs", StringComparison.Ordinal)).ToString();

        Assert.Contains("UnsafeAccessorKind.StaticMethod, Name = \"CheckTotal\"", interceptors);
        Assert.Contains("UnsafeAccessorKind.Method, Name = \"CheckOwnTotal\"", interceptors);
        Assert.Contains("global::Sample.HelperCases.CheckSame<int>(p0, p1)", interceptors);
        Assert.DoesNotContain("Name = \"CheckCount\"", interceptors);
    }

    private static string Expected(string failure, string at, string callers)
    {
        var text = $"{failure}\n  at Helpers.cs:{Line(at)}";
        foreach (var caller in callers.Split('#'))
        {
            text += $"\n  called from Tests/Helpers.cs:{Line(caller)}";
        }

        return text;
    }

    /// <summary>The line of a pattern such as <c>text|after</c>, which names the text after the first line that has <c>after</c>.</summary>
    private static int Line(string pattern) =>
        pattern.Split('|') is [var text, var after] ? LineOf(text, after) : LineOf(pattern);

    private static VerifyException Throw(Type cases, string method)
    {
        var target = cases.GetMethod(method)!;
        var thrown = Assert.Throws<TargetInvocationException>(() =>
        {
            if (target.Invoke(null, []) is Task task)
            {
                try
                {
                    task.GetAwaiter().GetResult();
                }
                catch (Exception exception)
                {
                    throw new TargetInvocationException(exception);
                }
            }
        });
        return Assert.IsType<VerifyException>(thrown.InnerException);
    }

    /// <summary>The line of the first match of <paramref name="text"/>, which may span lines, after the first line that has <paramref name="after"/>.</summary>
    private static int LineOf(string text, string? after = null)
    {
        var start = after is null ? 0 : Source.IndexOf(after, StringComparison.Ordinal);
        var index = Source.IndexOf(text, start, StringComparison.Ordinal);
        Assert.True(index >= 0, $"The source has no '{text}'.");
        return Source[..index].Count(character => character == '\n') + 1;
    }
}
