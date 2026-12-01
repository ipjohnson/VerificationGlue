using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VerificationGlue.Mocks;

namespace MocksInMSTest;

#region mocks-hook-mstest
/// <summary>Passes a generated mock to each parameter marked [Mock].</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MockDataAttribute : Attribute, ITestDataSource
{
    public IEnumerable<object?[]> GetData(MethodInfo methodInfo)
    {
        RuntimeHelpers.RunModuleConstructor(methodInfo.Module.ModuleHandle);
        yield return methodInfo.GetParameters()
            .Select(parameter => parameter.IsDefined(typeof(MockAttribute)) ? MockRegistry.Create(parameter.ParameterType) : null)
            .ToArray();
    }

    public string? GetDisplayName(MethodInfo methodInfo, object?[]? data) => methodInfo.Name;
}

/// <summary>A [TestMethod] that fails a passing test when a setup on one of its mock parameters went unused.</summary>
public sealed class MockTestMethodAttribute([CallerFilePath] string callerFilePath = "", [CallerLineNumber] int callerLineNumber = -1)
    : TestMethodAttribute(callerFilePath, callerLineNumber)
{
    public override async Task<TestResult[]> ExecuteAsync(ITestMethod testMethod)
    {
        var results = await base.ExecuteAsync(testMethod);
        foreach (var result in results.Where(result => result.Outcome == UnitTestOutcome.Passed))
        {
            try
            {
                UnusedSetups.Check(testMethod.MethodInfo, testMethod.Arguments);
            }
            catch (UnusedSetupException failure)
            {
                result.Outcome = UnitTestOutcome.Failed;
                result.TestFailureException = failure;
            }
        }

        return results;
    }
}
#endregion
