using Store;
using VerificationGlue;
using VerificationGlue.Fluent;
using Xunit;
using static VerificationGlue.VerifySyntax;

namespace MigrateFromFluentAssertions;

public class NoCounterpartTests
{
    private static readonly DateTime Placed = new(2026, 12, 1, 9, 0, 0);

    private readonly Order _order = new(7, 40, [10, 30], "express") { PlacedAt = Placed.AddMilliseconds(400) };

    [Fact]
    public void Equivalence()
    {
        #region fluentassertions-equivalent-after
        VerifyEquivalent(_order, new { Id = 7, Total = 40, Shipping = "express" });
        #endregion
    }

    [Fact]
    public void Predicates()
    {
        #region fluentassertions-predicates-after
        Verify(_order.Lines.All(line => line > 0));
        Verify(_order.Lines.Any(line => line > 20));
        foreach (var line in _order.Lines)
        {
            line.Should().BeGreaterThan(0);
        }

        Verify(_order.Total % 10 == 0);
        #endregion
    }

    [Fact]
    public void Several_at_once()
    {
        #region fluentassertions-scope-after
        using (VerifyScope.Begin())
        {
            _order.Total.Should().Be(40);
            _order.Shipping.Should().Be("express");
        }
        #endregion
    }

    [Fact]
    public void Dates()
    {
        #region fluentassertions-dates-after
        Verify((_order.PlacedAt - Placed).Duration() <= TimeSpan.FromSeconds(1));
        Verify(_order.PlacedAt > Placed.AddDays(-1));
        #endregion
    }

    [Fact]
    public void Ignoring_case()
    {
        #region fluentassertions-case-after
        Verify(string.Equals(_order.Shipping, "EXPRESS", StringComparison.OrdinalIgnoreCase));
        Verify(_order.Shipping.StartsWith("EXP", StringComparison.OrdinalIgnoreCase));
        #endregion
    }
}
