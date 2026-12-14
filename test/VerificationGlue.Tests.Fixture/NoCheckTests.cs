using System.Globalization;
using CsCheck;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

// The other fixture tests assert their exact output, and many make no check on purpose. NoCheckTests turns the mark back on.
[assembly: AllowNoChecks]

namespace Fixture;

#pragma warning disable VGT0021 // These tests make no check on purpose, so the specs can read the mark.

/// <summary>
/// Tests for NoCheckSpecs. The mark is on for this class only. They are explicit, so a run with no filter
/// leaves them out and its end-of-run warning stays empty.
/// </summary>
[Explicit]
[AllowNoChecks(false)]
public partial class NoCheckTests
{
    private static int s_attempts;

    [VerifyTest]
    public void Makes_no_check() => Console.WriteLine("ran");

    [VerifyTest]
    public void Makes_a_check() => 3.Should().Be(3);

    [VerifyTest]
    [AllowNoChecks]
    public void Allows_no_check() => Console.WriteLine("ran");

    [VerifyTest]
    public async Task Checks_in_an_awaited_helper() => await CheckAsync();

    [VerifyTest]
    public async Task Checks_in_a_started_task() => await Task.Run(() => 3.Should().Be(3));

    [VerifyTest]
    public void Makes_a_call_check()
    {
        var clock = Mock.Of<IClock>();
        _ = clock.DidNotReceive().Now;
    }

    [VerifyTest]
    public void Makes_an_order_check() => Received.InOrder(() => { });

    [VerifyTest]
    public void Checks_through_a_CountsAsCheck_helper() => RoundTrips(3);

    [VerifyTest]
    public void Checks_through_a_CsCheck_property() => Gen.Int.Sample(value => value >= 0);

    [VerifyTest]
    public void Fails_with_no_check() => throw new InvalidOperationException("failed on purpose");

    [VerifyTest]
    [Retry(1)]
    public void Passes_its_second_attempt_with_no_check()
    {
        if (Interlocked.Increment(ref s_attempts) == 1)
        {
            throw new InvalidOperationException("first attempt fails on purpose");
        }
    }

    [VerifyTest]
    [OwnProcess]
    public void Makes_no_check_in_its_own_process() => Console.WriteLine("ran");

    [VerifyTest]
    [OwnProcess]
    public void Makes_a_check_in_its_own_process() => 3.Should().Be(3);

    [CountsAsCheck]
    private static void RoundTrips(int value)
    {
        if (int.Parse(value.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) != value)
        {
            throw new InvalidOperationException($"{value} did not round-trip.");
        }
    }

    private static async Task CheckAsync()
    {
        await Task.Yield();
        3.Should().Be(3);
    }
}

/// <summary>Checks in the constructor and in <see cref="IAsyncInitializer"/>, which do not count for the test.</summary>
[Explicit]
[AllowNoChecks(false)]
public partial class NoCheckSetupTests : IAsyncInitializer
{
    public NoCheckSetupTests() => 3.Should().Be(3);

    public ValueTask InitializeAsync()
    {
        3.Should().Be(3);
        return ValueTask.CompletedTask;
    }

    [VerifyTest]
    public void Checks_only_in_its_setup() => Console.WriteLine("ran");
}
