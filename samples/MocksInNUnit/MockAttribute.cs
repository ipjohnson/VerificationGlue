using System.Collections;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using VerificationGlue.Mocks;

#region mocks-hook-nunit
[assembly: MocksInNUnit.UnusedSetupCheck]

namespace MocksInNUnit;

/// <summary>Passes a generated mock to the parameter it marks.</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class MockAttribute : Attribute, IParameterDataSource
{
    public IEnumerable GetData(IParameterInfo parameter)
    {
        RuntimeHelpers.RunModuleConstructor(parameter.ParameterInfo.Member.Module.ModuleHandle);
        yield return MockRegistry.Create(parameter.ParameterType);
    }
}

/// <summary>Fails a test that passed when a setup on one of its mock parameters went unused.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class UnusedSetupCheckAttribute : Attribute, ITestAction
{
    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test)
    {
    }

    public void AfterTest(ITest test)
    {
        if (test.Method is { } method && TestContext.CurrentContext.Result.Outcome.Status != TestStatus.Failed)
        {
            UnusedSetups.Check(method.MethodInfo, test.Arguments);
        }
    }
}
#endregion
