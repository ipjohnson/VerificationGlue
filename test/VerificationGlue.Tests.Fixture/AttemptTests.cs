using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Tests for the [Retry] and [Repeat] cases in LifecycleSpecs. They are explicit, because some fail on
/// purpose and some count their attempts in static state, so a run with no filter leaves them out.
/// </summary>
[Explicit]
[Container<FixtureBootstrap>]
[LogScopes]
public partial class AttemptTests
{
    private static int s_failsOnce;

    [VerifyTest]
    [Retry(2)]
    public void Fails_once_then_passes(OrderService service, TestContext context)
    {
        Log.Write($"Fails_once_then_passes attempt {context.Attempt} of {context.MaxAttempts}");
        Console.WriteLine($"console of attempt {context.Attempt}");
        var attempts = Interlocked.Increment(ref s_failsOnce);
        attempts.Should().BeGreaterThan(1);
    }

    [VerifyTest]
    [Retry(1)]
    public void Fails_each_attempt(TestContext context)
    {
        Log.Write($"Fails_each_attempt attempt {context.Attempt} of {context.MaxAttempts}");
        throw new InvalidOperationException($"Attempt {context.Attempt} failed.");
    }

    [VerifyTest]
    [Retry(1)]
    public void Fails_fluent_checks_on_each_attempt(TestContext context)
    {
        using var scope = VerifyScope.Begin();
        var attempt = context.Attempt;
        attempt.Should().Be(0);
        if (attempt == 1)
        {
            "first".Should().Be("only on attempt 1");
        }
    }

    [VerifyTest]
    [Retry(2)]
    public void Skips_after_a_failed_attempt(TestContext context)
    {
        if (context.Attempt == 1)
        {
            throw new InvalidOperationException("The first attempt failed.");
        }

        Skip.Test("The second attempt skipped.");
    }

    [VerifyTest]
    [Repeat(3)]
    public void Passes_each_repeat(TestContext context) => Log.Write($"repeat {context.Attempt} of {context.MaxAttempts}");

    [VerifyTest]
    [Repeat(5)]
    public void Fails_on_the_second_repeat(TestContext context)
    {
        Log.Write($"Fails_on_the_second_repeat attempt {context.Attempt}");
        context.Attempt.Should().NotBe(2);
    }

    [VerifyTest]
    [Retry(1, Delay = 200)]
    [TimeLimit(300)]
    public async Task Times_out_once_then_passes(TestContext context, CancellationToken token)
    {
        if (context.Attempt == 1)
        {
            await Task.Delay(Timeout.Infinite, token);
        }

        Log.Write("timed out once then passed");
    }

    [VerifyTest]
    [Retry(2)]
    [TimeLimit(300)]
    public void Blocks_past_its_limit_once(TestContext context)
    {
        Log.Write($"Blocks_past_its_limit_once attempt {context.Attempt}");

        // A finite sleep can end before the runner's grace period does on a loaded machine, and the runner then retries.
        Thread.Sleep(Timeout.Infinite);
    }
}

/// <summary>A [Retry] on a class, which a method's [Repeat] or [Retry(0)] replaces.</summary>
[Explicit]
[Retry(1)]
public partial class ClassAttemptTests
{
    private static int s_usesTheClassSetting;

    [VerifyTest]
    public void Uses_the_class_setting(TestContext context)
    {
        Log.Write($"class setting attempt {context.Attempt} of {context.MaxAttempts}");
        Interlocked.Increment(ref s_usesTheClassSetting).Should().BeGreaterThan(1);
    }

    [VerifyTest]
    [Repeat(2)]
    public void Repeats_in_place_of_the_class_setting(TestContext context) =>
        Log.Write($"method setting attempt {context.Attempt} of {context.MaxAttempts}");

    [VerifyTest]
    [Retry(0)]
    public void Turns_off_the_class_setting(TestContext context)
    {
        Log.Write($"no attempts {context.Attempt} of {context.MaxAttempts}");
        throw new InvalidOperationException("The test without attempts failed.");
    }
}
