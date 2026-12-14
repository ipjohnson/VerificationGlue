namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A method with only <c>[AllocationTest(0)]</c> or <c>[AllocationTest&lt;TPolicy&gt;(args)]</c> is a test, because
/// both attribute classes implement <c>ITestAttribute</c>, and the test takes the exclusive group <c>allocations</c>
/// that the attribute's class declares.
/// </summary>
public class AllocationTestSpecs
{
    private const string Ceiling = """

        public sealed class Ceiling : IAllocationPolicy
        {
            public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement) =>
                AllocationVerdict.Pass;
        }
        """;

    [VerifyTest]
    public void A_method_with_only_AllocationTest_is_registered()
    {
        var uids = Uids("""
            using VerificationGlue.Tests;

            public partial class ParserTests
            {
                [AllocationTest(0)]
                public void Parses() { }

                public void Helper() { }
            }
            """);

        Assert.Equal(["ParserTests.Parses()"], uids);
    }

    [VerifyTest]
    [Row("[VerifyTest] [AllocationTest(0)]")]
    [Row("[AllocationTest(0)] [VerifyTest]")]
    [Row("[VerifyTest, AllocationTest(0, WarmUp = 3)]")]
    [Row("[VerifyTest, AllocationTest(0, UntilStable = true, Operations = 1000)]")]
    public void A_method_with_VerifyTest_and_AllocationTest_registers_once(string attributes)
    {
        var uids = Uids($$"""
            using VerificationGlue.Tests;

            public partial class ParserTests
            {
                {{attributes}}
                public void Parses() { }
            }
            """);

        Assert.Equal(["ParserTests.Parses()"], uids);
    }

    [VerifyTest]
    public void An_AllocationTest_runs_in_the_exclusive_group_allocations_with_MaxParallel_1()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: ScheduleGroup("everything", MaxParallel = 8)]

            public partial class ParserTests
            {
                [AllocationTest(0)]
                public void Parses() { }

                [VerifyTest, AllocationTest(64)]
                public Task Parses_async() => Task.CompletedTask;

                [VerifyTest]
                public void Formats() { }
            }

            [ScheduleGroup("parsers", MaxParallel = 2)]
            public partial class GroupedParserTests
            {
                [AllocationTest(0)]
                public void Parses() { }
            }
            """);

        Assert.Equal(("allocations", "1", "True"), schedules["ParserTests.Parses()"]);
        Assert.Equal(("allocations", "1", "True"), schedules["ParserTests.Parses_async()"]);
        Assert.Equal(("everything", "8", "False"), schedules["ParserTests.Formats()"]);
        Assert.Equal(("allocations", "1", "True"), schedules["GroupedParserTests.Parses()"]);
    }

    [VerifyTest]
    [Row("[AllocationTest<Ceiling>]")]
    [Row("[AllocationTest<Ceiling>(\"1024\")]")]
    [Row("[AllocationTestAttribute<Ceiling>(\"parse\", \"small\", WarmUp = 3)]")]
    [Row("[VerificationGlue.Tests.AllocationTest<Ceiling>(\"1024\", UntilStable = true, Operations = 1000)]")]
    public void A_method_with_only_the_generic_AllocationTest_is_registered(string attribute)
    {
        var uids = Uids($$"""
            using VerificationGlue.Tests;

            public partial class ParserTests
            {
                {{attribute}}
                public void Parses() { }

                public void Helper() { }
            }
            """ + Ceiling);

        Assert.Equal(["ParserTests.Parses()"], uids);
    }

    [VerifyTest]
    [Row("[VerifyTest] [AllocationTest<Ceiling>(\"1024\")]")]
    [Row("[AllocationTest<Ceiling>(\"1024\")] [VerifyTest]")]
    [Row("[AllocationTest(0), AllocationTest<Ceiling>(\"1024\")]")]
    public void A_method_with_the_generic_AllocationTest_and_another_test_attribute_registers_once(string attributes)
    {
        var uids = Uids($$"""
            using VerificationGlue.Tests;

            public partial class ParserTests
            {
                {{attributes}}
                public void Parses() { }
            }
            """ + Ceiling);

        Assert.Equal(["ParserTests.Parses()"], uids);
    }

    [VerifyTest]
    public void A_generic_AllocationTest_runs_in_the_exclusive_group_allocations_with_MaxParallel_1()
    {
        var schedules = Schedules("""
            using VerificationGlue.Tests;

            [assembly: ScheduleGroup("everything", MaxParallel = 8)]

            public partial class ParserTests
            {
                [AllocationTest<Ceiling>("1024")]
                public void Parses() { }

                [VerifyTest, AllocationTest<Ceiling>]
                public Task Parses_async() => Task.CompletedTask;

                [VerifyTest]
                public void Formats() { }
            }

            [ScheduleGroup("parsers", MaxParallel = 2)]
            public partial class GroupedParserTests
            {
                [AllocationTest<Ceiling>("1024")]
                public void Parses() { }
            }
            """ + Ceiling);

        Assert.Equal(("allocations", "1", "True"), schedules["ParserTests.Parses()"]);
        Assert.Equal(("allocations", "1", "True"), schedules["ParserTests.Parses_async()"]);
        Assert.Equal(("everything", "8", "False"), schedules["ParserTests.Formats()"]);
        Assert.Equal(("allocations", "1", "True"), schedules["GroupedParserTests.Parses()"]);
    }

    [VerifyTest]
    public void The_registration_creates_the_generic_AllocationTest_with_new_and_its_args_and_settings()
    {
        const string source = """
            using VerificationGlue.Tests;

            public partial class ParserTests
            {
                [AllocationTest<Ceiling>("parse", "small", WarmUp = 3)]
                public void Parses() { }
            }
            """ + Ceiling;

        var attributes = ScheduleSpecs.Descriptors(source, read => read("CreateMethodAttributes"))["ParserTests.Parses()"];
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        var generated = string.Concat(GeneratorHarness.Driver(new TestGenerator()).RunGenerators(input, CancellationToken.None).GetRunResult().GeneratedTrees.Select(tree => tree.ToString()));

        Assert.StartsWith("[VerificationGlue.Tests.AllocationTestAttribute`1[[Ceiling, ", attributes);
        Assert.EndsWith("{ Args = [\"parse\", \"small\"], MeasureAfterGen0 = False, Operations = 1, Runs = 3, UntilStable = False, WarmUp = 3 }]", attributes);
        Assert.Contains("new global::VerificationGlue.Tests.AllocationTestAttribute<global::Ceiling>(", generated);
        Assert.DoesNotContain("Activator", generated);
    }

    /// <summary>The ID of each test that the generator registers for <paramref name="source"/>, in order.</summary>
    private static string[] Uids(string source) =>
        ScheduleSpecs.Descriptors(source, read => read("Uid")).Keys.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Each registered test's group, limit and whether the group is exclusive, by ID.</summary>
    private static Dictionary<string, (string Group, string MaxParallel, string Exclusive)> Schedules(string source) =>
        ScheduleSpecs.Descriptors(source, read => (read("ScheduleGroup"), read("MaxParallel"), read("Exclusive")));
}
