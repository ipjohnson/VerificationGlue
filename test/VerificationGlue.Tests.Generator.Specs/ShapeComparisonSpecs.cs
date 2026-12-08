using System.Reflection;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// Compiles the test sources of each sample and fixture project with each shape of <see cref="GeneratorHarness.Shapes"/>,
/// and compares every field of each registered <c>TestDescriptor</c> and the outcome of each test of
/// test/VerificationGlue.Tests.Fixture. "How the change is checked" in docs/design/tests.md describes the check.
/// </summary>
public class ShapeComparisonSpecs
{
    private const string Fixture = "test/VerificationGlue.Tests.Fixture";

    /// <summary>
    /// The classes that the compact shape still writes as descriptors, by project and metadata name, with the
    /// feature of a later step of Phase 5 that they use. The step that covers a feature removes its entries.
    /// </summary>
    private static readonly (string Project, string Class, string Feature)[] KnownDifferences =
    [
        ("samples/AppTestsAot/Tests", "AppTestsAot.OrderTests", "containers"),
        ("samples/FailureRecords/Orders.Tests", "Orders.Tests.OrderApiTests", "containers"),
        ("samples/MigrateFromDependencyModulesXunit/After", "MigrateFromDependencyModulesXunit.FixedClockTests", "containers"),
        ("samples/MigrateFromDependencyModulesXunit/After", "MigrateFromDependencyModulesXunit.OrderServiceTests", "containers"),
        ("samples/MigrateFromDependencyModulesXunit/After", "MigrateFromDependencyModulesXunit.StoreTests", "containers"),
        ("samples/MigrateFromWebApplicationFactory/After", "MigrateFromWebApplicationFactory.After.ClockTests", "containers"),
        ("samples/MigrateFromWebApplicationFactory/After", "MigrateFromWebApplicationFactory.After.FixedClockTests", "containers"),
        ("samples/MigrateFromWebApplicationFactory/After", "MigrateFromWebApplicationFactory.After.MaxQuantityTests", "containers"),
        ("samples/MigrateFromWebApplicationFactory/After", "MigrateFromWebApplicationFactory.After.OrderTests", "containers"),
        ("samples/MigrateFromWebApplicationFactory/After", "MigrateFromWebApplicationFactory.After.ReportTests", "containers"),
        ("samples/MigrateFromWebApplicationFactory/After", "MigrateFromWebApplicationFactory.After.StagingTests", "containers"),
        ("samples/MigrateFromWebApplicationFactory/After", "MigrateFromWebApplicationFactory.After.StoreTests", "containers"),
        ("samples/MigrateFromXunit/After", "MigrateFromXunit.PricingTests", "row sources"),
        ("samples/MigrateFromXunit/After", "MigrateFromXunit.SkippedFactTests", "skip conditions"),
        ("samples/ModulesConsumer", "ModulesConsumer.ModuleContainerTests", "containers"),
        ("samples/ModulesConsumer", "ModulesConsumer.ModuleTests", "containers"),
        ("samples/PackageConsumer", "PackageConsumer.AotContainerTests", "containers"),
        ("samples/PackageConsumer", "PackageConsumer.AotRowSourceTests", "row sources"),
        ("samples/PackageConsumer", "PackageConsumer.AotSkipTests", "skip conditions"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.AppSettingsFileTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.ClockLimitTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.ClockReportTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.ClockTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.EnvironmentTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.MaxQuantityTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.OrderTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.OwnClientTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.PriceTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.QuoteDateTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.QuoteTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.RateTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.RatesOutageTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.RealPortTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.RefundTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.ReportTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.SharedOrderTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.SharedRefundTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.StoreTests", "containers"),
        ("samples/TestsAspNetCore", "TestsAspNetCore.WatchTests", "containers"),
        ("samples/TestsContainers", "TestsContainers.CheckoutTests", "containers"),
        ("samples/TestsContainers", "TestsContainers.FixedClockTests", "containers"),
        ("samples/TestsContainers", "TestsContainers.OrderDatabaseTests", "containers"),
        ("samples/TestsContainers", "TestsContainers.OrderHistoryTests", "containers"),
        ("samples/TestsContainers", "TestsContainers.OrderServiceTests", "containers"),
        ("samples/TestsContainers", "TestsContainers.ParameterSourceTests", "containers"),
        ("samples/TestsContainers", "TestsContainers.ReportTests", "containers"),
        ("samples/TestsContainers", "TestsContainers.TaxTests", "containers"),
        ("samples/TestsDataRows", "TestsDataRows.InvoiceTests", "row sources"),
        ("samples/TestsDataRows", "TestsDataRows.PricingTests", "row sources, data sources"),
        ("samples/TestsDataRows", "TestsDataRows.WarehouseTests", "row sources"),
        ("samples/TestsDependencyInjection", "TestsDependencyInjection.CheckoutTests", "containers"),
        ("samples/TestsDependencyInjection", "TestsDependencyInjection.ClockTests", "containers"),
        ("samples/TestsDependencyInjection", "TestsDependencyInjection.OrderHistoryTests", "containers"),
        ("samples/TestsDependencyInjection", "TestsDependencyInjection.OrderServiceTests", "containers"),
        ("samples/TestsDependencyInjection", "TestsDependencyInjection.SourceOrderTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.AuditTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.ClockTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.DependencyModulesMockTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.InjectValuesTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.KeyedMockTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.ModuleArgumentTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.NamedModuleTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.OrderTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.QuietAuditTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.ReceiptTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.SharedStoreTests", "containers"),
        ("samples/TestsDependencyModules", "TestsDependencyModules.TestExportTests", "containers"),
        ("samples/TestsLifecycle", "TestsLifecycle.LifecycleTests", "containers"),
        ("samples/TestsModuleContainers", "TestsModuleContainers.CheckoutTests", "containers"),
        ("samples/TestsModuleContainers", "TestsModuleContainers.NotifierTests", "containers"),
        ("samples/TestsModuleContainers", "TestsModuleContainers.OrderTotalTests", "containers"),
        ("samples/TestsModuleContainers", "TestsModuleContainers.SharedNotifierTests", "containers"),
        ("samples/TestsModuleContainers", "TestsModuleContainers.StartupTests", "containers"),
        ("samples/TestsModuleContainers", "TestsModuleContainers.TakesNothingTests", "containers"),
        ("samples/TestsModuleContainersRuntime", "TestsModuleContainersRuntime.RuntimeModeTests", "containers"),
        ("samples/TestsMutation", "TestsMutation.ModuleTests", "containers"),
        ("samples/TestsMutation", "TestsMutation.OrderServiceTests", "containers"),
        ("samples/TestsPlaywright", "TestsPlaywright.OrderPageTests", "containers"),
        ("samples/TestsPools", "TestsPools.OrderTests", "containers"),
        ("samples/TestsRunParameters", "Shop.Tests.VatTests", "skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.AttributeTests", "skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.ContainerTests", "skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.ExportTests", "skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.FileTests", "skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.ImageTests", "containers, skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.ImportTests", "skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.LocalTests", "skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.ReportTests", "skip conditions"),
        ("samples/TestsSkipping", "TestsSkipping.SandboxTests", "skip conditions"),
        ("test/Hardening.Lifecycle.Fixture", "Lifecycle.AssemblyScoped", "containers"),
        ("test/Hardening.Lifecycle.Fixture", "Lifecycle.AssemblyScopedOther", "containers"),
        ("test/Hardening.Lifecycle.Fixture", "Lifecycle.ClassScoped", "containers"),
        ("test/Hardening.Lifecycle.Fixture", "Lifecycle.ContainerOwned", "containers"),
        ("test/Hardening.Lifecycle.Fixture", "Lifecycle.StaleState", "containers"),
        ("test/Hardening.Lifecycle.Fixture", "Lifecycle.TestScoped", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.AppEnvironmentTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.AppSettingTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.AppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.AppUserTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.ClassAppEnvironmentTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.ClassAppUserTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.ClassKestrelTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.FixtureSettingTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.HttpRecordTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.IntAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.InternalAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.InternalIvtAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.KestrelTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.LeasedAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.MainAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.NoArgsAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.NoArgsKestrelTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.NoAuthenticationAppUserTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.NoFactoryOutboundTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.OtherSharedAssemblyTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.OutboundStartTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.OutboundTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.ReturningStartTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedAppFixtureSettingTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedAppLeasedOverrideTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedAppLeasedSettingTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedAppUserTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedAssemblyTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedClassAppUserTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedClassTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedHttpRecordTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedKestrelOutboundTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedKestrelTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedNoAuthenticationAppUserTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.SharedOutboundTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.StartupAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.TaskAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.TaskIntAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.ThrowingStartTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.VoidAppTests", "containers"),
        ("test/VerificationGlue.Tests.AspNetCore.Fixture", "Fixture.WatchAppConfigurationTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.AssemblyContainerTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.AssemblyFixtureTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.AsyncSetupTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.AttemptTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.AttributeMiddlewareTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.CancelledSetupTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ClassContainerTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ClassFixtureTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ClassServiceConditionTests", "containers, skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ConstructorChoiceTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ContainerOwnedTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ContextConditionTests", "containers, skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.DisposableTests", "WriteState"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.FailingClassDisposalTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.FailingSetupTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.LazyFixtureTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ListenerOverrideTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.MultipleFailuresTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.NothingConditionTests", "containers, skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.OtherAssemblyContainerTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.OtherAssemblyFixtureTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.OtherLazyFixtureTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.OutputTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.OverrideOwnershipTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.OwnProcessTests", "row sources, skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RecordBaseStateTests", "WriteState"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RecordPlainStateTests", "WriteState"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RetriedFixtureTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RetryTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RowMetadataTests", "data sources"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RowSourceTests", "row sources, data sources"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RowTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RunParameterTests", "skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.RunnerOwnedTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ServiceConditionTests", "containers, skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SharedContainerWithoutChildOverridesTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SharedSettingsTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ShippedConditionTests", "skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SkipAndFailTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SkipAttributeClassTests", "skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SkipBeforeTheTestTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SkipTests", "row sources"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SkipWhenClassTests", "skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SkipWhenTests", "skip conditions"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SkippedClassContainerTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.SnapshotTests", "row sources, data sources"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.TestContainerTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.TestFixtureTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ThrowingConstructorSourceTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.ThrowingSourceTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.TimeLimitCleanupTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.TimeLimitHangingCleanupTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.TimeLimitSetupTests", "containers"),
        ("test/VerificationGlue.Tests.Fixture", "Fixture.UnreadSettingsTests", "containers"),
        ("test/VerificationGlue.Tests.Playwright.Fixture", "Fixture.OtherPageTests", "containers"),
        ("test/VerificationGlue.Tests.Playwright.Fixture", "Fixture.PageTests", "containers"),
        ("test/VerificationGlue.Tests.Playwright.Fixture", "Fixture.TestServerPageTests", "containers"),
    ];

    public static IEnumerable<string> Projects => ShapeProject.All.Select(project => project.Directory);

    [VerifyTest, RowSource(nameof(Projects))]
    public void Each_project_registers_the_same_descriptors_in_each_shape(string directory)
    {
        var builds = Build(directory);

        var problems = DescriptorFields.Differences(builds[0].Shape, builds[0].Descriptors(), builds[1].Shape, builds[1].Descriptors());
        var descriptorClasses = builds[1].Files
            .Where(file => file.Key.EndsWith(".Tests.g.cs", StringComparison.Ordinal) && !file.Value.Contains("TestRegistry.AddClass(", StringComparison.Ordinal))
            .Select(file => file.Key[..^".Tests.g.cs".Length])
            .ToHashSet(StringComparer.Ordinal);
        var known = KnownDifferences.Where(entry => entry.Project == directory).Select(entry => entry.Class).ToHashSet(StringComparer.Ordinal);
        problems.AddRange(descriptorClasses.Except(known).Order(StringComparer.Ordinal)
            .Select(name => $"{name}: the {builds[1].Shape} shape writes it as descriptors, and it is not a known difference"));
        problems.AddRange(known.Except(descriptorClasses).Order(StringComparer.Ordinal)
            .Select(name => $"{name}: the {builds[1].Shape} shape writes it compact now, so remove its known difference"));

        Assert.True(problems.Count == 0, $"{directory}:\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// Each project in samples and test that has a source file with <c>[VerifyTest]</c>, other than a .Specs project
    /// in test, is compared or excluded with a reason. A project in a folder of an excluded project is excluded with it.
    /// </summary>
    [VerifyTest]
    public void Compares_every_sample_and_fixture_project()
    {
        var projects = new[] { "samples", "test" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(GeneratorHarness.RepositoryRoot, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => File.ReadAllText(path).Contains("[VerifyTest", StringComparison.Ordinal))
            .Select(ProjectOf)
            .OfType<string>()
            .Where(project => !(project.StartsWith("test/", StringComparison.Ordinal) && project.EndsWith(".Specs", StringComparison.Ordinal)))
            .Where(project => !ShapeProject.Excluded.Keys.Any(excluded => project.StartsWith(excluded + "/", StringComparison.Ordinal)))
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            projects,
            ShapeProject.All.Select(project => project.Directory).Concat(ShapeProject.Excluded.Keys).Order(StringComparer.Ordinal));
    }

    [VerifyTest]
    public void Names_the_test_and_the_field_that_differ()
    {
        static object[] Descriptors(string limit, string extra) => Registrations.Descriptors(Registrations.Assembly($$"""
            using VerificationGlue.Tests;

            namespace Shop
            {
                public class OrderTests
                {
                    [VerifyTest]
                    [TimeLimit({{limit}})]
                    public void Limited() { }

                    [VerifyTest]
                    public void Plain() { }
                    {{extra}}
                }
            }
            """));

        var differences = DescriptorFields.Differences(
            "first",
            Descriptors("1000", ""),
            "second",
            Descriptors("2000", "[VerifyTest] public void Added() { }"));

        // The method's attributes differ too, because they hold the [TimeLimit].
        Assert.Contains("Shop.OrderTests.Added(): only the second shape registers it", differences);
        Assert.Contains("Shop.OrderTests.Limited(): TimeLimit is 1000 in the first shape and 2000 in the second shape", differences);
        Assert.Contains(differences, difference => difference.StartsWith("Shop.OrderTests.Limited(): CreateMethodAttributes is ", StringComparison.Ordinal));
        Assert.All(differences, difference => Assert.DoesNotContain("Shop.OrderTests.Plain()", difference, StringComparison.Ordinal));
        Assert.Equal(3, differences.Count);
    }

    [VerifyTest]
    public async Task Each_fixture_test_has_the_same_outcome_in_each_shape()
    {
        var builds = Build(Fixture);
        var descriptors = builds.Select(build => build.Descriptors()).ToArray();
        var runners = builds.Select((build, index) => build.Runner(descriptors[index])).ToArray();
        var others = descriptors[1].ToDictionary(Uid);

        var differences = new List<string>();
        foreach (var descriptor in descriptors[0])
        {
            var uid = Uid(descriptor);
            var expected = await Outcome(runners[0], descriptor);
            var actual = await Outcome(runners[1], others[uid]);
            if (expected != actual)
            {
                differences.Add($"{uid}: the {builds[0].Shape} shape gives\n{expected}\nand the {builds[1].Shape} shape gives\n{actual}");
            }
        }

        Assert.Equal(descriptors[0].Length, descriptors[1].Length);
        Assert.True(differences.Count == 0, string.Join("\n\n", differences));

        var known = KnownDifferences.Where(entry => entry.Project == Fixture).Select(entry => entry.Class).ToHashSet(StringComparer.Ordinal);
        var covered = descriptors[1].Count(descriptor => !known.Contains(((Type)descriptor.GetType().GetProperty("TestClass")!.GetValue(descriptor)!).FullName!));
        Assert.True(covered > 50, $"Only {covered} tests of the fixture are in classes that the compact shape writes.");
    }

    private static ShapeBuild[] Build(string directory)
    {
        var project = ShapeProject.All.Single(project => project.Directory == directory);
        return GeneratorHarness.Shapes.Select(shape => ShapeBuild.Compile(project, shape.Name, shape.Properties)).ToArray();
    }

    /// <summary>The directory of the nearest project file above <paramref name="path"/>, relative to the repository, or null when none is.</summary>
    private static string? ProjectOf(string path)
    {
        for (var directory = new DirectoryInfo(Path.GetDirectoryName(path)!); directory is not null && directory.FullName.Length > GeneratorHarness.RepositoryRoot.Length; directory = directory.Parent)
        {
            if (directory.EnumerateFiles("*.csproj").Any())
            {
                return Path.GetRelativePath(GeneratorHarness.RepositoryRoot, directory.FullName).Replace(Path.DirectorySeparatorChar, '/');
            }
        }

        return null;
    }

    private static string Uid(object descriptor) => (string)descriptor.GetType().GetProperty("Uid")!.GetValue(descriptor)!;

    /// <summary>The failures, skip reason, attempt and output of a run of <paramref name="descriptor"/>, without its times.</summary>
    private static async Task<string> Outcome(object runner, object descriptor)
    {
        object outcome;
        try
        {
            outcome = await ShapeBuild.RunAsync(runner, descriptor);
        }
        catch (Exception exception)
        {
            return "throws " + Failure(exception is TargetInvocationException { InnerException: { } inner } ? inner : exception);
        }

        var lines = ((IEnumerable<Exception>)outcome.GetType().GetProperty("Failures")!.GetValue(outcome)!).Select(Failure).ToList();
        foreach (var name in (string[])["SkipReason", "Attempt", "IsSuperseded", "IsStillRunning"])
        {
            lines.Add(name + ": " + DescriptorFields.Text(outcome.GetType().GetProperty(name)!.GetValue(outcome), 0));
        }

        var output = outcome.GetType().GetProperty("Output")!.GetValue(outcome)!;
        lines.Add("Output: " + output.GetType().GetProperty("Text")!.GetValue(output));
        return string.Join("\n", lines);
    }

    /// <summary>An exception and its inner exceptions as types and messages, without the stacks, which name the generated code.</summary>
    private static string Failure(Exception exception) =>
        exception.GetType().FullName + ": " + exception.Message + exception switch
        {
            AggregateException aggregate => string.Concat(aggregate.InnerExceptions.Select(inner => " [" + Failure(inner) + "]")),
            { InnerException: { } inner } => " [" + Failure(inner) + "]",
            _ => "",
        };
}
