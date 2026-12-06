namespace VerificationGlue.Generator.Specs;

public class VerifyAnalyzerSpecs
{
    private const string Header = """
        using System.Collections.Generic;
        using System.Linq;
        using static VerificationGlue.VerifySyntax;

        """;

    [VerifyTest]
    [Row("Verify(true);", "true", "true")]
    [Row("Verify(false, $\"never {1}\");", "false", "false")]
    [Row("Verify(1 + 1 == 2);", "1 + 1 == 2", "true")]
    [Row("Verify(\"a\" == \"b\");", "\"a\" == \"b\"", "false")]
    public void VG0002_reports_a_condition_of_literals(string body, string condition, string value)
    {
        var diagnostic = Assert.Single(Analyze(body));

        Assert.Equal("VG0002", diagnostic.Id);
        Assert.Equal($"The condition '{condition}' is always {value}, so this Verify call checks nothing", diagnostic.GetMessage());
        Assert.Equal(condition, Text(diagnostic));
    }

    [VerifyTest]
    [Row("var attempts = 0; Verify(attempts++ == 0);", "attempts++")]
    [Row("var i = 0; Verify(--i == -1);", "--i")]
    [Row("var i = 0; Verify((i = 2) == 2);", "i = 2")]
    [Row("var i = 0; Verify((i += 2) == 2);", "i += 2")]
    [Row("string? s = null; Verify((s ??= \"x\") == \"x\");", "s ??= \"x\"")]
    public void VG0003_reports_a_side_effect(string body, string effect)
    {
        var diagnostic = Assert.Single(Analyze(body));

        Assert.Equal("VG0003", diagnostic.Id);
        Assert.Equal($"'{effect}' changes state inside a Verify condition. Move it to a statement before the Verify call.", diagnostic.GetMessage());
        Assert.Equal(effect, Text(diagnostic));
    }

    [VerifyTest]
    [Row("double total = 0.1 + 0.2; Verify(total == 0.3);", "total == 0.3", "double", "==")]
    [Row("float f = 1f; Verify(f != 2);", "f != 2", "float", "!=")]
    [Row("var items = new List<double> { 1 }; Verify(items[0] == 1 && items.Count == 1);", "items[0] == 1", "double", "==")]
    public void VG0004_reports_an_exact_floating_point_comparison(string body, string comparison, string type, string op)
    {
        var diagnostic = Assert.Single(Analyze(body));

        Assert.Equal("VG0004", diagnostic.Id);
        Assert.Equal($"'{comparison}' compares {type} values with '{op}'. Compare the difference with a tolerance instead.", diagnostic.GetMessage());
        Assert.Equal(comparison, Text(diagnostic));
    }

    [VerifyTest]
    [Row("var count = 3; Verify(count == 3);")]
    [Row("var count = 3; Verify(count == 3, $\"count {count}\");")]
    [Row("var items = new List<int> { 1 }; var sum = 0; Verify(items.All(item => { sum += item; return item > 0; }));")]
    [Row("double total = 0.1 + 0.2; Verify(System.Math.Abs(total - 0.3) < 0.000001);")]
    [Row("var attempts = 0; attempts++; Verify(attempts == 1);")]
    public void Plain_conditions_report_nothing(string body)
    {
        Assert.Empty(Analyze(body));
    }

    [VerifyTest]
    [Row("const int Limit = 3; Verify(Limit > 2);")]
    [Row("const string Name = \"total\"; Verify(Name == \"total\", $\"name {1}\");")]
    [Row("Verify(int.MaxValue > 0);")]
    [Row("Verify((int)System.DayOfWeek.Monday == 1);")]
    [Row("Verify(nameof(System.DateTime.Now) == \"Now\");")]
    [Row("Verify(sizeof(long) == 8);")]
    public void A_constant_condition_that_reads_a_named_constant_reports_nothing(string body)
    {
        Assert.Empty(Analyze(body));
    }

    [VerifyTest]
    public void Another_method_named_Verify_reports_nothing()
    {
        var source = """
            static class Mine
            {
                static void Verify(bool condition) { }
                static void M() { var i = 0; Verify(true); Verify(i++ == 0); }
            }
            """;

        Assert.Empty(GeneratorHarness.Analyze(source));
    }

    [VerifyTest]
    [Row("Verify(i == 1).Because(\"why\");", "Because")]
    [Row("Verify(i == 1).WithMessage(\"text\");", "WithMessage")]
    [Row("System.Action a = () => Verify(i == 1).Because(\"why\"); a();", "Because")]
    public void VG0001_reports_Because_or_WithMessage_on_the_result_of_Verify(string body, string name)
    {
        var diagnostic = Assert.Single(Analyze("var i = 0; " + body));

        Assert.Equal("VG0001", diagnostic.Id);
        Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal($"'.{name}' adds no text to the message. Verify throws before '.{name}' runs, so the text never reaches the message.", diagnostic.GetMessage());
        Assert.Equal(name, Text(diagnostic));
    }

    [VerifyTest]
    public void VG0001_does_not_report_Because_on_a_stored_result()
    {
        Assert.Empty(Analyze("var i = 0; var result = Verify(i == 1); result.Because(\"why\");"));
    }

    [VerifyTest]
    [Row("static Tests() { Check(1 + 1 == 3); }", "Check in the static constructor of 'Tests'", "Verify")]
    [Row("~Tests() { Check(1 + 1 == 3); }", "Check in the finalizer of 'Tests'", "Verify")]
    [Row("[System.Runtime.CompilerServices.ModuleInitializer] internal static void Init() { Check(1 + 1 == 3); }", "Check in the module initializer 'Init'", "Verify")]
    [Row("static Tests() { CheckEquivalent(1, 2); }", "CheckEquivalent in the static constructor of 'Tests'", "VerifyEquivalent")]
    public void VG0007_reports_Check_where_no_scope_can_be_open(string members, string where, string instead)
    {
        var diagnostic = Assert.Single(GeneratorHarness.Analyze(Header + "public class Tests { " + members + " }"), diagnostic => diagnostic.Id == "VG0007");

        Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal($"{where} runs where no VerifyScope can be open, so a failure throws at once. Use {instead} instead.", diagnostic.GetMessage());
    }

    [VerifyTest]
    public void VG0007_does_not_report_Check_in_a_method()
    {
        Assert.Empty(GeneratorHarness.Analyze(Header + "public class Tests { public void M(int x) { Check(x == 1); } }"));
    }

    private static IReadOnlyList<Microsoft.CodeAnalysis.Diagnostic> Analyze(string body) =>
        GeneratorHarness.Analyze(Header + "static class Tests { static void M() { " + body + " } }");

    private static string Text(Microsoft.CodeAnalysis.Diagnostic diagnostic) =>
        diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);
}
