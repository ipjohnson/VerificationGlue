using System.Reflection;
using DependencyModules.Runtime;
using DependencyModules.Runtime.Attributes;
using DependencyModules.Runtime.Interfaces;
using DependencyModules.Testing.Attributes;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsModuleContainers;

#region notifier-module
public interface INotifier;

[SingletonService]
public sealed class EmailNotifier : INotifier;

[SingletonService]
[IfEnvironment("Mailcatcher")]
public sealed class CapturingNotifier : INotifier;

[DependencyModule]
public partial class NotifierModule;
#endregion

#region test-environment-attribute
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TestEnvironmentAttribute(string name) : Attribute, IModuleEnvironmentProvider
{
    public IModuleEnvironment? ProvideEnvironment(MethodInfo testMethod) => new ModuleEnvironment(false, name);
}
#endregion

#region module-environment
[NotifierModule]
[TestEnvironment("Mailcatcher")]
public partial class NotifierTests
{
    [VerifyTest]
    public void The_class_environment_registers_the_gated_service(INotifier notifier, IModuleEnvironment environment)
    {
        Verify(notifier is CapturingNotifier);
        Verify(environment.EnvironmentName == "Mailcatcher");
    }

    [VerifyTest]
    [TestEnvironment("Production")]
    public void The_method_environment_wins(INotifier notifier)
    {
        Verify(notifier is EmailNotifier);
    }
}
#endregion

#region shared-default-environment
[Container<NotifierModule>(Scope = ContainerScope.Class)]
[TestEnvironment("Mailcatcher")]
public partial class SharedNotifierTests
{
    [VerifyTest]
    public void A_shared_service_comes_from_the_default_environment([Shared] INotifier notifier, IModuleEnvironment environment)
    {
        Verify(notifier is EmailNotifier);
        Verify(environment.EnvironmentName == "Mailcatcher");
    }
}
#endregion
