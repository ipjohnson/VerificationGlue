using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// A failure inside a <c>[VerifyHelper]</c> method names each line that called it: from an
/// interceptor at tier 2, and from the edits of a tier 3 copy, where no interceptor reaches.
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

            public static void CopyHelper() => CheckShipped(35);

            [Verify]
            public static void CopyStatement()
            {
                CheckTotal(35);
            }

            [Verify]
            public static void CopyValue()
            {
                var total = Checked(35);
            }

            [Verify]
            public static void CopyLambda()
            {
                new List<int> { 40, 35 }.ForEach(total => CheckTotal(total));
            }

            [Verify]
            public static async Task CopyAsync()
            {
                await CheckLaterAsync(35);
            }

            [Verify]
            public static void CopyNested()
            {
                CheckOrder(35);
            }

            [Verify]
            public static void CopyCondition()
            {
                Verify(Checked(35) == 35);
            }

            [Verify]
            public static void CopyArrow() => CheckTotal(35);

            [Verify]
            public static void CopyLocalFunction()
            {
                void Run() => CheckTotal(35);
                Run();
            }

            [Verify]
            public static void CopyVerifyLambda()
            {
                Verify(() => Checked(35) == 35);
            }

            [Verify]
            public static void CopyCaught()
            {
                Throws<VerifyException>(() => CheckTotal(35));
                var after = 1;
                Verify(after == 2);
            }

            [Verify]
            public static void CopyCaughtValue()
            {
                Throws<VerifyException>(() => { var total = Checked(35); });
                var after = 1;
                Verify(after == 2);
            }

            [Verify]
            public static void CopyTryCatchValue()
            {
                try
                {
                    Verify(Checked(35) == 35);
                }
                catch (VerifyException)
                {
                }

                var after = 1;
                Verify(after == 2);
            }

            [Verify]
            public static void CopyRefArgument()
            {
                var total = 35;
                Throws<VerifyException>(() => { var bumped = Bump(ref total); });
                var after = 1;
                Verify(after == 2);
            }

            [Verify]
            public static void CopyAssignment()
            {
                int total;
                Console.WriteLine(Checked(total = 40));
                Verify(total == 41);
            }

            [Verify]
            public static void CopyLocalFunctionAssignment()
            {
                int total;
                int Get() { total = 40; return 40; }
                Console.WriteLine(Checked(Get()));
                Verify(total == 41);
            }

            [Verify]
            public static void CopyNestedLocalFunctionAssignment()
            {
                int total;
                void Set() => total = 40;
                int Get() { Set(); return 40; }
                Console.WriteLine(Checked(Get()));
                Verify(total == 41);
            }

            [Verify]
            public static void CopyCompoundAssignment()
            {
                var total = 30;
                var kept = Checked(total += 10);
                Verify(total == 41);
            }

            [Verify]
            public static void CopyIncrement()
            {
                var total = 39;
                var kept = Checked(++total);
                Verify(total == 41);
            }

            [Verify]
            public static void CopyPattern()
            {
                object boxed = 40;
                var kept = Checked(boxed is int total ? total : 0);
                total = 40;
                Verify(total == 41);
            }

            [Verify]
            public static void CopyConditional()
            {
                new HelperCases()?.CheckOwnTotal(35);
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
            private static int Bump(ref int total)
            {
                Verify(total >= 40);
                return ++total;
            }

            [VerifyHelper]
            private static void CheckBoth(int total)
            {
                Check(total == 40);
                Check(total > 50);
            }

            [Verify]
            [VerifyHelper]
            public static void CheckShipped(int total)
            {
                Verify(total == 40);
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

    private static readonly Lazy<Type> Tier2 = new(() => GeneratorHarness.Load((Path, Source)).GetType("Sample.HelperCases", throwOnError: true)!);

    private static readonly Lazy<Type> Tier3 = new(() => GeneratorHarness.Load(rewrite: true, (Path, Source)).GetType("Sample.HelperCases", throwOnError: true)!);

    private const string TotalFailed = "Verify failed: total == 40\n  expected total to equal 40";

    private const string CheckedFailed = "Verify failed: total >= 40\n  expected total to be at least 40";

    private const string InCheckTotal = "Verify(total == 40);|CheckTotal(int total)";

    private const string InChecked = "Verify(total >= 40);";

    private const string InCheckLater = "Verify(total == 40);|CheckLaterAsync(int total)";

    /// <summary>Each row gives the lines that called the helper as patterns joined by <c>#</c>, the innermost first.</summary>
    public static IEnumerable<(string Method, string Failure, string At, string Callers)> Tier2Cases =>
    [
        ("Direct", TotalFailed, InCheckTotal, "Direct() => CheckTotal(35)"),
        ("Nested", TotalFailed, InCheckTotal, "CheckTotal(total);|CheckOrder(int total)#Nested() => CheckOrder(35)"),
        ("Async", TotalFailed, InCheckLater, "Async() => CheckLaterAsync"),
        ("Lambda", TotalFailed, InCheckTotal, "Lambda() => new List<int>"),
        ("Instance", TotalFailed, "CheckOwnTotal(int total) => Verify", "Instance() => new HelperCases()"),
        ("Generic", "Verify failed: Equals(left, right)\n  expected Equals(left, right) to return true", "CheckSame<T>(T left, T right) => Verify", "Generic() => CheckSame(1, 2)"),
        ("Value", CheckedFailed, InChecked, "Value() => Verify(Checked(35) == 35)"),
        ("Internal", "Verify failed: count == 3\n  expected count to equal 3", "CheckCount(int count) => Verify", "Internal() => Checks.CheckCount(2)"),
        ("Extension", "Verify failed: other > 0\n  expected other to be greater than 0", "CheckPositive(this int value", "Extension() => 2.CheckPositive(-1)"),
        ("Conditional", TotalFailed, "CheckOwnTotal(int total) => Verify", "Conditional() => new HelperCases()?.CheckOwnTotal(35)"),
    ];

    [VerifyTest]
    [RowSource(nameof(Tier2Cases))]
    public void A_failure_in_a_helper_names_each_line_that_called_it(string method, string failure, string at, string callers)
    {
        var thrown = Throw(Tier2.Value, method);

        Assert.Equal(Expected(failure, at, callers), thrown.Message);
    }

    public static IEnumerable<(string Method, string Failure, string At, string Callers)> Tier3Cases =>
    [
        ("CopyStatement", TotalFailed, InCheckTotal, "CheckTotal(35);|CopyStatement()"),
        ("CopyValue", CheckedFailed, InChecked, "var total = Checked(35);"),
        ("CopyLambda", TotalFailed, InCheckTotal, "ForEach(total => CheckTotal(total));|CopyLambda()"),
        ("CopyAsync", TotalFailed, InCheckLater, "await CheckLaterAsync(35);"),
        ("CopyNested", TotalFailed, InCheckTotal, "CheckTotal(total);|CheckOrder(int total)#CheckOrder(35);|CopyNested()"),
        ("CopyCondition", CheckedFailed, InChecked, "Verify(Checked(35) == 35);|CopyCondition()"),
        ("CopyArrow", TotalFailed, InCheckTotal, "CopyArrow() => CheckTotal(35)"),
        ("CopyLocalFunction", TotalFailed, InCheckTotal, "void Run() => CheckTotal(35);"),
        ("CopyVerifyLambda", CheckedFailed, InChecked, "Verify(() => Checked(35) == 35);"),
        ("CopyConditional", TotalFailed, "CheckOwnTotal(int total) => Verify", "new HelperCases()?.CheckOwnTotal(35);|CopyConditional()"),
    ];

    [VerifyTest]
    [RowSource(nameof(Tier3Cases))]
    public void A_failure_in_a_helper_called_from_a_copy_names_each_line_that_called_it(string method, string failure, string at, string callers)
    {
        var thrown = Throw(Tier3.Value, method + "__Verified");

        Assert.Equal(Expected(failure, at, callers), thrown.Message);
    }

    [VerifyTest]
    public void A_tier_2_helper_call_still_names_its_line_when_rewriting_is_on()
    {
        var thrown = Throw(Tier3.Value, "Direct");

        Assert.Equal(Expected(TotalFailed, InCheckTotal, "Direct() => CheckTotal(35)"), thrown.Message);
    }

    [VerifyTest]
    public void A_helper_with_a_copy_reports_captured_values_and_the_line_that_called_it()
    {
        var thrown = Throw(Tier3.Value, "CopyHelper");

        Assert.Equal(
            $"Verify failed: total == 40\n  total → 35\n  at Tests/Helpers.cs:{LineOf("Verify(total == 40);", after: "CheckShipped(int total)")}\n" +
            $"  called from Tests/Helpers.cs:{LineOf("CopyHelper() => CheckShipped(35)")}",
            thrown.Message);
    }

    [VerifyTest]
    [Row("Caught")]
    [Row("CopyCaught__Verified")]
    [Row("CopyCaughtValue__Verified")]
    [Row("CopyTryCatchValue__Verified")]
    [Row("CopyRefArgument__Verified")]
    public void A_helper_call_that_threw_adds_no_line_to_a_later_failure(string method)
    {
        var copy = method.EndsWith("__Verified", StringComparison.Ordinal);
        var thrown = Throw(copy ? Tier3.Value : Tier2.Value, method);

        var detail = copy ? "after → 1" : "expected after to equal 2";
        Assert.Equal($"Verify failed: after == 2\n  {detail}\n  at Tests/Helpers.cs:{LineOf("Verify(after == 2);", after: method.Replace("__Verified", "") + "()")}", thrown.Message);
    }

    [VerifyTest]
    [Row("CopyAssignment__Verified")]
    [Row("CopyLocalFunctionAssignment__Verified")]
    [Row("CopyNestedLocalFunctionAssignment__Verified")]
    [Row("CopyCompoundAssignment__Verified")]
    [Row("CopyIncrement__Verified")]
    [Row("CopyPattern__Verified")]
    public void A_helper_call_that_a_lambda_cannot_hold_keeps_its_meaning_in_a_copy(string method)
    {
        var thrown = Throw(Tier3.Value, method);

        Assert.Equal($"Verify failed: total == 41\n  total → 40\n  at Tests/Helpers.cs:{LineOf("Verify(total == 41);", method.Replace("__Verified", "") + "()")}", thrown.Message);
    }

    [VerifyTest]
    public void A_check_in_a_helper_names_the_line_that_called_it_in_the_scope_message()
    {
        var thrown = Throw(Tier2.Value, "Scoped");

        var caller = $"\n  called from Tests/Helpers.cs:{LineOf("CheckBoth(35);")}";
        Assert.Equal(
            "2 checks failed\n\n" +
            $"Check failed: total == 40\n  expected total to equal 40\n  at Tests/Helpers.cs:{LineOf("Check(total == 40);")}{caller}\n\n" +
            $"Check failed: total > 50\n  expected total to be greater than 50\n  at Tests/Helpers.cs:{LineOf("Check(total > 50);")}{caller}",
            thrown.Message);
    }

    [VerifyTest]
    public void A_private_helper_is_called_through_an_unsafe_accessor()
    {
        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _);
        var redirects = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Redirects.g.cs", StringComparison.Ordinal)).ToString();

        Assert.Contains("UnsafeAccessorKind.StaticMethod, Name = \"CheckTotal\"", redirects);
        Assert.Contains("UnsafeAccessorKind.Method, Name = \"CheckOwnTotal\"", redirects);
        Assert.Contains("global::Sample.HelperCases.CheckSame<int>(p0, p1)", redirects);
        Assert.DoesNotContain("Name = \"CheckCount\"", redirects);
    }

    private static string Expected(string failure, string at, string callers)
    {
        var text = $"{failure}\n  at Tests/Helpers.cs:{Line(at)}";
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
