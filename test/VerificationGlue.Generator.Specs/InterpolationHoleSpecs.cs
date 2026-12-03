using System.Reflection;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// Interpolation holes in a condition that the tier 3 copy writes with qualified names, such as
/// <c>global::GlobalRepro.Esc</c>. The first ':' of such a name would start the hole's format specifier.
/// <c>Run</c> calls each method directly, so the redirect runs its copy.
/// </summary>
public class InterpolationHoleSpecs
{
    private const string Source = """
        using System;
        using System.Linq;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace GlobalRepro;

        public enum Kind { Word, Arrow }

        public sealed record Token(Kind Kind, string Text);

        public static class Esc
        {
            public static string Escape(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n");
            public static int Count(string s) => s.Length;
            public static string Marker => "#";
            public static string Name<T>() => typeof(T).Name;
        }

        public partial class Tests
        {
            static readonly Token[] Tokens = [new(Kind.Word, "A"), new(Kind.Arrow, "\r\n")];
            static string Prefix => ">";
            static string Wrap(string s) => "[" + s + "]";

            public static void Run(string method)
            {
                switch (method)
                {
                    case "EnumHole": EnumHole(); break;
                    case "MethodHole": MethodHole(); break;
                    case "Both": Both(); break;
                    case "VerifyPasses": VerifyPasses(); break;
                    case "CheckPasses": CheckPasses(); break;
                    case "VerifyFails": VerifyFails(); break;
                    case "CheckFails": CheckFails(); break;
                }
            }

            [Verify]
            public static void EnumHole() => Verify(string.Join(",", Tokens.Select(t => $"{t.Kind}")) == "Word,Arrow");
            [Verify]
            public static void MethodHole() => Verify(string.Join(",", Tokens.Select(t => $"{Esc.Escape(t.Text)}")) == "A,\\r\\n");
            [Verify]
            public static void Both() => Verify(string.Join(",", Tokens.Select(t => $"{t.Kind}:{Esc.Escape(t.Text)}")) == "Word:A,Arrow:\\r\\n");

            [Verify]
            public static void VerifyPasses()
            {
                var text = "ab";
                Verify($"{Esc.Escape(text)}" == "ab");
                Verify($"{Esc.Marker}{text}" == "#ab");
                Verify($"{Esc.Name<Kind>()}" == "Kind");
                Verify($"{Esc.Escape(text),4}" == "  ab");
                Verify($"{Esc.Count(text):D3}" == "002");
                Verify($"{Prefix}{Wrap(text)}" == ">[ab]");
            }

            [Verify]
            public static void CheckPasses()
            {
                var text = "ab";
                Check($"{Esc.Escape(text)}" == "ab");
                Check($"{Esc.Marker}{text}" == "#ab");
                Check($"{Esc.Name<Kind>()}" == "Kind");
                Check($"{Esc.Escape(text),4}" == "  ab");
                Check($"{Esc.Count(text):D3}" == "002");
                Check($"{Prefix}{Wrap(text)}" == ">[ab]");
            }

            [Verify]
            public static void VerifyFails()
            {
                var text = "ab";
                Verify($"{Esc.Escape(text),4}|{Esc.Count(text):D3}|{Esc.Marker}|{Esc.Name<Kind>()}|{Prefix}{Wrap(text)}" == "");
            }

            [Verify]
            public static void CheckFails()
            {
                var text = "ab";
                Check($"{Esc.Escape(text),4}|{Esc.Count(text):D3}|{Esc.Marker}|{Esc.Name<Kind>()}|{Prefix}{Wrap(text)}" == "");
            }
        }
        """;

    private const string Condition = "$\"{Esc.Escape(text),4}|{Esc.Count(text):D3}|{Esc.Marker}|{Esc.Name<Kind>()}|{Prefix}{Wrap(text)}\" == \"\"";

    private static readonly Lazy<Assembly> Rewritten = new(() => GeneratorHarness.Load(rewrite: true, ("/repo/Project/Tests/Holes.cs", Source)));

    public static IEnumerable<string> Passing => ["EnumHole", "MethodHole", "Both", "VerifyPasses"];

    [VerifyTest]
    [RowSource(nameof(Passing))]
    public void A_rewritten_method_with_a_qualified_name_in_a_hole_passes(string method) => Invoke(method);

    [VerifyTest]
    public void A_check_in_a_rewritten_method_with_a_qualified_name_in_a_hole_passes() => InScope("CheckPasses");

    [VerifyTest]
    public void A_failed_rewritten_method_shows_the_text_of_its_holes()
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => Invoke("VerifyFails"));

        Assert.Equal(Expected("Verify", "VerifyFails"), Assert.IsType<VerifyException>(thrown.InnerException).Message);
    }

    [VerifyTest]
    public void A_failed_check_in_a_rewritten_method_shows_the_text_of_its_holes()
    {
        var failure = Assert.Throws<VerifyException>(() => InScope("CheckFails"));

        Assert.Equal("1 check failed\n\n" + Expected("Check", "CheckFails"), failure.Message);
    }

    // The text a hand-written $"{"ab",4}|{2:D3}|{"#"}|{"Kind"}|{">"}{"[ab]"}" gives.
    private static string Expected(string kind, string method) =>
        $"{kind} failed: {Condition}\n" +
        $"  {Condition[..^6]} → \"{$"{"ab",4}|{2:D3}|{"#"}|{"Kind"}|{">"}{"[ab]"}"}\"\n" +
        $"  at Tests/Holes.cs:{LineOf(method)}";

    private static void Invoke(string method) =>
        Rewritten.Value.GetType("GlobalRepro.Tests", throwOnError: true)!.GetMethod("Run")!.Invoke(null, [method]);

    private static void InScope(string method)
    {
        var scope = VerifyScope.Begin();
        try
        {
            Invoke(method);
        }
        finally
        {
            scope.Dispose();
        }
    }

    private static int LineOf(string method)
    {
        var lines = Source.Split('\n');
        return Array.FindIndex(lines, line => line.Contains($"void {method}(", StringComparison.Ordinal)) + 4;
    }
}
