using ShopApi;

namespace MigrateFromWebApplicationFactory.Before;

#region migrate-from-waf-fixed-clock
public sealed class FixedClock(DateTime now) : IClock
{
    public DateTime Now => now;
}
#endregion
