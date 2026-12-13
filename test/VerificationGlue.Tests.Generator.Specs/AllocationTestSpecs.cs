namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A method with only <c>[AllocationTest(0)]</c> is a test, because <c>AllocationTestAttribute</c> implements
/// <c>ITestAttribute</c>, and the test takes the exclusive group <c>allocations</c> that the attribute's class declares.
/// </summary>
public class AllocationTestSpecs
{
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

    /// <summary>The ID of each test that the generator registers for <paramref name="source"/>, in order.</summary>
    private static string[] Uids(string source) =>
        ScheduleSpecs.Descriptors(source, read => read("Uid")).Keys.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Each registered test's group, limit and whether the group is exclusive, by ID.</summary>
    private static Dictionary<string, (string Group, string MaxParallel, string Exclusive)> Schedules(string source) =>
        ScheduleSpecs.Descriptors(source, read => (read("ScheduleGroup"), read("MaxParallel"), read("Exclusive")));
}
