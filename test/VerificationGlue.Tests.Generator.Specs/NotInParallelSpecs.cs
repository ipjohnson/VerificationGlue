using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[NotInParallel]</c>, which the generator reads as the exclusive group <c>not-in-parallel</c> with
/// <c>MaxParallel = 1</c> without keys, and as resource keys with keys.
/// </summary>
public class NotInParallelSpecs
{
    [VerifyTest]
    public void Without_keys_it_puts_the_tests_of_its_level_in_the_exclusive_group_not_in_parallel()
    {
        var schedules = Schedules("""
            using System;
            using VerificationGlue.Tests;

            namespace Shop;

            [NotInParallel]
            [AttributeUsage(AttributeTargets.Method)]
            public sealed class SetsTheClockAttribute : Attribute { }

            public partial class OrderTests
            {
                [VerifyTest]
                [NotInParallel]
                public void On_the_method() { }

                [VerifyTest]
                [SetsTheClock]
                public void On_an_attribute_class() { }

                [VerifyTest]
                public void Without() { }
            }

            [NotInParallel]
            public partial class SettingsTests
            {
                [VerifyTest]
                public void On_the_class() { }
            }
            """);

        Assert.Equal(("not-in-parallel", 1, true, ""), schedules["Shop.OrderTests.On_the_method()"]);
        Assert.Equal(("not-in-parallel", 1, true, ""), schedules["Shop.OrderTests.On_an_attribute_class()"]);
        Assert.Equal(("default", 0, false, ""), schedules["Shop.OrderTests.Without()"]);
        Assert.Equal(("not-in-parallel", 1, true, ""), schedules["Shop.SettingsTests.On_the_class()"]);
    }

