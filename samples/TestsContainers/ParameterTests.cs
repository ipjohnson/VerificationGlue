using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace TestsContainers;

#region tests-parameter-provider
/// <summary>Supplies the string parameters of the tests, or of the parameter, it is placed on.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Parameter)]
public sealed class SettingAttribute(string value) : Attribute, ITestParameterProvider
{
    public bool TryProvide(TestContext context, TestParameter parameter, out object? provided)
    {
        provided = parameter.Type == typeof(string) ? value : null;
        return provided is not null;
    }
}
#endregion

#region tests-parameter-sources
[Container<ShopBootstrap>]
[Setting("eu")]
public partial class ParameterSourceTests
{
    [VerifyTest]
    public void Takes_a_value_from_each_source(
        string region,
        [Setting("eur")] string currency,
        [Mock] IClock clock,
        OrderService sut,
        TestContext context,
        int quantity = 3)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var order = sut.Create(quantity, price: 4);

        region.Should().Be("eu");
        currency.Should().Be("eur");
        order.Created.Should().Be(clock.Now);
        order.Total.Should().Be(12);
        context.Uid.Should().StartWith("TestsContainers.ParameterSourceTests.");
    }
}
#endregion

#region tests-constructor-parameters
[Container<ShopBootstrap>]
public sealed partial class CheckoutTests([Mock] IClock clock, OrderService sut)
{
    [VerifyTest]
    public void Constructor_and_method_share_one_mock([Mock] IClock sameClock)
    {
        sameClock.Now.Returns(new DateTime(2026, 11, 17));

        clock.Should().BeSameAs(sameClock);
        sut.Create(quantity: 1, price: 1).Created.Should().Be(new DateTime(2026, 11, 17));
    }
}
#endregion

#region tests-class-under-test
public partial class OrderServiceTests
{
    [VerifyTest]
    public void Creates_an_order_with_the_mocks([Mock] IClock clock, [Mock] IOrderStore store, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 12, 1));

        var order = sut.Create(quantity: 2, price: 5);

        order.Created.Should().Be(new DateTime(2026, 12, 1));
        store.Received().Save(order);
    }
}
#endregion
