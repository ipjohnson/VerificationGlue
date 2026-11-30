using DependencyModules.xUnit.Attributes;
using ModulesShop;
using VerificationGlue.Mocks;
using Xunit;
using MockAttribute = DependencyModules.Testing.Attributes.MockAttribute;

#region mocks-support-dependency-modules
[assembly: VerificationGlueMockSupport]
#endregion

namespace MocksInDependencyModulesXunit;

public class OrderServiceTests
{
    #region mocks-in-dependency-modules-xunit
    [ModuleTest(typeof(SutModule))]
    public void Create_stamps_the_order_with_the_clock([Mock] IClock clock, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 11, 30));

        Assert.Equal(new DateTime(2026, 11, 30), sut.Create(quantity: 1, price: 1).Created);
    }
    #endregion

    [ModuleTest(typeof(SutModule))]
    public void The_parameter_is_a_generated_mock([Mock] IClock clock, IClock resolved)
    {
        Assert.IsAssignableFrom<IMock>(clock);
        Assert.Same(clock, resolved);
    }
}
