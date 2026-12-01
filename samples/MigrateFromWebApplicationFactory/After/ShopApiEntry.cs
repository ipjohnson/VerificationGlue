#region migrate-from-waf-entry-after
using ShopApi;
using VerificationGlue.Tests.AspNetCore;

namespace MigrateFromWebApplicationFactory.After;

[WebAppEntry<OrderStore>]
public sealed partial class ShopApiEntry;
#endregion
