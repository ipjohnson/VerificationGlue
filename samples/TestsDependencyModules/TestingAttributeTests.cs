using System.Collections.Concurrent;
using DependencyModules.Runtime.Attributes;
using DependencyModules.Runtime.Interfaces;
using DependencyModules.Testing.Attributes;
using Microsoft.Extensions.DependencyInjection;
using ModulesShop;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsDependencyModules;

// [assembly: ServiceCollection] in Modules.cs would decide the container of these classes, and it does not
// apply DependencyModules.Testing attributes. [Container<SutModule>] on the class is narrower, so it wins.

#region testing-attributes
[Container<SutModule>]
[TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
public partial class TestExportTests
{
    [VerifyTest]
    public void The_export_replaces_the_module_service(OrderService sut)
    {
        Verify(sut.Create(quantity: 1, price: 2).Created == new DateTime(2030, 1, 1));
    }

    [VerifyTest]
    public void A_mock_beats_the_export(OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28));

        Verify(sut.Create(quantity: 1, price: 2).Created == new DateTime(2026, 11, 28));
    }
}
#endregion

public sealed record Quote(IClock Clock, string Customer);

[Container<SutModule>]
public partial class InjectValuesTests
{
    #region inject-values
    [VerifyTest]
    public void Builds_an_unregistered_class([InjectValues("wholesale")] Quote quote)
    {
        Verify(quote.Customer == "wholesale");
        Verify(quote.Clock is SystemClock);
    }
    #endregion
}

#region shared-module-container
[Container<SutModule>(Scope = ContainerScope.Class)]
public partial class SharedStoreTests
{
    private static readonly ConcurrentBag<IOrderStore> Stores = [];

    [VerifyTest]
    public void Morning_order([Shared] IOrderStore store, OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28, 9, 0, 0));
        Stores.Add(store);

        Verify(sut.Create(quantity: 1, price: 3).Created == new DateTime(2026, 11, 28, 9, 0, 0));
        Verify(Stores.All(seen => ReferenceEquals(seen, store)));
    }

    [VerifyTest]
    public void Evening_order([Shared] IOrderStore store, OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28, 18, 0, 0));
        Stores.Add(store);

        Verify(sut.Create(quantity: 2, price: 3).Created == new DateTime(2026, 11, 28, 18, 0, 0));
        Verify(Stores.All(seen => ReferenceEquals(seen, store)));
    }
}
#endregion

public sealed class RegionalClock([FromKeyedServices("eu")] IClock clock)
{
    public DateTime Now => clock.Now;
}

[DependencyModule(OnlyRealm = true)]
public partial class RegionalClockModule : IServiceCollectionConfiguration
{
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddKeyedSingleton<IClock, SystemClock>("eu");
        services.AddTransient<RegionalClock>();
    }
}

[Container<RegionalClockModule>]
public partial class KeyedMockTests
{
    #region keyed-mock
    [VerifyTest]
    public void A_keyed_mock_reaches_the_service([Mock][FromKeyedServices("eu")] IClock clock, RegionalClock regional)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28, 7, 0, 0));

        Verify(regional.Now == new DateTime(2026, 11, 28, 7, 0, 0));
    }
    #endregion
}
