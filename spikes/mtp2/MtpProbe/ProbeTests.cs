using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace MtpProbe;

// Each test shows one result kind the report compares between MTP versions.
public partial class ProbeTests
{
    private static int s_flakyAttempts;

    [VerifyTest]
    public void Passes_with_output(ITestOutput output)
    {
        Console.WriteLine("console out line");
        Console.Error.WriteLine("console error line");
        output.WriteLine("test output line");
        var total = Environment.ProcessorCount;
        Verify(total > 0);
    }

    [VerifyTest]
    public void Fails_a_verify()
    {
        Console.WriteLine("output before the failure");
        var total = 3;
        Verify(total == 4);
    }

    [VerifyTest]
    public void Throws() => throw new InvalidOperationException("the probe throws");

    [VerifyTest]
    public void Skips() => Skip.Test("the probe skips");

    [VerifyTest]
    [TimeLimit(200)]
    public async Task Runs_past_its_time_limit(CancellationToken cancellationToken) =>
        await Task.Delay(10_000, cancellationToken);

    [VerifyTest]
    [Retry(2)]
    public void Passes_on_the_second_attempt()
    {
        var attempt = Interlocked.Increment(ref s_flakyAttempts);
        Console.WriteLine("attempt " + attempt);
        Verify(attempt >= 2);
    }

    // Waits for the run to be cancelled when MTPPROBE_HANG is set, so a SIGINT can stop it mid-test.
    [VerifyTest]
    public async Task Waits_for_cancellation(CancellationToken cancellationToken)
    {
        if (Environment.GetEnvironmentVariable("MTPPROBE_HANG") is not null)
        {
            Console.WriteLine("waiting for cancellation");
            await Task.Delay(60_000, cancellationToken);
        }
    }
}
