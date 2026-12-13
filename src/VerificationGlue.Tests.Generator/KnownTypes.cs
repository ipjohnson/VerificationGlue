using CSharpAuthor;

namespace VerificationGlue.Tests.Generator;

internal static class KnownTypes
{
    public const string TestsNamespace = "VerificationGlue.Tests";
    public const string VerifyTestAttribute = "VerificationGlue.Tests.VerifyTestAttribute";
    public const string ITestAttribute = "VerificationGlue.Tests.ITestAttribute";
    public const string GeneratedNamespace = "VerificationGlue.Tests.Generated";
    public const string ContainerAttribute = "VerificationGlue.Tests.ContainerAttribute";
    public const string ScheduleGroupAttribute = "VerificationGlue.Tests.ScheduleGroupAttribute";
    public const string ResourceAttribute = "VerificationGlue.Tests.ResourceAttribute";
    public const string NotInParallelAttribute = "VerificationGlue.Tests.NotInParallelAttribute";
    public const string RunAfterAttribute = "VerificationGlue.Tests.RunAfterAttribute";
    public const string RunClassTestsOneAtATimeAttribute = "VerificationGlue.Tests.RunClassTestsOneAtATimeAttribute";
    public const string TraitAttribute = "VerificationGlue.Tests.TraitAttribute";
    public const string ExplicitAttribute = "VerificationGlue.Tests.ExplicitAttribute";
    public const string OwnProcessAttribute = "VerificationGlue.Tests.OwnProcessAttribute";
    public const string AllowNoChecksAttribute = "VerificationGlue.Tests.AllowNoChecksAttribute";
    public const string IOwnProcessMiddleware = "VerificationGlue.Tests.IOwnProcessMiddleware";
    public const string TimeLimitAttribute = "VerificationGlue.Tests.TimeLimitAttribute";
    public const string RetryAttribute = "VerificationGlue.Tests.RetryAttribute";
    public const string RepeatAttribute = "VerificationGlue.Tests.RepeatAttribute";
    public const string PoolAttribute = "VerificationGlue.Tests.PoolAttribute<T>";
    public const string LeaseAttribute = "VerificationGlue.Tests.LeaseAttribute<T>";
    public const string ISupportsChildOverrides = "VerificationGlue.Tests.ISupportsChildOverrides";
    public const string ITestContainerBootstrap = "VerificationGlue.Tests.ITestContainerBootstrap";
    public const string RowAttribute = "VerificationGlue.Tests.RowAttribute";
    public const string ValuesAttribute = "VerificationGlue.Tests.ValuesAttribute";
    public const string RowSourceAttribute = "VerificationGlue.Tests.RowSourceAttribute";
    public const string ITestDataSource = "VerificationGlue.Tests.ITestDataSource";
    public const string InvalidDataAttribute = "VerificationGlue.Tests.InvalidDataAttribute";
    public const string InvalidDataDefaultsAttribute = "VerificationGlue.Tests.InvalidDataDefaultsAttribute";
    public const string NameFormatterAttribute = "VerificationGlue.Tests.NameFormatterAttribute";
    public const string DefaultNameFormatter = "global::VerificationGlue.Tests.DefaultNameFormatter";
    public const string SkipAttribute = "VerificationGlue.Tests.SkipAttribute";
    public const string Skip = "VerificationGlue.Tests.Skip";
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
    public static readonly ITypeDefinition TestClassInfo = TypeDefinition.Get("VerificationGlue.Tests", "TestClassInfo");
    public static readonly ITypeDefinition TestMethodInfo = TypeDefinition.Get("VerificationGlue.Tests", "TestMethodInfo");
    public static readonly ITypeDefinition TestParameterInfo = TypeDefinition.Get("VerificationGlue.Tests", "TestParameterInfo");
    public static readonly ITypeDefinition TestRowInfo = TypeDefinition.Get("VerificationGlue.Tests", "TestRowInfo");
    public static readonly ITypeDefinition TestClassRowInfo = TypeDefinition.Get("VerificationGlue.Tests", "TestClassRowInfo");
    public static readonly ITypeDefinition TestParameterFlags = TypeDefinition.Get(TypeDefinitionEnum.EnumDefinition, "VerificationGlue.Tests", "TestParameterFlags");
    public static readonly ITypeDefinition TestReturn = TypeDefinition.Get(TypeDefinitionEnum.EnumDefinition, "VerificationGlue.Tests", "TestReturn");
    public static readonly ITypeDefinition TestSettings = TypeDefinition.Get("VerificationGlue.Tests", "TestSettings");
    public static readonly ITypeDefinition TestSchedule = TypeDefinition.Get("VerificationGlue.Tests", "TestSchedule");
    public static readonly ITypeDefinition TestAttempts = TypeDefinition.Get("VerificationGlue.Tests", "TestAttempts");
    public static readonly ITypeDefinition TestClassHooks = TypeDefinition.Get("VerificationGlue.Tests", "TestClassHooks");
    public static readonly ITypeDefinition TestNameContext = TypeDefinition.Get("VerificationGlue.Tests", "TestNameContext");
    public static readonly ITypeDefinition TestLease = TypeDefinition.Get("VerificationGlue.Tests", "TestLease");
    public static readonly ITypeDefinition TestContainerBinding = TypeDefinition.Get("VerificationGlue.Tests", "TestContainerBinding");
    public static readonly ITypeDefinition TestRuntime = TypeDefinition.Get("VerificationGlue.Tests", "TestRuntime");

