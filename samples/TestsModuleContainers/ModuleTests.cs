using ModulesShop;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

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

        Verify(order.Created == new DateTime(2026, 12, 1, 10, 0, 0));
        Verify(store.Orders.Contains(order));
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
        Verify(sut.Create(quantity: 3, price: 7).Total == 21);
    }

    [VerifyTest]
    [MailModule("smtp.example.com", 25)]
    public void Loads_the_module_attributes_in_scope_with_it(OrderService sut, MailSettings settings)
    {
        Verify(sut.Create(quantity: 1, price: 1).Total == 1);
        Verify(settings.Host == "smtp.example.com");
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
        Verify(context.Services is null);
    }

    [VerifyTest]
    public void A_service_parameter_keeps_the_container(IServiceProvider services)
    {
        Verify(services.GetService(typeof(IOrderStore)) is not null);
    }

    [VerifyTest]
    [SutModule]
    public void A_module_attribute_on_the_method_keeps_the_container(TestContext context)
    {
        Verify(context.Services?.GetService(typeof(IOrderStore)) is not null);
    }
}
#endregion