    [VerifyTest]
    public void On_the_assembly_it_applies_to_each_test_without_a_narrower_group()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: NotInParallel]

            namespace Shop;

            public partial class OrderTests
            {
                [VerifyTest]
                public void From_the_assembly() { }

                [VerifyTest]
                [ScheduleGroup("ui", MaxParallel = 2)]
                public void From_the_method() { }
            }

            [ScheduleGroup("database")]
            public partial class DatabaseTests
            {
                [VerifyTest]
                public void From_the_class() { }
            }
            """);

        Assert.Equal(("not-in-parallel", 1, true, ""), schedules["Shop.OrderTests.From_the_assembly()"]);
        Assert.Equal(("ui", 2, false, ""), schedules["Shop.OrderTests.From_the_method()"]);
        Assert.Equal(("database", 0, false, ""), schedules["Shop.DatabaseTests.From_the_class()"]);
    }

    [VerifyTest]
    public void A_narrower_ScheduleGroup_or_one_at_the_same_level_wins_over_it()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: ScheduleGroup("everything", MaxParallel = 8)]

            namespace Shop;

            [NotInParallel]
            public partial class ClassTests
            {
                [VerifyTest]
                public void From_the_class() { }

                [VerifyTest]
                [ScheduleGroup("x")]
                public void From_the_method() { }
            }

            [NotInParallel]
            [ScheduleGroup("settings", MaxParallel = 3)]
            public partial class SameLevelTests
            {
                [VerifyTest]
                public void From_the_class() { }

                [VerifyTest]
                [ScheduleGroup("ui", MaxParallel = 1)]
                [NotInParallel]
                public void From_the_method() { }
            }

            [ScheduleGroup("database", MaxParallel = 2)]
            public partial class DatabaseTests
            {
                [VerifyTest]
                [NotInParallel]
                public void From_the_method() { }
            }
            """);

        Assert.Equal(("not-in-parallel", 1, true, ""), schedules["Shop.ClassTests.From_the_class()"]);
        Assert.Equal(("x", 0, false, ""), schedules["Shop.ClassTests.From_the_method()"]);
        Assert.Equal(("settings", 3, false, ""), schedules["Shop.SameLevelTests.From_the_class()"]);
        Assert.Equal(("ui", 1, false, ""), schedules["Shop.SameLevelTests.From_the_method()"]);
        Assert.Equal(("not-in-parallel", 1, true, ""), schedules["Shop.DatabaseTests.From_the_method()"]);
    }

    [VerifyTest]
    public void With_keys_it_changes_no_group_and_its_keys_add_up_with_the_Resource_keys()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: NotInParallel("app-config")]

            namespace Shop;

            [NotInParallel("db")]
            [Resource("orders-table")]
            public partial class OrderTests
            {
                [VerifyTest]
                public void From_the_class() { }

                [VerifyTest]
                [NotInParallel("cache", "db", "")]
                [Resource("browser")]
                public void From_the_method() { }
            }

            [ScheduleGroup("database", MaxParallel = 2)]
            public partial class DatabaseTests
            {
                [VerifyTest]
                [NotInParallel("db")]
                public void In_a_group() { }
            }

            public partial class OtherTests
            {
                [VerifyTest]
                public void From_the_assembly() { }
            }
            """);

        Assert.Equal(("default", 0, false, "app-config,db,orders-table"), schedules["Shop.OrderTests.From_the_class()"]);
        Assert.Equal(("default", 0, false, "app-config,db,orders-table,cache,browser"), schedules["Shop.OrderTests.From_the_method()"]);
        Assert.Equal(("database", 2, false, "app-config,db"), schedules["Shop.DatabaseTests.In_a_group()"]);
        Assert.Equal(("default", 0, false, "app-config"), schedules["Shop.OtherTests.From_the_assembly()"]);
    }

    [VerifyTest]
    public void Under_RunClassTestsOneAtATime_only_a_NotInParallel_without_keys_on_the_method_or_class_leaves_out_the_class_key()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: RunClassTestsOneAtATime]

            namespace Shop;

            public partial class OrderTests
            {
                [VerifyTest]
                [NotInParallel]
                public void Without_keys() { }

                [VerifyTest]
                [NotInParallel("db")]
                public void With_keys() { }
            }

            [NotInParallel]
            public partial class SettingsTests
            {
                [VerifyTest]
                public void On_the_class() { }
            }
            """);

        Assert.Equal(("not-in-parallel", 1, true, ""), schedules["Shop.OrderTests.Without_keys()"]);
        Assert.Equal(("default", 0, false, "class:Shop.OrderTests,db"), schedules["Shop.OrderTests.With_keys()"]);
        Assert.Equal(("not-in-parallel", 1, true, ""), schedules["Shop.SettingsTests.On_the_class()"]);
    }

    [VerifyTest]
    public void Under_RunClassTestsOneAtATime_a_NotInParallel_on_the_assembly_keeps_the_class_key()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: RunClassTestsOneAtATime]
            [assembly: NotInParallel]

            namespace Shop;

            public partial class OrderTests
            {
                [VerifyTest]
                public void From_the_assembly() { }
            }
            """);

        Assert.Equal(("not-in-parallel", 1, true, "class:Shop.OrderTests"), schedules["Shop.OrderTests.From_the_assembly()"]);
    }

    [VerifyTest]
    public async Task A_group_that_runs_after_not_in_parallel_reports_VGT0003()
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", """
            using VerificationGlue.Tests;

            public partial class SettingsTests { [VerifyTest] [NotInParallel] public void M() { } }

            [ScheduleGroup("reports")]
            [RunAfter("not-in-parallel")]
            public partial class ReportTests { [VerifyTest] public void M() { } }
            """)]);
        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0003", diagnostic.Id);
        Assert.EndsWith("because the exclusive group 'not-in-parallel' starts only after every group that is not exclusive has finished", diagnostic.GetMessage());
    }

    /// <summary>Each registered test's group, limit, whether its group is exclusive, and its resource keys, by UID.</summary>
    private static Dictionary<string, (string Group, int MaxParallel, bool Exclusive, string Resources)> Schedules(string source) =>
        ScheduleSpecs.Descriptors(source, read => (read("ScheduleGroup"), int.Parse(read("MaxParallel")), bool.Parse(read("Exclusive")), read("Resources")));
}
