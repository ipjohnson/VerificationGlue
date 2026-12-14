using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A method with only <c>[BenchmarkTest&lt;T&gt;]</c> of VerificationGlue.Tests.Benchmarks is a test, because its class implements
/// <c>ITestAttribute</c>, and a test takes
/// its schedule group from a <c>[ScheduleGroup]</c> on the class of one of its method attributes. The package is
/// not referenced, so <see cref="BenchmarkTest"/> declares a stand-in with its namespace, name and group, and a
/// stand-in for BenchmarkDotNet's <c>[Benchmark]</c>. <c>BenchmarkTestAnalyzer</c> reports a name that matches no
/// <c>[Benchmark]</c> method that runs (VGT0025).
/// </summary>
public class BenchmarkTestSpecs
{
    private const string BenchmarkTest = """

        namespace VerificationGlue.Tests.Benchmarks
        {
            [VerificationGlue.Tests.ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class BenchmarkTestAttribute<T>(params string[] methods) : System.Attribute, VerificationGlue.Tests.ITestAttribute
                where T : class
            {
                public System.Collections.Generic.IReadOnlyList<string> Methods { get; } = methods;
            }

            public sealed class BenchmarkResult;

            public sealed class BenchmarkRun;
        }

        namespace BenchmarkDotNet.Attributes
        {
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public class BenchmarkAttribute : System.Attribute
            {
                public bool Baseline { get; set; }
            }
        }

        public class ParserBenchmarks
        {
            [BenchmarkDotNet.Attributes.Benchmark]
            public void Parse() { }

            [BenchmarkDotNet.Attributes.Benchmark(Baseline = true)]
            public void ParseLegacy() { }

            public void Setup() { }
        }

        public sealed class EmptyBenchmarks;
        """;

    [VerifyTest]
    public void A_method_with_only_BenchmarkTest_is_registered()
    {
        var uids = Uids("""
            using VerificationGlue.Tests.Benchmarks;

            public partial class ParserTests
            {
                [BenchmarkTest<ParserBenchmarks>]
                public void Parses() { }

                public void Helper() { }
            }
            """ + BenchmarkTest);

        Assert.Equal(["ParserTests.Parses()"], uids);
    }

    [VerifyTest]
    public void A_BenchmarkTestAttribute_without_ITestAttribute_is_not_a_test()
    {
        var uids = Uids("""
            public sealed class BenchmarkTestAttribute<T> : System.Attribute;

            public partial class ParserTests
            {
                [BenchmarkTest<ParserBenchmarks>]
                public void Parses() { }
            }
            """ + BenchmarkTest);

        Assert.Empty(uids);
    }

    [VerifyTest]
    [Row("[VerifyTest] [BenchmarkTest<ParserBenchmarks>]")]
    [Row("[BenchmarkTest<ParserBenchmarks>] [VerifyTest]")]
    public void A_method_with_both_attributes_registers_once(string attributes)
    {
        var uids = Uids($$"""
            using VerificationGlue.Tests;
            using VerificationGlue.Tests.Benchmarks;

            public partial class ParserTests
            {
                {{attributes}}
                public void Parses() { }
            }
            """ + BenchmarkTest);

        Assert.Equal(["ParserTests.Parses()"], uids);
    }

    [VerifyTest]
    public void A_BenchmarkTest_method_of_an_abstract_base_class_runs_on_each_derived_class()
    {
        var uids = Uids("""
            using VerificationGlue.Tests.Benchmarks;

            public abstract class ParserTestsBase
            {
                [BenchmarkTest<ParserBenchmarks>]
                public void Parses() { }
            }

            public partial class JsonParserTests : ParserTestsBase;
            """ + BenchmarkTest);

        Assert.Equal(["JsonParserTests.Parses()"], uids);
    }

    [VerifyTest]
    public void The_group_of_an_attributes_class_comes_after_the_methods_and_before_the_classs()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;
            using VerificationGlue.Tests.Benchmarks;

            [assembly: ScheduleGroup("everything", MaxParallel = 8)]

            public partial class ParserTests
            {
                [BenchmarkTest<ParserBenchmarks>]
                public void Carried() { }

                [BenchmarkTest<ParserBenchmarks>]
                [ScheduleGroup("mine", MaxParallel = 3)]
                public void From_the_method() { }

                [VerifyTest]
                public void From_the_assembly() { }
            }

