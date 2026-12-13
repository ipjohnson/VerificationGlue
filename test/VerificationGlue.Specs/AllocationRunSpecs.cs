using System.Runtime.CompilerServices;

namespace VerificationGlue.Specs;

// The byte counts are those of a 64-bit process.
public class AllocationRunSpecs
{
    [VerifyTest]
    public async Task MeasureAsync_counts_one_call_of_the_body_with_no_warm_up()
    {
        var calls = 0;

        var bytes = await AllocationRun.MeasureAsync(() =>
        {
            calls++;
            Keep(new byte[1000]);
            return Task.CompletedTask;
        });

        Assert.Equal(1024, bytes);
        Assert.Equal(1, calls);
    }

    [VerifyTest]
    public async Task MeasureAsync_counts_work_that_carries_the_execution_context()
    {
        var bytes = await AllocationRun.MeasureAsync(static () => Task.Run(static () => Keep(new byte[100_000])));

        Assert.InRange(bytes, 100_024, 100_024 + 1024);
    }

    [VerifyTest]
    public void Labelled_gives_one_labelled_line_for_each_part_and_keeps_them_in_the_check()
    {
        var failure = VerifyFailure.Labelled("[AllocationTest(0)]", "/src/Tests/OrderTests.cs", 12, "48 bytes", "0 bytes", ["48 more than expected", "runs: 48, 48, 48 bytes"]);

        Assert.Equal(
            "check     [AllocationTest(0)]\n" +
            "at        OrderTests.cs:12\n" +
            "actual    48 bytes\n" +
            "expected  0 bytes\n" +
            "detail    48 more than expected\n" +
            "          runs: 48, 48, 48 bytes",
            failure.Message);
        Assert.Equal("[AllocationTest(0)]", failure.Check!.Text);
        Assert.Equal("/src/Tests/OrderTests.cs", failure.Check.File);
        Assert.Equal(12, failure.Check.Line);
        Assert.Equal("48 bytes", failure.Check.Actual);
        Assert.Equal("0 bytes", failure.Check.Expected);
        Assert.Equal(["48 more than expected", "runs: 48, 48, 48 bytes"], failure.Check.Detail);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Keep(object value)
    {
    }
}
