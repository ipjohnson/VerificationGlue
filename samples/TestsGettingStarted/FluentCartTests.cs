#region fluent-using
using VerificationGlue.Fluent;
#endregion
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace TestsGettingStarted;

/// <summary>The passing fluent checks in docs/guide/fluent-checks.md.</summary>
public class FluentCartTests
{
    [VerifyTest]
    public void Checks_values()
    {
        var prices = Mock.Of<IPrices>();
        prices.PriceOf("apple").Returns(3);
        var cart = new Cart(prices);
        cart.Add("apple", 2);

        #region fluent-values
        cart.Total.Should().Be(6, "two apples cost 3 each");
        cart.Total.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(10);
        (cart.Total / 4.0).Should().BeApproximately(1.5, 0.01);
        cart.Should().NotBeNull();
        #endregion
    }

    [VerifyTest]
    public void Checks_strings()
    {
        #region fluent-strings
        var sku = "apple-7";
        sku.Should().StartWith("apple").And.EndWith("-7").And.HaveLength(7);
        sku.Should().Contain("le-").And.NotContain(" ");
        #endregion
    }

    [VerifyTest]
    public void Checks_collections()
    {
        #region fluent-collections
        List<string> skus = ["apple", "pear"];
        skus.Should().HaveCount(2).And.Contain("pear").And.Equal(["apple", "pear"]);
        skus.Where(sku => sku.StartsWith('p')).Should().ContainSingle().Which.Should().Be("pear");

        var stock = new Dictionary<string, int> { ["apple"] = 4 };
        stock.Should().ContainKey("apple").And.NotContainKey("plum");
        #endregion
    }

    [VerifyTest]
    public void Checks_types()
    {
        #region fluent-types
        object prices = Mock.Of<IPrices>();
        prices.Should().BeAssignableTo<IPrices>().Which.PriceOf("apple").Should().Be(0);
        #endregion
    }

    [VerifyTest]
    public async Task Checks_exceptions()
    {
        var cart = new Cart(Mock.Of<IPrices>());

        #region fluent-exceptions
        Action add = () => cart.Add(null!, 1);
        add.Should().NotThrow();

        Action parse = () => int.Parse("seven");
        parse.Should().Throw<FormatException>().WithMessage("*seven*");

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Func<Task> checkout = () => cart.CheckoutAsync(cancelled.Token);
        await checkout.Should().ThrowAsync<OperationCanceledException>();
        #endregion
    }
}
