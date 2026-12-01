using Microsoft.CodeAnalysis;

namespace VerificationGlue.Generator.Specs;

/// <summary>VG0012: a call of a <c>[VerifyHelper]</c> method whose line a failure cannot name.</summary>
public class HelperAnalyzerSpecs
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        [AttributeUsage(AttributeTargets.Method)]
        [VerifyRewrite]
        public sealed class RunnerTestAttribute : Attribute { }

        """;

    [VerifyTest]
    [Row("public static void M(List<int> items) => items.ForEach(Check);", "Check", "it is passed as a delegate, and a call through a delegate adds no line. Call it from a lambda instead")]
    [Row("public static void M() => Generic(1); [VerifyHelper] private static void Generic<T>(T value) { }", "Generic(1)", "it is private or protected and generic. Make it internal")]
    [Row("public static void M<T>(T value) => Open(value); [VerifyHelper] internal static void Open<T>(T value) { }", "Open(value)", "generated code cannot name the type 'T'")]
    [Row("public static void M() { [VerifyHelper] void Local() { } Local(); }", "Local()", "it is a local function")]
    [Row("public static void M() => new Counter().Add(); public struct Counter { [VerifyHelper] public void Add() { } }", "new Counter().Add()", "it is an instance method of a struct")]
    public void VG0012_reports_a_helper_call_that_cannot_name_its_line(string members, string text, string reason)
    {
        var diagnostic = Assert.Single(Analyze("public static partial class Tests { " + members + " [VerifyHelper] internal static void Check(int value) { } }"));

        Assert.Equal("VG0012", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.EndsWith("does not name this line, because " + reason, diagnostic.GetMessage());
        Assert.Equal(text, Text(diagnostic));
    }

    [VerifyTest]
    public void VG0012_reports_a_private_helper_in_a_static_class_and_a_virtual_one()
    {
        var diagnostics = Analyze("""
            public static class Checks
            {
                public static void M() => Check();

                [VerifyHelper]
                private static void Check() { }
            }

            public class Base
            {
                [VerifyHelper]
                protected virtual void Check() { }
            }

            public class Derived : Base
            {
                public void M() => Check();
            }
            """);

        Assert.Equal(
            ["it is private or protected in a static class. Make it internal", "it is protected and virtual. Make it internal"],
            diagnostics.Select(diagnostic => diagnostic.GetMessage()[(diagnostic.GetMessage().IndexOf("because ", StringComparison.Ordinal) + "because ".Length)..]));
    }

    [VerifyTest]
    [Row("public static void M() => Check(1);")]
    [Row("public static void M(List<int> items) => items.ForEach(item => Check(item));")]
    [Row("public void M() => Private(1); [VerifyHelper] private void Private(int value) { }")]
    [Row("public static void M() => Generic(1); [VerifyHelper] public static void Generic<T>(T value) { }")]
    [Row("public static void M() => Verify(() => Returns(1));  [VerifyHelper] internal static bool Returns(int value) => true;")]
    public void VG0012_does_not_report_a_call_that_names_its_line(string members)
    {
        Assert.Empty(Analyze("public partial class Tests { " + members + " [VerifyHelper] internal static void Check(int value) { } }"));
    }

    [VerifyTest]
    public void VG0012_does_not_report_a_call_in_a_runner_method_whose_copy_runs()
    {
        const string source = "public partial class Tests { [RunnerTest] public void M() => Generic(1); [VerifyHelper] private static void Generic<T>(T value) { } }";

        Assert.Empty(Analyze(source, rewrite: true));
        Assert.Single(Analyze(source, rewrite: false));
    }

    private static IReadOnlyList<Diagnostic> Analyze(string source, bool rewrite = false) =>
        GeneratorHarness.Analyze(Header + source, rewrite).Where(diagnostic => diagnostic.Id == "VG0012").ToList();

    private static string Text(Diagnostic diagnostic) =>
        diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);
}
