using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// VGT0021 reports a <c>[VerifyTest]</c> method whose body, and the methods of its project that the body calls,
/// make no check. <c>[AllowNoChecks]</c> turns it off, and the generator writes the nearest value into the
/// descriptor, or true when the project references another check library.
/// </summary>
public class NoCheckSpecs
{
    private const string Usings = """
        using VerificationGlue;
        using VerificationGlue.Fluent;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;
        using static VerificationGlue.VerifySyntax;

        """;

    [VerifyTest]
    [Row("var total = 3; total.Should().Be(3);")]
    [Row("NotNull(\"total\");")]
    [Row("Throws<InvalidOperationException>(() => throw new InvalidOperationException());")]
    [Row("Fail(\"not reached\");")]
    [Row("IDisposable resource = null!; resource.Received().Dispose();")]
    [Row("IDisposable resource = null!; resource.DidNotReceiveWithAnyArgs().Dispose();")]
    [Row("Received.InOrder(() => { });")]
    [Row("Xunit.Assert.True(true);")]
    [Row("FluentAssertions.Numeric.Checks.Positive(3);")]
    [Row("Shop.Library.Steps.AssertTotal(3);")]
    [Row("Task.Run(() => 3.Should().Be(3)).Wait();")]
    [Row("void Local() => 3.Should().Be(3); Local();")]
    [Row("Helper();")]
    [Row("Skip.Test(\"Gift cards are not supported yet.\");")]
    public async Task A_test_whose_body_or_project_helper_makes_a_check_reports_nothing(string body)
    {
        var diagnostics = await Analyze(Test(body));

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    [Row("var total = 3;")]
    [Row("if (3 < 0) throw new InvalidOperationException();")]
    [Row("Allocated(() => { });")]
    [Row("Shop.Library.Steps.Total(3);")]
    [Row("s_check();")]
    [Row("NoCheckHelper();")]
    public async Task A_test_that_makes_no_check_reports_VGT0021(string body)
    {
        var diagnostics = await Analyze(Test(body));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0021", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(
            "Totals makes no check. A test that makes no check passes when the code returns a wrong value. Add a check, or add [AllowNoChecks] when the test checks only that the code does not throw.",
            diagnostic.GetMessage());
        Assert.Equal("Totals", diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
    }

    [VerifyTest]
    [Row("", "[AllowNoChecks]", "", false)]
    [Row("", "", "[AllowNoChecks]", false)]
    [Row("[assembly: AllowNoChecks]", "", "", false)]
    [Row("", "[AllowNoChecks]", "[AllowNoChecks(false)]", true)]
    [Row("[assembly: AllowNoChecks]", "[AllowNoChecks(false)]", "", true)]
    [Row("", "", "[AllowNoChecks(true)]", false)]
    [Row("", "", "[Skip(\"Not supported yet.\")]", false)]
    [Row("", "[Skip(\"Not supported yet.\")]", "", false)]
    [Row("", "", "[SkipWhen<OnCi>]", true)]
    public async Task The_nearest_AllowNoChecks_turns_VGT0021_off_or_on(string assembly, string onClass, string onMethod, bool reported)
    {
        var diagnostics = await Analyze($$"""
            {{Usings}}
            {{assembly}}

            namespace Shop;

            {{onClass}}
            public partial class OrderTests
            {
                [VerifyTest]
                {{onMethod}}
                public void Totals() { }
            }

            public sealed class OnCi
            {
                public static bool Skip => false;
            }
            """);

        Assert.Equal(reported, diagnostics.Any(diagnostic => diagnostic.Id == "VGT0021"));
    }

    [VerifyTest]
    public async Task An_allocation_test_with_no_check_in_its_body_reports_nothing_because_its_measurement_is_a_check()
    {
        var diagnostics = await Analyze($$"""
            {{Usings}}
            namespace Shop;

            public partial class OrderTests
            {
                [AllocationTest(0)]
                public void Parses() => int.Parse("4");

                [AllocationTest<Ceiling>("64")]
                public void Formats() => 4.ToString();

                [VerifyTest]
                public void Totals() { }
            }

            public sealed class Ceiling : IAllocationPolicy
            {
                public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement) =>
                    AllocationVerdict.Pass;
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0021", diagnostic.Id);
        Assert.Equal("Totals", diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
    }

    [VerifyTest]
    public void The_descriptor_holds_the_nearest_AllowNoChecks()
    {
        const string source = """
            using VerificationGlue.Tests;

            namespace Shop;

            public partial class OrderTests
            {
                [VerifyTest]
                public void Totals() { }

                [VerifyTest]
                [AllowNoChecks]
                public void Starts() { }
            }

            [AllowNoChecks]
            public partial class StartupTests
            {
                [VerifyTest]
                public void Starts() { }

                [VerifyTest]
                [AllowNoChecks(false)]
                [Row(1)]
                [Row(2)]
                public void Reads(int value) { }
            }
            """;

        Assert.Equal(
            [
                ("Shop.OrderTests.Starts()", true),
                ("Shop.OrderTests.Totals()", false),
                ("Shop.StartupTests.Reads(System.Int32)", false),
                ("Shop.StartupTests.Reads(System.Int32)", false),
                ("Shop.StartupTests.Starts()", true),
            ],
            Registrations.AllowNoChecks(source)
                .Select(test => (test.Uid.Split('#')[0], test.AllowNoChecks))
                .OrderBy(test => test.Item1, StringComparer.Ordinal));
    }

    [VerifyTest]
    public void A_project_that_references_another_check_library_allows_no_checks_unless_an_attribute_says_otherwise()
    {
        const string source = """
            using VerificationGlue.Tests;

            namespace Shop;

            public partial class OrderTests
            {
                [VerifyTest]
                public void Totals() { }

                [VerifyTest]
                [AllowNoChecks(false)]
                public void Starts() { }
            }
            """;
        var assert = Library.Compile("xunit.assert", "namespace Xunit; public static class Assert { public static void True(bool value) { } }");

        Assert.Equal(
            [("Shop.OrderTests.Starts()", false), ("Shop.OrderTests.Totals()", true)],
            Registrations.AllowNoChecks(source, assert).OrderBy(test => test.Uid, StringComparer.Ordinal));
    }

    private static string Test(string body) => $$"""
        {{Usings}}
        namespace Shop
        {
            public partial class OrderTests
            {
                private static readonly Action s_check = () => 3.Should().Be(3);

                [VerifyTest]
                public void Totals()
                {
                    {{body}}
                }

                private static void Helper() => Steps();

                private static void Steps() => 3.Should().Be(3);

                private static void NoCheckHelper() => Write();

                private static void Write() => Console.WriteLine("total");
            }
        }

        namespace Xunit
        {
            public static class Assert
            {
                public static void True(bool value) { }
            }
        }

        namespace FluentAssertions.Numeric
        {
            public static class Checks
            {
                public static void Positive(int value) { }
            }
        }
        """;

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string source)
    {
        var library = Library.Compile("Shop.Library", "namespace Shop.Library; public static class Steps { public static void Total(int value) { } public static void AssertTotal(int value) { } }");
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)], library.Reference);
        return await compilation.WithAnalyzers([new NoCheckAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }
}
