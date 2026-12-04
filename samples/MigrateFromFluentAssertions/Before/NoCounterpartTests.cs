using FluentAssertions;
using FluentAssertions.Execution;
using Store;
using Xunit;

namespace MigrateFromFluentAssertions;

public class NoCounterpartTests
{
    private static readonly DateTime Placed = new(2026, 12, 1, 9, 0, 0);

    private readonly Order _order = new(7, 40, [10, 30], "express") { PlacedAt = Placed.AddMilliseconds(400) };

    [Fact]
    public void Equivalence()
    {
        #region fluentassertions-equivalent-before
        _order.Should().BeEquivalentTo(new { Id = 7, Total = 40, Shipping = "express" });
        #endregion
    }

    [Fact]
    public void Predicates()
    {
        #region fluentassertions-predicates-before
        _order.Lines.Should().OnlyContain(line => line > 0);
        _order.Lines.Should().Contain(line => line > 20);
        _order.Lines.Should().AllSatisfy(line => line.Should().BeGreaterThan(0));
        _order.Total.Should().Match(total => total % 10 == 0);
        #endregion
    }

    [Fact]
    public void Several_at_once()
    {
        #region fluentassertions-scope-before
        using (new AssertionScope())
        {
            _order.Total.Should().Be(40);
            _order.Shipping.Should().Be("express");
        }
        #endregion
    }

    [Fact]
    public void Dates()
    {
        #region fluentassertions-dates-before
        _order.PlacedAt.Should().BeCloseTo(Placed, TimeSpan.FromSeconds(1));
        _order.PlacedAt.Should().BeAfter(Placed.AddDays(-1));
        #endregion
    }

    [Fact]
    public void Ignoring_case()
    {
        #region fluentassertions-case-before
        _order.Shipping.Should().BeEquivalentTo("EXPRESS");
        _order.Shipping.Should().StartWithEquivalentOf("EXP");
        #endregion
    }
}
