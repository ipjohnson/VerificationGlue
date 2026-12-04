using Microsoft.Extensions.DependencyInjection;
using MutationShop;
using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using VerificationGlue.Tests.DependencyInjection;
using static VerificationGlue.VerifySyntax;

namespace TestsMutation;

public sealed class ShopServices
{
    public static void Configure(IServiceCollection services)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddTransient<OrderService>();
    }
}

[ServiceCollection<ShopServices>]
public partial class OrderServiceTests
{
    [VerifyTest]
    public void Create_stamps_the_order_with_the_clock([Mock] IClock clock, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var order = sut.Create(quantity: 2, price: 10);

        order.Created.Should().Be(new DateTime(2026, 11, 17));
        order.Total.Should().Be(20);
    }

    [VerifyTest]
    public void Create_rejects_a_quantity_of_zero(OrderService sut)
    {
        Throws<ArgumentOutOfRangeException>(() => sut.Create(quantity: 0, price: 10));
    }

    [VerifyTest]
    public void Create_accepts_a_quantity_of_one(OrderService sut)
    {
        sut.Create(quantity: 1, price: 3).Total.Should().Be(3);
    }

    [VerifyTest]
    public void Create_checks_the_order(OrderService sut)
    {
        Throws<VerifyException>(() => sut.Create(quantity: 2, price: -5));
    }
}
