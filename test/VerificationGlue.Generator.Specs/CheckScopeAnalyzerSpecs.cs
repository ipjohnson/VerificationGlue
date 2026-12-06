using Microsoft.CodeAnalysis;

namespace VerificationGlue.Generator.Specs;

public class CheckScopeAnalyzerSpecs
{
    private const string Header = """
        using System;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        """;

    [VerifyTest]
    [Row("static Tests() { CheckEquivalent(1, 2); }", "CheckEquivalent in the static constructor of 'Tests'")]
    [Row("~Tests() { CheckEquivalent(1, 2); }", "CheckEquivalent in the finalizer of 'Tests'")]
    [Row("[System.Runtime.CompilerServices.ModuleInitializer] internal static void Init() { CheckEquivalent(1, 2); }", "CheckEquivalent in the module initializer 'Init'")]
    public void VG0007_reports_CheckEquivalent_where_no_scope_can_be_open(string members, string where)
    {
        var diagnostic = Assert.Single(Analyze("public class Tests { " + members + " }"), diagnostic => diagnostic.Id == "VG0007");

        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal($"{where} runs where no VerifyScope can be open, so a failure throws at once. Use VerifyEquivalent instead.", diagnostic.GetMessage());
    }

    [VerifyTest]
    public void VG0007_does_not_report_CheckEquivalent_in_a_method()
    {
        Assert.Empty(Analyze("public class Tests { public void M(int x) { CheckEquivalent(x, 1); } }"));
    }

    private static IReadOnlyList<Diagnostic> Analyze(string source) =>
        GeneratorHarness.Analyze(Header + source).Where(diagnostic => diagnostic.Id == "VG0007").ToList();
}
