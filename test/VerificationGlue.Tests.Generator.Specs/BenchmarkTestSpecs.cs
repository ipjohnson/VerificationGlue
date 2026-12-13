using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A method with only <c>[BenchmarkTest&lt;T&gt;]</c> of VerificationGlue.Tests.Benchmarks is a test, because its class implements
/// <c>ITestAttribute</c>, and a test takes
/// its schedule group from a <c>[ScheduleGroup]</c> on the class of one of its method attributes. The package is
/// not referenced, so <see cref="BenchmarkTest"/> declares a stand-in with its namespace, name and group.
/// </summary>
public class BenchmarkTestSpecs
{
    private const string BenchmarkTest = """

        namespace VerificationGlue.Tests.Benchmarks
        {
            [VerificationGlue.Tests.ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class BenchmarkTestAttribute<T> : System.Attribute, VerificationGlue.Tests.ITestAttribute;
        }

        public sealed class ParserBenchmarks;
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
