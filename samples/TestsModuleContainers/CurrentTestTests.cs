using DependencyModules.Testing.Attributes.Interfaces;
using DependencyModules.Testing.Impl;
using Microsoft.Extensions.DependencyInjection;
using ModulesShop;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsModuleContainers;

#region current-test
[SutModule]
public partial class CurrentTestTests
{
    [VerifyTest]
    public void CurrentTest_answers_for_the_running_test(TestContext context)
    {
        Verify(ReferenceEquals(CurrentTest.Key, context));
        Verify(CurrentTest.DisplayName == context.DisplayName);
        Verify(CurrentTest.TryWriteLine("This line is in the output of the test."));
    }
}
#endregion

#region startup-sees-the-test
public sealed class StartupRecord
{
    public string? DisplayName { get; set; }
}

[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RecordStartupAttribute : Attribute, ITestServiceSetupAttribute, ITestStartupAttribute
{
    public void SetupServiceCollection(ITestMethodContext testMethod, IServiceCollection serviceCollection) =>
        serviceCollection.AddSingleton<StartupRecord>();

    public Task StartupAsync(ITestMethodContext testMethod, IServiceProvider serviceProvider)
    {
        serviceProvider.GetRequiredService<StartupRecord>().DisplayName = CurrentTest.DisplayName;
        return Task.CompletedTask;
    }
}

[SutModule]
public partial class StartupTests
{
    [VerifyTest]
    [RecordStartup]
    public void A_startup_attribute_sees_the_running_test(StartupRecord record, TestContext context)
    {
        Verify(record.DisplayName == context.DisplayName);
    }
}
#endregion
