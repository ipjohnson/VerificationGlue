using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// VGT0021 reports a <c>[VerifyTest]</c> method whose body, and the methods of its project that the body calls,
/// make no check. A call to a <c>[CountsAsCheck]</c> method or to CsCheck's <c>Sample</c> with a <c>bool</c> predicate
/// is a check. <c>[AllowNoChecks]</c> turns it off, and the generator writes the nearest value into the descriptor,
/// or true when the project references another check library. It also writes true when the test checks only through
/// a call that the runner cannot count.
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
    [Row("RoundTrips(3);")]
    [Row("Shop.Library.Steps.RoundTrips(3);")]
    [Row("RoundTripHelper();")]
    [Row("CsCheck.Gen.Int.Sample(value => value >= 0);")]
    [Row("CsCheck.Gen.Int.Sample(value => { var doubled = value * 2; return doubled % 2 == 0; });")]
    [Row("CsCheck.Gen.Int.SampleOne(value => value >= 0);")]
    [Row("CsCheck.Check.Sample(CsCheck.Gen.Int, value => value >= 0);")]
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
    [Row("CsCheck.Gen.Int.Sample(value => { });")]
    [Row("Shop.Properties.Check.Sample(Shop.Properties.Gen.Int, value => value >= 0);")]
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

    [VerifyTest]
    public void A_test_that_checks_only_through_a_call_the_runner_cannot_count_allows_no_checks_in_its_descriptor()
    {
        const string source = $$"""
            using System;
            using CsCheck;
            using VerificationGlue.Fluent;
            using VerificationGlue.Tests;

            namespace Shop
            {
                public partial class OrderTests
                {
                    [VerifyTest]
                    public void Samples() => CsCheck.Gen.Int.Sample(value => value >= 0);

                    [VerifyTest]
                    public void Samples_one() => CsCheck.Gen.Int.SampleOne(value => value >= 0);

                    [VerifyTest]
                    public void Round_trips() => RoundTrips(3);

                    [VerifyTest]
                    public void Round_trips_through_a_helper() => RoundTripHelper();

                    [VerifyTest]
                    public void Asserts_by_name() => AssertTotal(3);

                    [VerifyTest]
                    [AllowNoChecks(false)]
                    public void Round_trips_below_AllowNoChecks_false() => RoundTrips(3);

                    [VerifyTest]
                    public void Samples_and_checks()
                    {
                        CsCheck.Gen.Int.Sample(value => value >= 0);
                        3.Should().Be(3);
                    }

                    [VerifyTest]
                    public void Round_trips_and_checks_in_a_helper()
                    {
                        RoundTrips(3);
                        Steps();
                    }

                    [VerifyTest]
                    public void Samples_with_an_action() => CsCheck.Gen.Int.Sample(value => { });

                    [VerifyTest]
                    public void Totals() => Console.WriteLine("total");

                    [CountsAsCheck]
                    private static void RoundTrips(int value)
                    {
                        if (int.Parse(value.ToString()) != value)
                        {
                            throw new InvalidOperationException("Did not round-trip.");
                        }
                    }

                    private static void AssertTotal(int value)
                    {
                        if (value < 0)
                        {
                            throw new InvalidOperationException("Negative total.");
                        }
                    }

                    private static void RoundTripHelper() => RoundTrips(3);

                    private static void Steps() => 3.Should().Be(3);
                }
            }

            {{CsCheck}}
            """;

        Assert.Equal(
            [
                ("Shop.OrderTests.Asserts_by_name()", true),
                ("Shop.OrderTests.Round_trips()", true),
                ("Shop.OrderTests.Round_trips_and_checks_in_a_helper()", false),
                ("Shop.OrderTests.Round_trips_below_AllowNoChecks_false()", true),
                ("Shop.OrderTests.Round_trips_through_a_helper()", true),
                ("Shop.OrderTests.Samples()", true),
                ("Shop.OrderTests.Samples_and_checks()", false),
                ("Shop.OrderTests.Samples_one()", true),
                ("Shop.OrderTests.Samples_with_an_action()", false),
                ("Shop.OrderTests.Totals()", false),
            ],
            Registrations.AllowNoChecks(source).OrderBy(test => test.Uid, StringComparer.Ordinal));
    }

    private const string ScanSource = """
        using System.Collections;
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        namespace Shop
        {
            public partial class ScanTests
            {
                [VerifyTest]
                public void Checks_before_a_round_trip()
                {
                    3.Should().Be(3);
                    RoundTrips(3);
                }

                [VerifyTest]
                public void Round_trips_before_a_check()
                {
                    RoundTrips(3);
                    3.Should().Be(3);
                }

                [VerifyTest]
                public void Round_trips_through_a_collection_initializer() => _ = new Totals { 3 };

                [VerifyTest]
                public void Round_trips_through_a_query() => _ = from total in new Totals() where total > 0 select total;

                [VerifyTest]
                public void Names_a_round_trip() => Console.WriteLine(nameof(RoundTrips));

                [CountsAsCheck]
                private static void RoundTrips(int value)
                {
                    if (value < 0)
                    {
                        throw new InvalidOperationException("Negative total.");
                    }
                }
            }

            public sealed class Totals : IEnumerable<int>
            {
                public void Add(int total) => Verified(total);

                [CountsAsCheck]
                public Totals Where(Func<int, bool> keep) => this;

                public IEnumerator<int> GetEnumerator() => Enumerable.Empty<int>().GetEnumerator();

                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

                [CountsAsCheck]
                private static void Verified(int total)
                {
                }
            }
        }
        """;

    private static readonly (string Uid, bool AllowNoChecks)[] ScanResults =
    [
        ("Shop.ScanTests.Checks_before_a_round_trip()", false),
        ("Shop.ScanTests.Names_a_round_trip()", false),
        ("Shop.ScanTests.Round_trips_before_a_check()", false),
        ("Shop.ScanTests.Round_trips_through_a_collection_initializer()", true),
        ("Shop.ScanTests.Round_trips_through_a_query()", true),
    ];

    [VerifyTest]
    public void The_scan_finds_the_calls_that_the_source_does_not_write_as_an_invocation()
    {
        Assert.Equal(ScanResults, Registrations.AllowNoChecks(ScanSource).OrderBy(test => test.Uid, StringComparer.Ordinal));
    }

    [VerifyTest]
    public void The_scan_gives_the_same_answer_with_nullable_analysis_on()
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/ScanTests.cs", ScanSource)]);
        var tests = compilation.GetTypeByMetadataName("Shop.ScanTests")!.GetMembers().OfType<IMethodSymbol>()
            .Where(method => method.GetAttributes().Any(attribute => attribute.AttributeClass?.Name == "VerifyTestAttribute"))
            .OrderBy(method => method.Name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            ScanResults.Select(result => result.AllowNoChecks),
            tests.Select(test => CheckLibraries.ChecksOnlyWhereNotCountedWithNullableAnalysis(test, compilation)));
        Assert.Equal(
            ScanResults.Select(result => result.AllowNoChecks),
            tests.Select(test => CheckLibraries.ChecksOnlyWhereNotCounted(test, compilation)));
    }

    private static string Test(string body) => $$"""
        {{Usings}}
        using CsCheck;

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

                [CountsAsCheck]
                private static void RoundTrips(int value)
                {
                    if (int.Parse(value.ToString()) != value)
                    {
                        throw new InvalidOperationException("Did not round-trip.");
                    }
                }

                private static void RoundTripHelper() => RoundTrips(3);
            }
        }

        namespace Shop.Properties
        {
            public sealed class Gen<T>
            {
            }

            public static class Gen
            {
                public static readonly Gen<int> Int = new();
            }

            public static class Check
            {
                public static void Sample<T>(Gen<T> gen, Func<T, bool> predicate) { }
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

        {{CsCheck}}
        """;

    /// <summary>The shape of CsCheck's <c>Gen</c> and of the overloads of <c>Check.Sample</c> and <c>Check.SampleOne</c> that the specs call.</summary>
    private const string CsCheck = """
        namespace CsCheck
        {
            public sealed class Gen<T>
            {
            }

            public static class Gen
            {
                public static readonly Gen<int> Int = new();
            }

            public static class Check
            {
                public static void Sample<T>(this Gen<T> gen, System.Action<T> assert, System.Action<string>? writeLine = null, string? seed = null, long iter = -1) { }

                public static void Sample<T>(this Gen<T> gen, System.Func<T, bool> predicate, System.Action<string>? writeLine = null, string? seed = null, long iter = -1) { }

                public static void SampleOne<T>(this Gen<T> gen, System.Action<T> assert, string? seed = null) { }

                public static void SampleOne<T>(this Gen<T> gen, System.Func<T, bool> predicate, string? seed = null) { }
            }
        }
        """;

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string source)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)], StepsLibrary().Reference);
        return await compilation.WithAnalyzers([new NoCheckAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }

    /// <summary>A project of helpers that the test project references, with one <c>[CountsAsCheck]</c> helper.</summary>
    private static Library StepsLibrary()
    {
        var compilation = CSharpCompilation.Create(
            "Shop.Library",
            [CSharpSyntaxTree.ParseText("""
                namespace Shop.Library;

                public static class Steps
                {
                    public static void Total(int value) { }

                    public static void AssertTotal(int value) { }

                    [VerificationGlue.Tests.CountsAsCheck]
                    public static void RoundTrips(int value) { }
                }
                """)],
            [.. VerificationGlue.Generators.Testing.PlatformReferences.All, MetadataReference.CreateFromFile(typeof(CountsAsCheckAttribute).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        return new Library("Shop.Library", stream.ToArray(), null);
    }
}
