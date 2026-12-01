using TUnit.Core.Interfaces;
using VerificationGlue.Mocks;

namespace MocksInTUnit;

#region mocks-hook-tunit
/// <summary>Passes a generated mock to each parameter of the test, and fails the test when one of their setups went unused.</summary>
public sealed class MockDataAttribute : UntypedDataSourceGeneratorAttribute, ITestEndEventReceiver
{
    protected override IEnumerable<Func<object?[]?>> GenerateDataSources(DataGeneratorMetadata dataGeneratorMetadata)
    {
        yield return () => dataGeneratorMetadata.MembersToGenerate
            .OfType<ParameterMetadata>()
            .Select(parameter => (object?)MockRegistry.Create(parameter.Type))
            .ToArray();
    }

    public ValueTask OnTestEnd(TestContext context)
    {
        var test = context.Metadata.TestDetails;
        if (context.Execution.Result?.State == TestState.Passed)
        {
            var parameterTypes = test.MethodMetadata.Parameters.Select(parameter => parameter.Type).ToArray();
            UnusedSetups.Check(test.MethodMetadata.Type.GetMethod(test.MethodName, parameterTypes)!, test.TestMethodArguments);
        }

        return default;
    }
}
#endregion
