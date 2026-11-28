using DependencyModules.NSubstitute;
using DependencyModules.Testing.Attributes;
using DependencyModules.xUnit.Attributes;
using DependencyModules.xUnit.Impl;
using ModulesShop;
using NSubstitute;
using Xunit;

#region migrate-from-dependencymodules-xunit-mock-support-before
[assembly: NSubstituteSupport]
#endregion

namespace MigrateFromDependencyModulesXunit;

public sealed class FixedClock : IClock
{
    public DateTime Now => new(2030, 1, 1);
}

public class OrderServiceTests
{
    #region migrate-from-dependencymodules-xunit-module-test-before
    [ModuleTest(typeof(SutModule))]
    public void Create_saves_the_order(OrderService sut, IOrderStore store)
    {
        var order = sut.Create(quantity: 2, price: 10);

        Assert.Contains(order, store.Orders);
    }
    #endregion

    #region migrate-from-dependencymodules-xunit-mock-before
    [ModuleTest(typeof(SutModule))]
    public void Create_stamps_the_order_with_the_clock([Mock] IClock clock, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        Assert.Equal(new DateTime(2026, 11, 17), sut.Create(quantity: 1, price: 1).Created);
    }
    #endregion

    #region migrate-from-dependencymodules-xunit-rows-before
    [ModuleTest(typeof(SutModule))]
    [InlineData(2, 10, 20)]
    [InlineData(3, 5, 15)]
    public void Totals(int quantity, int price, int expected, OrderService sut)
    {
        Assert.Equal(expected, sut.Create(quantity, price).Total);
    }
    #endregion

    #region migrate-from-dependencymodules-xunit-module-attribute-before
    [ModuleTest(typeof(SutModule))]
    [MailModule("smtp.example.com", 25, Sender = "shop@example.com")]
    public void Reads_the_mail_settings(MailSettings settings)
    {
        Assert.Equal(new MailSettings("smtp.example.com", 25, "shop@example.com"), settings);
    }
    #endregion

    #region migrate-from-dependencymodules-xunit-test-info-before
    [ModuleTest(typeof(SutModule))]
    public void Knows_its_name(ITestCaseInfo info)
    {
        Assert.Equal(nameof(Knows_its_name), info.TestMethod.MethodName);
    }
    #endregion
}

#region migrate-from-dependencymodules-xunit-test-export-before
[TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
public class FixedClockTests
{
    [ModuleTest(typeof(SutModule))]
    public void The_export_replaces_the_clock(OrderService sut)
    {
        Assert.Equal(new DateTime(2030, 1, 1), sut.Create(quantity: 1, price: 1).Created);
    }
}
#endregion
