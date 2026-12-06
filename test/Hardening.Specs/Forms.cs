using System.Globalization;
using System.Text;

namespace Hardening.Specs;

/// <summary>The assertion and placement each expression runs in.</summary>
public enum Form
{
    /// <summary><c>Verify(e)</c> in an ordinary method.</summary>
    VerifyPlain,

    /// <summary><c>Check(e)</c> in an ordinary method.</summary>
    CheckPlain,

    /// <summary><c>Verify(e)</c> in a local function.</summary>
    VerifyLocalFunction,

    /// <summary><c>Verify(e)</c> twice, in an <c>if</c> without braces in a loop.</summary>
    VerifyLoop,

    /// <summary><c>Check(e)</c> twice, in an <c>if</c> without braces in a loop.</summary>
    CheckLoop,
}

public static class Forms
{
    public static IReadOnlyList<Form> All { get; } = Enum.GetValues<Form>();

    public static bool IsCheck(Form form) => form is Form.CheckPlain or Form.CheckLoop;

    /// <summary>
    /// The baseline method a form compares with: <c>Once</c> evaluates the expression once,
    /// <c>LoopVerify</c> twice and stops at the first false, and <c>LoopCheck</c> twice and counts each false.
    /// </summary>
    public static string Baseline(Form form) => form switch
    {
        Form.VerifyLoop => "LoopVerify",
        Form.CheckLoop => "LoopCheck",
        _ => "Once",
    };
}

/// <summary>
/// Writes the two files a batch compiles: the cases with their assertions, and the plain C# baseline
/// with no VerificationGlue. Each method is one line, so a call site's line and column are known.
/// </summary>
public sealed class CaseSource
{
    public const string CasesPath = "/repo/Project/Cases.cs";
    public const string BaselinePath = "/repo/Baseline/Baseline.cs";

    private readonly Dictionary<(string Case, Form Form), (int Line, int Column)> _sites = [];

    public CaseSource(IReadOnlyList<ExpressionCase> cases, Func<string, string>? assertedText = null)
    {
        var text = new StringBuilder();
        var baseline = new StringBuilder();
        var line = 0;

        void Add(string value)
        {
            text.Append(value).Append('\n');
            line++;
        }

        Add("using System;");
        Add("using System.Threading.Tasks;");
        Add("using Hardening.Specs;");
        Add("using VerificationGlue;");
        Add("using static VerificationGlue.VerifySyntax;");
        Add("namespace Generated;");
        baseline.Append("using System;\nusing System.Threading.Tasks;\nusing Hardening.Specs;\nnamespace Baseline;\n");

        foreach (var expression in cases)
        {
            var e = assertedText?.Invoke(expression.Text) ?? expression.Text;
            var async = expression.IsAsync;
            Add($"public static partial class {expression.Name}");
            Add("{");
            foreach (var form in Forms.All)
            {
                var method = Method(form, e, async);
                Add(method);
                _sites[(expression.Name, form)] = (line, method.LastIndexOf(Call(form, e), StringComparison.Ordinal) + 1);
                Add(async
                    ? $"    public static Task Run{form}(Probe p) => {form}(p);"
                    : $"    public static void Run{form}(Probe p) => {form}(p);");
            }

            Add("}");

            var signature = async ? "public static async Task" : "public static void";
            var x = expression.Text;
            baseline.Append(CultureInfo.InvariantCulture, $"public static class {expression.Name}\n{{\n")
                .Append(CultureInfo.InvariantCulture, $"    {signature} Once(Probe p) {{ var n = 0; try {{ if (!({x})) p.Failures++; }} finally {{ p.Local = n; }} }}\n")
                .Append(CultureInfo.InvariantCulture, $"    {signature} LoopVerify(Probe p) {{ var n = 0; try {{ for (var i = 0; i < 2; i++) if (i < 2) {{ if (!({x})) {{ p.Failures++; break; }} }} }} finally {{ p.Local = n; }} }}\n")
                .Append(CultureInfo.InvariantCulture, $"    {signature} LoopCheck(Probe p) {{ var n = 0; try {{ for (var i = 0; i < 2; i++) if (i < 2) {{ if (!({x})) p.Failures++; }} }} finally {{ p.Local = n; }} }}\n")
                .Append("}\n");
        }

        Text = text.ToString();
        Baseline = baseline.ToString();
    }

    public string Text { get; }

    public string Baseline { get; }

    /// <summary>The line and column of the <c>Verify</c> or <c>Check</c> call. The message names the line.</summary>
    public (int Line, int Column) Site(string name, Form form) => _sites[(name, form)];

    /// <summary>The source of one case's class, for a failure report.</summary>
    public string CaseText(string name)
    {
        var lines = Text.Split('\n');
        var start = Array.IndexOf(lines, $"public static partial class {name}");
        var end = Array.IndexOf(lines, "}", start);
        return string.Join('\n', lines[start..(end + 1)]);
    }

    private static string Method(Form form, string e, bool async)
    {
        var signature = async ? "public static async Task" : "public static void";
        var body = $"var n = 0; try {{ {Call(form, e)} }} finally {{ p.Local = n; }}";
        return form switch
        {
            Form.VerifyLoop or Form.CheckLoop => $"    {signature} {form}(Probe p) {{ var n = 0; try {{ for (var i = 0; i < 2; i++) if (i < 2) {Call(form, e)} }} finally {{ p.Local = n; }} }}",
            Form.VerifyLocalFunction when async => $"    {signature} {form}(Probe p) {{ var n = 0; try {{ await Run(); }} finally {{ p.Local = n; }} async Task Run() {{ Verify({e}); }} }}",
            Form.VerifyLocalFunction => $"    {signature} {form}(Probe p) {{ var n = 0; try {{ Run(); }} finally {{ p.Local = n; }} void Run() {{ Verify({e}); }} }}",
            _ => $"    {signature} {form}(Probe p) {{ {body} }}",
        };
    }

    private static string Call(Form form, string e) => Forms.IsCheck(form) ? $"Check({e});" : $"Verify({e});";
}
