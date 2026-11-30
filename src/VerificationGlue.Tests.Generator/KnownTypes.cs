using CSharpAuthor;

namespace VerificationGlue.Tests.Generator;

internal static class KnownTypes
{
    public const string VerifyTestAttribute = "VerificationGlue.Tests.VerifyTestAttribute";
    public const string GeneratedNamespace = "VerificationGlue.Tests.Generated";
    public const string ContainerAttribute = "VerificationGlue.Tests.ContainerAttribute";
    public const string ScheduleGroupAttribute = "VerificationGlue.Tests.ScheduleGroupAttribute";
    public const string ResourceAttribute = "VerificationGlue.Tests.ResourceAttribute";
    public const string RunAfterAttribute = "VerificationGlue.Tests.RunAfterAttribute";
    public const string TraitAttribute = "VerificationGlue.Tests.TraitAttribute";
    public const string ISupportsChildOverrides = "VerificationGlue.Tests.ISupportsChildOverrides";
    public const string ITestContainerBootstrap = "VerificationGlue.Tests.ITestContainerBootstrap";
    public const string RowAttribute = "VerificationGlue.Tests.RowAttribute";
    public const string RowSourceAttribute = "VerificationGlue.Tests.RowSourceAttribute";
    public const string ITestDataSource = "VerificationGlue.Tests.ITestDataSource";
    public const string NameFormatterAttribute = "VerificationGlue.Tests.NameFormatterAttribute";
    public const string DefaultNameFormatter = "global::VerificationGlue.Tests.DefaultNameFormatter";
    public const string SkipAttribute = "VerificationGlue.Tests.SkipAttribute";
    public const string SkipWhenAttribute = "VerificationGlue.Tests.SkipWhenAttribute";
    public const string Not = "VerificationGlue.Tests.Not";
    public const string ISkipCondition = "VerificationGlue.Tests.ISkipCondition";
    public const string IAsyncSkipCondition = "VerificationGlue.Tests.IAsyncSkipCondition";
    public const string CancellationToken = "System.Threading.CancellationToken";
    public const string TestContext = "VerificationGlue.Tests.TestContext";
    public const string ITestOutput = "VerificationGlue.Tests.ITestOutput";
    public const string FromKeyedServicesAttribute = "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute";
    public const string ServiceCollectionNamespace = "VerificationGlue.Tests.DependencyInjection";
    public const string ServiceCollectionAttribute = "ServiceCollectionAttribute";
    public const string DependencyModulesRuntime = "DependencyModules.Runtime";
    public const string IDependencyModule = "DependencyModules.Runtime.Interfaces.IDependencyModule";
    public const string IDependencyModuleProvider = "DependencyModules.Runtime.Interfaces.IDependencyModuleProvider";
    public const string IModuleEnvironmentProvider = "DependencyModules.Runtime.Interfaces.IModuleEnvironmentProvider";
    public const string DependencyModuleAttribute = "DependencyModules.Runtime.Attributes.DependencyModuleAttribute";
    public const string ModuleTestComposition = "DependencyModules.Testing.Impl.ModuleTestComposition";
    public const string TestExportAttribute = "DependencyModules.Testing.Attributes.TestExportAttribute";
    public const string TestingInterfacesNamespace = "DependencyModules.Testing.Attributes.Interfaces";
    public const string ServiceCollectionContainerBuilderExtensions ="Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions";

    public static readonly ITypeDefinition TestParameter = TypeDefinition.Get("VerificationGlue.Tests", "TestParameter");
    public static readonly ITypeDefinition Mock = TypeDefinition.Get("VerificationGlue.Mocks", "Mock");

    public static readonly ITypeDefinition TestContextType = TypeDefinition.Get("VerificationGlue.Tests", "TestContext");
    public static readonly ITypeDefinition ISkipConditionType = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "VerificationGlue.Tests", "ISkipCondition");
    public static readonly ITypeDefinition IAsyncSkipConditionType = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "VerificationGlue.Tests", "IAsyncSkipCondition");
    public static readonly ITypeDefinition TestSkipCondition = TypeDefinition.Get("VerificationGlue.Tests", "TestSkipCondition");
    public static readonly ITypeDefinition SkipConditionLevel = TypeDefinition.Get(TypeDefinitionEnum.EnumDefinition, "VerificationGlue.Tests", "SkipConditionLevel");
    public static readonly ITypeDefinition TestRegistry = TypeDefinition.Get("VerificationGlue.Tests", "TestRegistry");
    public static readonly ITypeDefinition TestDescriptor = TypeDefinition.Get("VerificationGlue.Tests", "TestDescriptor");
    public static readonly ITypeDefinition TestContainerBinding = TypeDefinition.Get("VerificationGlue.Tests", "TestContainerBinding");
    public static readonly ITypeDefinition TestRuntime = TypeDefinition.Get("VerificationGlue.Tests", "TestRuntime");
    public static readonly ITypeDefinition TestDataSources = TypeDefinition.Get("VerificationGlue.Tests", "TestDataSources");
    public static readonly ITypeDefinition Attribute = TypeDefinition.Get("System", "Attribute");
    public static readonly ITypeDefinition ModuleInitializerAttribute = TypeDefinition.Get("System.Runtime.CompilerServices", "ModuleInitializerAttribute");
}
