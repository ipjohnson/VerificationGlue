using Microsoft.Extensions.DependencyInjection;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsContainers;

#region tests-skip-shared-container
/// <summary>Builds the class's container only when <c>ORDER_DATABASE_URL</c> names a database.</summary>
public sealed class OrderDatabaseBootstrap : ITestContainerBootstrap
{
    public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
    {
        var url = Environment.GetEnvironmentVariable("ORDER_DATABASE_URL");
        Skip.Unless(url is not null, "Set ORDER_DATABASE_URL to run the order database tests.");

        var services = new ServiceCollection();
        services.AddSingleton<IOrderStore, InMemoryOrderStore>();
        return new(new ServiceProviderContainer(services.BuildServiceProvider()));
    }
}

[Container<OrderDatabaseBootstrap>(Scope = ContainerScope.Class)]
public partial class OrderDatabaseTests
{
    [VerifyTest]
    public void Starts_empty(IOrderStore store) => Verify(store.Orders.Count == 0);
}
#endregion
