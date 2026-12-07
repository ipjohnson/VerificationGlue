using FixtureLedger;
using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Tests that fail on purpose, one for each section of the failure record, for RecordSpecs. They are
/// explicit, so a run with no filter leaves them out.
/// </summary>
[Explicit]
public partial class RecordTests
{
    [VerifyTest]
    public void A_check_fails(Ledger ledger, [Mock] IRates rates)
    {
        rates.RateOf("EUR").Returns(2m);
        var total = ledger.Convert(10, "EUR") + ledger.Convert(5, "USD");
        total.Should().Be(30, "the rates add up");
    }

    [VerifyTest]
    public void Two_checks_fail()
    {
        using var scope = VerifyScope.Begin();
        var total = 20;
        total.Should().Be(30);
        total.Should().BeGreaterThan(25);
    }

    [VerifyTest]
    public void Throws_in_the_referenced_project(Ledger ledger, [Mock] IRates rates) => ledger.Post(-5);

    [VerifyTest]
    public async Task Awaits_a_mock(Ledger ledger, [Mock] IRates rates)
    {
        rates.RateOfAsync("EUR").Returns(Task.FromResult(3m));
        var total = await ledger.ConvertAsync(10, "EUR");
        total.Should().Be(20);
    }

    [VerifyTest]
    public void Another_library_asserts() => ShopAssert.Equal(30, 20);

    [VerifyTest]
    public void A_fake_replaced_the_time([Fake<TimeProvider>] ManualTime time)
    {
        time.Advance(TimeSpan.FromDays(1));
        time.GetUtcNow().Day.Should().Be(1);
    }

    [VerifyTest]
    public void A_mock_received_many_calls(Ledger ledger, [Mock] IRates rates)
    {
        for (var amount = 1; amount <= 6; amount++)
        {
            ledger.Convert(amount, "EUR");
        }

        ledger.Post(1);
        rates.Should().BeNull();
    }

    [VerifyTest]
    [Row(1, "one")]
    public void A_row_fails(int number, string name) => number.Should().Be(2);

    [VerifyTest]
    [Retry(1)]
    public void Fails_each_attempt()
    {
        var count = 1;
        count.Should().Be(2);
    }

    [VerifyTest]
    public void Six_checks_fail()
    {
        using var scope = VerifyScope.Begin();
        for (var i = 1; i <= 6; i++)
        {
            i.Should().Be(0, $"check {i}");
        }
    }

    [VerifyTest]
    public void Throws_deep_in_a_helper() => Depth.Down(12).Should().Be(0);

    [VerifyTest]
    public void Fills_the_line_limit([Mock] IRates rates)
    {
        using var scope = VerifyScope.Begin();
        var reason = string.Join("\n", Enumerable.Range(1, 30).Select(line => "line " + line));
        for (var i = 1; i <= 5; i++)
        {
            i.Should().Be(0, reason);
        }
    }
}

public static class Depth
{
    /// <summary>Calls itself <paramref name="levels"/> times and throws at the bottom. The addition keeps each call out of tail position, so each level has a frame.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static int Down(int levels)
    {
        if (levels == 0)
        {
            throw new InvalidOperationException("The bottom was reached.");
        }

        return Down(levels - 1) + 1;
    }
}

/// <summary>Another library's assertion, which the record shows as a <c>message</c>.</summary>
public sealed class ShopAssertionException(string message) : Exception(message);

public static class ShopAssert
{
    public static void Equal(int expected, int actual)
    {
        if (expected != actual)
        {
            throw new ShopAssertionException($"Expected {expected}, but found {actual}.");
        }
    }
}

/// <summary>A <see cref="TimeProvider"/> that a test moves forward by hand.</summary>
public sealed class ManualTime : TimeProvider
{
    private DateTimeOffset _now = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
