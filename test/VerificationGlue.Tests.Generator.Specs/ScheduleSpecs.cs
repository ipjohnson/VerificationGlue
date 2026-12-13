using System.Collections.Immutable;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The schedule group, limit, <c>[RunAfter]</c> groups and <c>[Resource]</c> keys that the generator
/// writes into each descriptor, and VGT0003 for a <c>[RunAfter]</c> cycle.
/// </summary>
public class ScheduleSpecs
{
    [VerifyTest]
    public void The_narrowest_ScheduleGroup_wins_and_resources_add_up()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: ScheduleGroup("everything", MaxParallel = 8)]

            namespace Shop;

            [ScheduleGroup("database", MaxParallel = 2)]
            [Resource("orders-table")]
            [RunAfter("migrations")]
            [RunAfter("seed")]
            public partial class OrderTests
            {
                [VerifyTest]
                public void From_the_class() { }

                [VerifyTest]
                [ScheduleGroup("ui", MaxParallel = 1)]
                [Resource("browser")]
                [Resource("orders-table")]
                public void From_the_method() { }
            }

            public partial class OtherTests
            {
                [VerifyTest]
                public void From_the_assembly() { }
            }
            """);

        Assert.Equal(("database", 2, "migrations,seed", "orders-table"), schedules["Shop.OrderTests.From_the_class()"]);
        Assert.Equal(("ui", 1, "migrations,seed", "orders-table,browser"), schedules["Shop.OrderTests.From_the_method()"]);
        Assert.Equal(("everything", 8, "", ""), schedules["Shop.OtherTests.From_the_assembly()"]);
    }

    [VerifyTest]
    public void RunClassTestsOneAtATime_gives_each_test_without_a_narrower_ScheduleGroup_its_class_key()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: RunClassTestsOneAtATime]
            [assembly: ScheduleGroup("everything", MaxParallel = 8)]

            namespace Shop;

            public partial class OrderTests
            {
                [VerifyTest]
                public void Plain() { }

                [VerifyTest]
                [Resource("orders-table")]
                public void With_a_resource() { }

                [VerifyTest]
                [ScheduleGroup("ui", MaxParallel = 1)]
                public void With_a_group() { }

                public partial class Nested
                {
                    [VerifyTest]
                    public void Inner() { }
                }
            }

            [ScheduleGroup("database", MaxParallel = 2)]
            [Resource("orders-table")]
            public partial class DatabaseTests
            {
                [VerifyTest]
                public void From_the_class() { }
            }
            """);

        Assert.Equal(("everything", 8, "", "class:Shop.OrderTests"), schedules["Shop.OrderTests.Plain()"]);
        Assert.Equal(("everything", 8, "", "class:Shop.OrderTests,orders-table"), schedules["Shop.OrderTests.With_a_resource()"]);
        Assert.Equal(("ui", 1, "", ""), schedules["Shop.OrderTests.With_a_group()"]);
        Assert.Equal(("everything", 8, "", "class:Shop.OrderTests.Nested"), schedules["Shop.OrderTests.Nested.Inner()"]);
        Assert.Equal(("database", 2, "", "orders-table"), schedules["Shop.DatabaseTests.From_the_class()"]);
    }

    [VerifyTest]
    public void A_test_with_no_ScheduleGroup_is_in_the_default_group()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                public void M() { }
            }
            """);

        Assert.Equal(("default", 0, "", ""), schedules["OrderTests.M()"]);
    }

    [VerifyTest]
    [Row("""[ScheduleGroup("a")] [RunAfter("a")] public partial class A { [VerifyTest] public void M() { } }""", "a", "a", "a -> a")]
    [Row("""
        [ScheduleGroup("a")] [RunAfter("b")] public partial class A { [VerifyTest] public void M() { } }
        [ScheduleGroup("b")] [RunAfter("c")] public partial class B { [VerifyTest] public void M() { } }
        [ScheduleGroup("c")] public partial class C { [VerifyTest] public void M() { } }
        [ScheduleGroup("c")] [RunAfter("a")] public partial class C2 { [VerifyTest] public void M() { } }
        """, "a", "b", "a -> b -> c -> a")]
    public async Task A_RunAfter_cycle_reports_VGT0003_on_each_RunAfter_in_it(string types, string group, string waitsOn, string cycle, CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze("using VerificationGlue.Tests;\n" + types);

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGT0003", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        });
        Assert.Contains(
            $"[RunAfter(\"{waitsOn}\")] makes the schedule group '{group}' wait on itself through {cycle}, so none of these groups can start",
            diagnostics.Select(diagnostic => diagnostic.GetMessage()));
        Assert.Equal(cycle.Split(" -> ").Length - 1, diagnostics.Length);
        Assert.All(diagnostics, diagnostic => Assert.StartsWith("RunAfter(", diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan)));
    }

    [VerifyTest]
    public async Task A_RunAfter_chain_without_a_cycle_reports_nothing()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            [ScheduleGroup("database")]
            public partial class OrderTests { [VerifyTest] public void M() { } }

            [ScheduleGroup("reports")]
            [RunAfter("database")]
            public partial class ReportTests { [VerifyTest] public void M() { } }

            [RunAfter("reports")]
            [RunAfter("a group with no tests")]
            public partial class CleanupTests { [VerifyTest] public void M() { } }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void Exclusive_comes_from_the_narrowest_ScheduleGroup()
    {
        var exclusive = Descriptors("""
            using VerificationGlue.Tests;

            [assembly: ScheduleGroup("everything", Exclusive = true)]

            [ScheduleGroup("settings", MaxParallel = 1, Exclusive = true)]
            public partial class SettingsTests
            {
                [VerifyTest]
                public void From_the_class() { }

                [VerifyTest]
                [ScheduleGroup("settings")]
                public void From_the_method() { }
            }

            public partial class OtherTests
            {
                [VerifyTest]
                public void From_the_assembly() { }
            }
            """, read => (read("ScheduleGroup"), read("MaxParallel"), read("Exclusive")));

        Assert.Equal(("settings", "1", "True"), exclusive["SettingsTests.From_the_class()"]);
        Assert.Equal(("settings", "0", "False"), exclusive["SettingsTests.From_the_method()"]);
        Assert.Equal(("everything", "0", "True"), exclusive["OtherTests.From_the_assembly()"]);
    }

    [VerifyTest]
    [Row("""
        [ScheduleGroup("settings", Exclusive = true)] public partial class S { [VerifyTest] public void M() { } }
        [ScheduleGroup("reports")] [RunAfter("settings")] public partial class R { [VerifyTest] public void M() { } }
        """, "reports", "settings", "reports -> settings -> reports")]
    [Row("""
        [ScheduleGroup("settings", Exclusive = true)] public partial class S { [VerifyTest] public void M() { } }
        [RunAfter("settings")] public partial class D { [VerifyTest] public void M() { } }
        """, "default", "settings", "default -> settings -> default")]
    [Row("""
        [ScheduleGroup("settings", Exclusive = true)] public partial class S { [VerifyTest] public void M() { } }
        [ScheduleGroup("settings")] public partial class S2 { [VerifyTest] public void M() { } }
        [ScheduleGroup("reports")] [RunAfter("settings")] public partial class R { [VerifyTest] public void M() { } }
        """, "reports", "settings", "reports -> settings -> reports")]
    public async Task A_group_that_runs_after_an_exclusive_group_reports_VGT0003(string types, string group, string waitsOn, string cycle)
    {
        var diagnostics = await Analyze("using VerificationGlue.Tests;\n" + types);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0003", diagnostic.Id);
        Assert.Equal(
            $"[RunAfter(\"{waitsOn}\")] makes the schedule group '{group}' wait on itself through {cycle}, so none of these groups can start, " +
            $"because the exclusive group '{waitsOn}' starts only after every group that is not exclusive has finished",
            diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task A_group_that_runs_after_one_that_waits_on_an_exclusive_group_reports_VGT0003_on_both()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            [ScheduleGroup("settings", Exclusive = true)] public partial class S { [VerifyTest] public void M() { } }
            [ScheduleGroup("reports")] [RunAfter("settings")] public partial class R { [VerifyTest] public void M() { } }
            [ScheduleGroup("audit")] [RunAfter("reports")] public partial class A { [VerifyTest] public void M() { } }
            """);

        Assert.Equal(
            [
                "[RunAfter(\"reports\")] makes the schedule group 'audit' wait on itself through audit -> reports -> settings -> audit",
                "[RunAfter(\"settings\")] makes the schedule group 'reports' wait on itself through reports -> settings -> reports",
            ],
            diagnostics.Select(diagnostic => diagnostic.GetMessage().Split(", so ")[0]).Order(StringComparer.Ordinal));
    }

    [VerifyTest]
    public async Task Exclusive_groups_that_run_after_other_groups_report_nothing()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            [ScheduleGroup("database")]
            public partial class OrderTests { [VerifyTest] public void M() { } }

            [ScheduleGroup("settings", Exclusive = true)]
            [RunAfter("database")]
            public partial class SettingsTests { [VerifyTest] public void M() { } }

            [ScheduleGroup("clock", Exclusive = true)]
            [RunAfter("settings")]
            public partial class ClockTests { [VerifyTest] public void M() { } }

            [ScheduleGroup("reports")]
            [RunAfter("database")]
            [RunAfter("a group with no tests")]
            public partial class ReportTests { [VerifyTest] public void M() { } }
            """);

        Assert.Empty(diagnostics);
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string source)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        return await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }

    [VerifyTest]
    public void Traits_come_from_the_class_then_the_method()
    {
        var traits = Descriptors("""
            using VerificationGlue.Tests;

            [Trait("Category", "Checkout")]
            public partial class OrderTests
            {
                [VerifyTest]
                public void From_the_class() { }

                [VerifyTest]
                [Trait("Speed", "Slow")]
                [Trait("Category", "Checkout")]
                public void From_both() { }
            }

            public partial class OtherTests
            {
                [VerifyTest]
                public void Without_traits() { }
            }
            """, read => read("Traits"));

        Assert.Equal("Category=Checkout", traits["OrderTests.From_the_class()"]);
        Assert.Equal("Category=Checkout,Speed=Slow", traits["OrderTests.From_both()"]);
        Assert.Equal("", traits["OtherTests.Without_traits()"]);
    }

    [VerifyTest]
    public void A_category_is_the_trait_Category_and_the_categories_of_the_class_and_the_method_add_up()
    {
        var traits = Descriptors("""
            using VerificationGlue.Tests;

            [Category("Checkout")]
            public partial class OrderTests
            {
                [VerifyTest]
                public void From_the_class() { }

                [VerifyTest]
                [Category("Slow")]
                [Category("Checkout")]
                public void From_both() { }

                [VerifyTest]
                [Trait("Category", "Slow")]
                public void From_a_trait() { }

                [VerifyTest]
                [Category("Database")]
                [Trait("Speed", "Slow")]
                public void With_a_trait() { }
            }
            """, read => read("Traits"));

        Assert.Equal("Category=Checkout", traits["OrderTests.From_the_class()"]);
        Assert.Equal("Category=Checkout,Category=Slow", traits["OrderTests.From_both()"]);
        Assert.Equal(traits["OrderTests.From_both()"], traits["OrderTests.From_a_trait()"]);
        Assert.Equal("Category=Checkout,Category=Database,Speed=Slow", traits["OrderTests.With_a_trait()"]);
    }

    /// <summary>Each registered test's group, limit, <c>[RunAfter]</c> groups and resource keys, by UID.</summary>
    private static Dictionary<string, (string Group, int MaxParallel, string RunAfter, string Resources)> Schedules(string source) =>
        Descriptors(source, read => (read("ScheduleGroup"), int.Parse(read("MaxParallel")), read("RunAfter"), read("Resources")));

    /// <summary>Runs the generator on <paramref name="source"/> and projects each registered descriptor by its ID.</summary>
    internal static Dictionary<string, T> Descriptors<T>(string source, Func<Func<string, string>, T> project)
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        GeneratorHarness.Driver(new TestGenerator())
            .RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics, CancellationToken.None);
        Assert.Empty(diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        using var stream = new MemoryStream();
        var emitted = output.Emit(stream, cancellationToken: CancellationToken.None);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));

        stream.Position = 0;
        var assembly = new AssemblyLoadContext("Schedules", isCollectible: true).LoadFromStream(stream);
        var registry = assembly.GetType("VerificationGlue.Tests.TestRegistry", throwOnError: true)!;
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        string Read(object descriptor, string property) => descriptorType.GetProperty(property)!.GetValue(descriptor) switch
        {
            Func<IReadOnlyList<Attribute>> create => DescriptorFields.Text(create, 0),
            IEnumerable<string> values => string.Join(",", values),
            IEnumerable<KeyValuePair<string, string>> pairs => string.Join(",", pairs.Select(pair => pair.Key + "=" + pair.Value)),
            var value => value!.ToString()!,
        };

        return ((System.Collections.IEnumerable)registry.GetProperty("Tests")!.GetValue(null)!).Cast<object>().ToDictionary(
            descriptor => Read(descriptor, "Uid"),
            descriptor => project(property => Read(descriptor, property)));
    }
}
