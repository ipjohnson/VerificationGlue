using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Time.Testing;
using ShopApi;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using static VerificationGlue.VerifySyntax;

namespace TestsAspNetCore;

#region control-time-app-test
[WebApp<ShopApiEntry>]
public partial class QuoteTests
{
    [VerifyTest]
    public async Task A_quote_expires_after_30_minutes(HttpClient client, [Fake<TimeProvider>] FakeTimeProvider time)
    {
        var quote = await (await client.PostAsync("/quotes", null)).Content.ReadFromJsonAsync<Quote>();

        time.Advance(TimeSpan.FromMinutes(31));

        var response = await client.PostAsJsonAsync("/orders/from-quote", new AcceptQuote(quote!.Id));
        Verify(response.StatusCode == HttpStatusCode.Gone);
    }

    [VerifyTest]
    public async Task A_quote_is_accepted_within_30_minutes(HttpClient client, [Fake<TimeProvider>] FakeTimeProvider time)
    {
        var quote = await (await client.PostAsync("/quotes", null)).Content.ReadFromJsonAsync<Quote>();

        time.Advance(TimeSpan.FromMinutes(29));

        var response = await client.PostAsJsonAsync("/orders/from-quote", new AcceptQuote(quote!.Id));
        Verify(response.StatusCode == HttpStatusCode.OK);
    }
}
#endregion

#region control-time-set-the-start
[WebApp<ShopApiEntry>]
public partial class QuoteDateTests
{
    [VerifyTest]
    public async Task A_quote_expires_30_minutes_after_the_time_the_test_sets(HttpClient client, [Fake<TimeProvider>] FakeTimeProvider time)
    {
        time.SetUtcNow(new DateTimeOffset(2026, 12, 24, 23, 45, 0, TimeSpan.Zero));

        var quote = await (await client.PostAsync("/quotes", null)).Content.ReadFromJsonAsync<Quote>();

        Verify(quote!.Expires == new DateTimeOffset(2026, 12, 25, 0, 15, 0, TimeSpan.Zero));
    }
}
#endregion

#region control-time-date-time-now
[WebApp<ShopApiEntry>]
public partial class ClockLimitTests
{
    [VerifyTest]
    public void The_fake_does_not_move_DateTime_UtcNow([Fake<TimeProvider>] FakeTimeProvider time)
    {
        time.SetUtcNow(new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero));

        Verify(DateTime.UtcNow.Year < 2100);
    }
}
#endregion
