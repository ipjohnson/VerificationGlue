using System.Reflection;
using System.Runtime.CompilerServices;
using VerificationGlue.Mocks;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

namespace MocksInXunit;

#region mocks-hook-xunit
/// <summary>Passes a generated mock to each parameter marked [Mock], and fails the test when one of their setups went unused.</summary>
public sealed class MockDataAttribute : DataAttribute, IBeforeAfterTestAttribute
{
    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(MethodInfo testMethod, DisposalTracker disposalTracker)
    {
        RuntimeHelpers.RunModuleConstructor(testMethod.Module.ModuleHandle);
        var arguments = testMethod.GetParameters()
            .Select(parameter => parameter.IsDefined(typeof(MockAttribute)) ? MockRegistry.Create(parameter.ParameterType) : null)
            .ToArray();
        return new([new TheoryDataRow(arguments)]);
    }

    public override bool SupportsDiscoveryEnumeration() => false;

    public void Before(MethodInfo methodUnderTest, IXunitTest test)
    {
    }

    public void After(MethodInfo methodUnderTest, IXunitTest test) =>
        UnusedSetups.Check(methodUnderTest, test.TestMethodArguments);
}
#endregion