    /// <summary>The metadata name of <c>[Generate]</c>, whose parameters the runner supplies from their generated plans.</summary>
    public const string GenerateAttribute = "VerificationGlue.Data.GenerateAttribute";
    public static readonly ITypeDefinition TestDataSources = TypeDefinition.Get("VerificationGlue.Tests", "TestDataSources");
    public static readonly ITypeDefinition Attribute = TypeDefinition.Get("System", "Attribute");
    public static readonly ITypeDefinition ModuleInitializerAttribute = TypeDefinition.Get("System.Runtime.CompilerServices", "ModuleInitializerAttribute");

    // The DependencyModules container files.
    public static readonly ITypeDefinition ITestContainer = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "VerificationGlue.Tests", "ITestContainer");
    public static readonly ITypeDefinition TestContainerContext = TypeDefinition.Get("VerificationGlue.Tests", "TestContainerContext");
    public static readonly ITypeDefinition ContainerAttributeType = TypeDefinition.Get("VerificationGlue.Tests", "ContainerAttribute");
    public static readonly ITypeDefinition ITestOutputType = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "VerificationGlue.Tests", "ITestOutput");
    public static readonly ITypeDefinition IServiceProvider = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "System", "IServiceProvider");
    public static readonly ITypeDefinition Exception = TypeDefinition.Get("System", "Exception");
    public static readonly ITypeDefinition CancellationTokenType = TypeDefinition.Get("System.Threading", "CancellationToken");
    public static readonly ITypeDefinition ValueTask = TypeDefinition.Get("System.Threading.Tasks", "ValueTask");
    public static readonly ITypeDefinition Assembly = TypeDefinition.Get("System.Reflection", "Assembly");
    public static readonly ITypeDefinition ParameterInfo = TypeDefinition.Get("System.Reflection", "ParameterInfo");
    public static readonly ITypeDefinition ServiceProvider = TypeDefinition.Get("Microsoft.Extensions.DependencyInjection", "ServiceProvider");
    public static readonly ITypeDefinition ServiceCollection = TypeDefinition.Get("Microsoft.Extensions.DependencyInjection", "ServiceCollection");
    public static readonly ITypeDefinition ServiceCollectionServiceExtensions = TypeDefinition.Get("Microsoft.Extensions.DependencyInjection", "ServiceCollectionServiceExtensions");
    public static readonly ITypeDefinition ServiceCollectionContainerBuilderExtensionsType = TypeDefinition.Get("Microsoft.Extensions.DependencyInjection", "ServiceCollectionContainerBuilderExtensions");
    public static readonly ITypeDefinition IKeyedServiceProvider = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "Microsoft.Extensions.DependencyInjection", "IKeyedServiceProvider");
    public static readonly ITypeDefinition IDependencyModuleType = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "DependencyModules.Runtime.Interfaces", "IDependencyModule");
    public static readonly ITypeDefinition IDependencyModuleProviderType = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "DependencyModules.Runtime.Interfaces", "IDependencyModuleProvider");
    public static readonly ITypeDefinition IModuleEnvironment = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "DependencyModules.Runtime.Interfaces", "IModuleEnvironment");
    public static readonly ITypeDefinition IModuleEnvironmentProviderType = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "DependencyModules.Runtime.Interfaces", "IModuleEnvironmentProvider");
    public static readonly ITypeDefinition ModuleServiceCollectionExtensions = TypeDefinition.Get("DependencyModules.Runtime", "ServiceCollectionExtensions");
    public static readonly ITypeDefinition CurrentTest = TypeDefinition.Get("DependencyModules.Testing.Impl", "CurrentTest");
    public static readonly ITypeDefinition ModuleTestContainer = TypeDefinition.Get("DependencyModules.Testing.Impl", "ModuleTestContainer");
    public static readonly ITypeDefinition ModuleTestCompositionType = TypeDefinition.Get("DependencyModules.Testing.Impl", "ModuleTestComposition");
    public static readonly ITypeDefinition TestServiceOverride = TypeDefinition.Get("DependencyModules.Testing.Impl", "TestServiceOverride");
    public static readonly ITypeDefinition TestMethodContext = TypeDefinition.Get("DependencyModules.Testing.Impl", "TestMethodContext");
    public static readonly ITypeDefinition ITestParameterValueProvider = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, TestingInterfacesNamespace, "ITestParameterValueProvider");
    public static readonly ITypeDefinition ICurrentTestProvider = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, TestingInterfacesNamespace, "ICurrentTestProvider");
}
