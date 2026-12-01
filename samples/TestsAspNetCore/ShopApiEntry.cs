#region name-the-app
using ShopApi;
using VerificationGlue.Tests.AspNetCore;

namespace TestsAspNetCore;

[WebAppEntry<OrderStore>]
public sealed partial class ShopApiEntry;
#endregion
