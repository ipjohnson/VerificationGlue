using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace GenSize;

public interface IPrices { int PriceOf(string sku); }

public sealed record Order(int Id, decimal Total);

public sealed record OrderDto(int Id, decimal Total);

public sealed class S11_Fluent
{
    [VerifyTest]
    public void Checks()
    {
        var total = 3 + 4;
        total.Should().Be(7);
    }
}

public sealed class S12_Equivalent
{
    [VerifyTest]
    public void Maps()
    {
        VerifyEquivalent(new OrderDto(1, 10m), new Order(1, 10m));
    }
}

public sealed class S13_MockOf
{
    [VerifyTest]
    public void Prices()
    {
        var prices = Mock.Of<IPrices>();
        prices.PriceOf("apple").Returns(3);
        prices.PriceOf("apple").Should().Be(3);
    }
}