            [ScheduleGroup("parsers", MaxParallel = 2)]
            public partial class GroupedParserTests
            {
                [BenchmarkTest<ParserBenchmarks>]
                public void Carried() { }

                [VerifyTest]
                public void From_the_class() { }
            }
            """ + BenchmarkTest);

        Assert.Equal(("benchmarks", "1", "True"), schedules["ParserTests.Carried()"]);
        Assert.Equal(("mine", "3", "False"), schedules["ParserTests.From_the_method()"]);
        Assert.Equal(("everything", "8", "False"), schedules["ParserTests.From_the_assembly()"]);
        Assert.Equal(("benchmarks", "1", "True"), schedules["GroupedParserTests.Carried()"]);
        Assert.Equal(("parsers", "2", "False"), schedules["GroupedParserTests.From_the_class()"]);
    }

    [VerifyTest]
    public void A_ScheduleGroup_on_any_attribute_class_applies_and_the_last_such_attribute_wins()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [ScheduleGroup("clock", Exclusive = true)]
            public sealed class FrozenClockAttribute : System.Attribute;

            [ScheduleGroup("network", MaxParallel = 4)]
            public sealed class UsesNetworkAttribute : System.Attribute;

            public sealed class PlainAttribute : System.Attribute;

            [ScheduleGroup("database")]
            public partial class OrderTests
            {
                [VerifyTest, FrozenClock, Plain]
                public void Frozen() { }

                [VerifyTest, FrozenClock, UsesNetwork]
                public void Both() { }

                [VerifyTest, Plain]
                public void Plain() { }
            }
            """);

        Assert.Equal(("clock", "0", "True"), schedules["OrderTests.Frozen()"]);
        Assert.Equal(("network", "4", "False"), schedules["OrderTests.Both()"]);
        Assert.Equal(("database", "0", "False"), schedules["OrderTests.Plain()"]);
    }

    [VerifyTest]
    public void A_carried_group_gives_no_class_key_under_RunClassTestsOneAtATime()
    {
        var resources = ScheduleSpecs.Descriptors("""
            using VerificationGlue.Tests;
            using VerificationGlue.Tests.Benchmarks;

            [assembly: RunClassTestsOneAtATime]

            public partial class ParserTests
            {
                [BenchmarkTest<ParserBenchmarks>]
                public void Carried() { }

                [VerifyTest]
                public void Plain() { }
            }
            """ + BenchmarkTest, read => read("Resources"));

        Assert.Equal("", resources["ParserTests.Carried()"]);
        Assert.Equal("class:ParserTests", resources["ParserTests.Plain()"]);
    }

    [VerifyTest]
    public async Task A_group_that_runs_after_a_carried_exclusive_group_reports_VGT0003()
    {
        var diagnostics = await Analyze([new TestAnalyzer()], """
            using VerificationGlue.Tests;
            using VerificationGlue.Tests.Benchmarks;

            public partial class ParserTests
            {
                [BenchmarkTest<ParserBenchmarks>]
                public void Parses() { }
            }

            [ScheduleGroup("reports")]
            [RunAfter("benchmarks")]
            public partial class ReportTests { [VerifyTest] public void M() { } }
            """ + BenchmarkTest);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0003", diagnostic.Id);
        Assert.StartsWith(
            "[RunAfter(\"benchmarks\")] makes the schedule group 'reports' wait on itself through reports -> benchmarks -> reports",
            diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("[VerifyTest]")]
    [Row("[BenchmarkTest<ParserBenchmarks>]")]
    public async Task A_test_method_the_runner_cannot_call_reports_VGT0004(string attribute)
    {
        var diagnostics = await Analyze([new TestAnalyzer()], Test(attribute, "internal void Parses() { }"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0004", diagnostic.Id);
        Assert.Equal("The [VerifyTest] method 'Parses' is not public, so the runner does not register it", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("[VerifyTest]")]
    [Row("[BenchmarkTest<ParserBenchmarks>]")]
    public async Task A_Mock_parameter_of_a_test_method_reports_no_VGT0012(string attribute)
    {
        var diagnostics = await Analyze([new TestAnalyzer()], Test(attribute, "public void Parses([VerificationGlue.Mocks.Mock] IDisposable input) { }"));

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task A_Mock_parameter_of_a_method_without_a_test_attribute_reports_VGT0012()
    {
        var diagnostics = await Analyze([new TestAnalyzer()], Test("", "public void Parses([VerificationGlue.Mocks.Mock] IDisposable input) { }"));

        Assert.Equal("VGT0012", Assert.Single(diagnostics).Id);
    }

    [VerifyTest]
    [Row("[VerifyTest]")]
    [Row("[BenchmarkTest<ParserBenchmarks>]")]
    public async Task A_test_method_that_makes_no_check_reports_VGT0021(string attribute)
    {
        var diagnostics = await Analyze([new NoCheckAnalyzer()], Test(attribute, "public void Parses() { var total = 3; }"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0021", diagnostic.Id);
        Assert.StartsWith("Parses makes no check.", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("", "VGT0023")]
    [Row("[VerifyTest]", "")]
    [Row("[BenchmarkTest<ParserBenchmarks>]", "")]
    public async Task A_method_with_an_xunit_Fact_reports_VGT0023_only_without_a_test_attribute(string attribute, string expected)
    {
        var source = Test("[Xunit.Fact] " + attribute, "public void Parses() { }") + "\nnamespace Xunit { public class FactAttribute : System.Attribute { } }";

        var diagnostics = await Analyze([new OtherFrameworkAnalyzer()], source);

        Assert.Equal(expected, string.Join(",", diagnostics.Select(diagnostic => diagnostic.Id)));
    }

    [VerifyTest]
    [Row("[BenchmarkTest<ParserBenchmarks>]", "BenchmarkResult parse, BenchmarkResult parseLegacy")]
    [Row("[BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse))]", "BenchmarkResult parse")]
    [Row("[BenchmarkTest<ParserBenchmarks>(\"ParseLegacy\", \"Parse\")]", "BenchmarkResult PARSE, BenchmarkResult parselegacy")]
    [Row("[BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse))]", "BenchmarkResult parse, string setup, int count")]
    public async Task A_BenchmarkResult_parameter_that_names_a_method_of_the_run_reports_no_VGT0025(string attribute, string parameters)
    {
        var diagnostics = await Analyze([new BenchmarkTestAnalyzer()], Test(attribute, $"public void Parses({parameters}) {{ }}"));

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task A_BenchmarkResult_parameter_that_names_no_method_reports_VGT0025_with_the_methods_of_the_class()
    {
        var diagnostics = await Analyze([new BenchmarkTestAnalyzer()], Test("[BenchmarkTest<ParserBenchmarks>]", "public void Parses(BenchmarkResult parse, BenchmarkResult pasre) { }"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0025", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(
            "The parameter pasre of 'Parses' names no [Benchmark] method of ParserBenchmarks. A BenchmarkResult parameter binds to the method of its name, " +
            "ignoring case. The [Benchmark] methods of ParserBenchmarks are Parse, ParseLegacy.",
            diagnostic.GetMessage());
        Assert.Equal("pasre", Text(diagnostic));
        Assert.Equal("https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/VGT0025.md", diagnostic.Descriptor.HelpLinkUri);
    }

    [VerifyTest]
    public async Task A_BenchmarkResult_parameter_for_a_method_that_the_filter_leaves_out_reports_VGT0025()
    {
        var diagnostics = await Analyze(
            [new BenchmarkTestAnalyzer()],
            Test("[BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse))]", "public void Parses(BenchmarkResult parse, BenchmarkResult parseLegacy) { }"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0025", diagnostic.Id);
        Assert.Equal(
            "The parameter parseLegacy of 'Parses' names ParserBenchmarks.ParseLegacy, but the filter of [BenchmarkTest<ParserBenchmarks>] leaves it out, " +
            "so the run holds Parse. The [Benchmark] methods of ParserBenchmarks are Parse, ParseLegacy. Add ParseLegacy to the filter or remove the parameter.",
            diagnostic.GetMessage());
        Assert.Equal("parseLegacy", Text(diagnostic));
    }

    [VerifyTest]
    public async Task A_filter_string_that_is_no_method_reports_VGT0025_on_the_string()
    {
        var diagnostics = await Analyze(
            [new BenchmarkTestAnalyzer()],
            Test("[BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), \"Format\", \"parse\")]", "public void Parses(BenchmarkRun run) { }"));

        Assert.Equal(
            [
                ("\"Format\"", "[BenchmarkTest<ParserBenchmarks>] on 'Parses' names Format, which is not a [Benchmark] method of ParserBenchmarks. The [Benchmark] methods of ParserBenchmarks are Parse, ParseLegacy."),
                ("\"parse\"", "[BenchmarkTest<ParserBenchmarks>] on 'Parses' names parse, which is not a [Benchmark] method of ParserBenchmarks. The [Benchmark] methods of ParserBenchmarks are Parse, ParseLegacy."),
            ],
            diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => (Text(diagnostic), diagnostic.GetMessage())));
    }

    [VerifyTest]
    [Row("[BenchmarkTest<ParserBenchmarks>]")]
    [Row("[BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse))]")]
    [Row("[BenchmarkTest<EmptyBenchmarks>]")]
    public async Task A_BenchmarkRun_parameter_reports_no_VGT0025_whatever_its_name(string attribute)
    {
        var diagnostics = await Analyze([new BenchmarkTestAnalyzer()], Test(attribute, "public void Parses(BenchmarkRun parseLegacy, BenchmarkRun anyName) { }"));

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task A_BenchmarkResult_parameter_of_a_class_with_no_Benchmark_method_reports_VGT0025()
    {
        var diagnostics = await Analyze([new BenchmarkTestAnalyzer()], Test("[BenchmarkTest<EmptyBenchmarks>]", "public void Parses(BenchmarkResult parse) { }"));

        Assert.Equal(
            "The parameter parse of 'Parses' names no [Benchmark] method of EmptyBenchmarks. A BenchmarkResult parameter binds to the method of its name, " +
            "ignoring case. EmptyBenchmarks has no [Benchmark] method.",
            Assert.Single(diagnostics).GetMessage());
    }

    [VerifyTest]
    public async Task An_inherited_Benchmark_method_binds_and_is_listed()
    {
        var source = Test(
            "[BenchmarkTest<FastParserBenchmarks>]",
            "public void Parses(BenchmarkResult parseFast, BenchmarkResult parse, BenchmarkResult parseLegacy, BenchmarkResult parseSlow, BenchmarkResult parsee) { }") + """

            public abstract class ParserBenchmarksBase : ParserBenchmarks
            {
                [BenchmarkDotNet.Attributes.Benchmark]
                public virtual void ParseSlow() { }

                [BenchmarkDotNet.Attributes.Benchmark]
                private void ParseHidden() { }

                [BenchmarkDotNet.Attributes.Benchmark]
                public static void ParseStatic() { }
            }

            public sealed class FastParserBenchmarks : ParserBenchmarksBase
            {
                [BenchmarkDotNet.Attributes.Benchmark]
                public void ParseFast() { }

                public override void ParseSlow() { }
            }
            """;

        var diagnostics = await Analyze([new BenchmarkTestAnalyzer()], source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("parsee", Text(diagnostic));
        Assert.EndsWith("The [Benchmark] methods of FastParserBenchmarks are ParseFast, ParseSlow, Parse, ParseLegacy.", diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task A_BenchmarkTest_method_of_an_abstract_base_class_reports_VGT0025_once()
    {
        var source = Test("[BenchmarkTest<ParserBenchmarks>]", "public void Parses(BenchmarkResult pasre) { }").Replace("public partial class ParserTests", "public abstract class ParserTestsBase", StringComparison.Ordinal) + """

            public partial class JsonParserTests : ParserTestsBase;

            public partial class XmlParserTests : ParserTestsBase;
            """;

        var diagnostics = await Analyze([new BenchmarkTestAnalyzer()], source);

        Assert.Equal("pasre", Text(Assert.Single(diagnostics)));
    }

    private static string Text(Diagnostic diagnostic) => diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);

    private static string Test(string attribute, string method) => $$"""
        using VerificationGlue.Tests;
        using VerificationGlue.Tests.Benchmarks;

        public partial class ParserTests
        {
            {{attribute}}
            {{method}}
        }
        """ + BenchmarkTest;

    /// <summary>The ID of each test that the generator registers for <paramref name="source"/>, in order.</summary>
    private static string[] Uids(string source) =>
        ScheduleSpecs.Descriptors(source, read => read("Uid")).Keys.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Each registered test's group, limit and whether the group is exclusive, by ID.</summary>
    private static Dictionary<string, (string Group, string MaxParallel, string Exclusive)> Schedules(string source) =>
        ScheduleSpecs.Descriptors(source, read => (read("ScheduleGroup"), read("MaxParallel"), read("Exclusive")));

    private static async Task<ImmutableArray<Diagnostic>> Analyze(ImmutableArray<DiagnosticAnalyzer> analyzers, string source)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/ParserTests.cs", source)]);
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        return await compilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }
}
