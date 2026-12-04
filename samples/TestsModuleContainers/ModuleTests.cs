using ModulesShop;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace TestsModuleContainers;

#region module-attribute-alone
[SutModule]
public partial class CheckoutTests
{
    [VerifyTest]
    public void Saves_the_order_with_the_time_of_the_clock(OrderService sut, IOrderStore store, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 12, 1, 10, 0, 0));

        var order = sut.Create(quantity: 3, price: 4);

        order.Created.Should().Be(new DateTime(2026, 12, 1, 10, 0, 0));
        store.Orders.Should().Contain(order);
    }
}
#endregion

#region container-of-module
[Container<SutModule>]
public partial class OrderTotalTests
{
    [VerifyTest]
    public void Multiplies_the_price_by_the_quantity(OrderService sut)
    {
        sut.Create(quantity: 3, price: 7).Total.Should().Be(21);
    }

    [VerifyTest]
    [MailModule("smtp.example.com", 25)]
    public void Loads_the_module_attributes_in_scope_with_it(OrderService sut, MailSettings settings)
    {
        sut.Create(quantity: 1, price: 1).Total.Should().Be(1);
        settings.Host.Should().Be("smtp.example.com");
    }
}
#endregion

#region test-that-takes-nothing
[SutModule]
public partial class TakesNothingTests
{
    [VerifyTest]
    public void Builds_no_container(TestContext context)
    {
        context.Services.Should().BeNull();
    }

    [VerifyTest]
    public void A_service_parameter_keeps_the_container(IServiceProvider services)
    {
        services.GetService(typeof(IOrderStore)).Should().NotBeNull();
    }

    [VerifyTest]
    [SutModule]
    public void A_module_attribute_on_the_method_keeps_the_container(TestContext context)
    {
        (context.Services?.GetService(typeof(IOrderStore))).Should().NotBeNull();
    }
}
#endregion
