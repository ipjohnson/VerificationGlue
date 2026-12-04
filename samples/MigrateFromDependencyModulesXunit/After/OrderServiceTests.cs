using DependencyModules.Testing.Attributes;
using ModulesShop;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace MigrateFromDependencyModulesXunit;

public sealed class FixedClock : IClock
{
    public DateTime Now => new(2030, 1, 1);
}

public partial class OrderServiceTests
{
    #region migrate-from-dependencymodules-xunit-module-test-after
    [VerifyTest]
    [Container<SutModule>]
    public void Create_saves_the_order(OrderService sut, IOrderStore store)
    {
        var order = sut.Create(quantity: 2, price: 10);

        store.Orders.Should().Contain(order);
    }
    #endregion

    #region migrate-from-dependencymodules-xunit-mock-after
    [VerifyTest]
    [Container<SutModule>]
    public void Create_stamps_the_order_with_the_clock([Mock] IClock clock, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        sut.Create(quantity: 1, price: 1).Created.Should().Be(new DateTime(2026, 11, 17));
    }
    #endregion

    #region migrate-from-dependencymodules-xunit-rows-after
    [VerifyTest]
    [Container<SutModule>]
    [Row(2, 10, 20)]
    [Row(3, 5, 15)]
    public void Totals(int quantity, int price, int expected, OrderService sut)
    {
        sut.Create(quantity, price).Total.Should().Be(expected);
    }
    #endregion

    #region migrate-from-dependencymodules-xunit-module-attribute-after
    [VerifyTest]
    [Container<SutModule>]
    [MailModule("smtp.example.com", 25, Sender = "shop@example.com")]
    public void Reads_the_mail_settings(MailSettings settings)
    {
        settings.Should().Be(new MailSettings("smtp.example.com", 25, "shop@example.com"));
    }
    #endregion

    #region migrate-from-dependencymodules-xunit-test-info-after
    [VerifyTest]
    [Container<SutModule>]
    public void Knows_its_name(TestContext context)
    {
        (context.Method?.Name).Should().Be(nameof(Knows_its_name));
    }
    #endregion

    [VerifyTest]
    [Container<SutModule>]
    public void Takes_the_service_provider(IServiceProvider services, IOrderStore store)
    {
        services.GetService(typeof(IOrderStore)).Should().BeSameAs(store);
    }
}

#region migrate-from-dependencymodules-xunit-test-export-after
[Container<SutModule>]
[TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
public partial class FixedClockTests
{
    [VerifyTest]
    public void The_export_replaces_the_clock(OrderService sut)
    {
        sut.Create(quantity: 1, price: 1).Created.Should().Be(new DateTime(2030, 1, 1));
    }
}
#endregion

#region migrate-from-dependencymodules-xunit-constructor-after
[Container<SutModule>]
public partial class StoreTests(IOrderStore store)
{
    [VerifyTest]
    public void The_constructor_gets_a_service_of_the_test_container(OrderService sut)
    {
        var order = sut.Create(quantity: 1, price: 2);

        store.Orders.Should().Contain(order);
    }
}
#endregion
