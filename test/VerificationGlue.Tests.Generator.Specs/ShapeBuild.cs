using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VerificationGlue.Generator;
using VerificationGlue.Mocks.Generator;
using VerificationGlue.Tests.AspNetCore.Generator;
using VerificationGlue.Tests.DependencyInjection.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>The generators a project runs besides VerificationGlue's, VerificationGlue.Mocks' and the test generator.</summary>
[Flags]
internal enum ProjectGenerators
{
    None = 0,
    DependencyInjection = 1,
    AspNetCore = 2,
    DependencyModules = 4,
}

/// <summary>
/// A sample or fixture project that has <c>[VerifyTest]</c> methods. <paramref name="Directory"/> is relative to the
/// repository and holds the project file. <paramref name="References"/> names the assemblies its project and package
/// references add besides VerificationGlue.Tests, and the build adds the assemblies they reference.
/// </summary>
internal sealed record ShapeProject(string Directory, string[] References, ProjectGenerators Generators = ProjectGenerators.None)
{
    private const string AspNetCore = "VerificationGlue.Tests.AspNetCore";
    private const string DependencyInjection = "VerificationGlue.Tests.DependencyInjection";
    private const string Playwright = "VerificationGlue.Tests.Playwright";

    /// <summary>
    /// Every sample and fixture project with <c>[VerifyTest]</c> methods: each project in samples and test with them,
    /// except the .Specs projects in test and the projects in <see cref="Excluded"/>.
    /// </summary>
    public static IReadOnlyList<ShapeProject> All { get; } =
    [
        new("samples/AppTestsAot/Tests", [AspNetCore, "AotShop"], ProjectGenerators.AspNetCore),
        new("samples/FailureRecords/Orders.Tests", [AspNetCore, "Orders", "Orders.Api"], ProjectGenerators.AspNetCore),
        new("samples/GeneratorConsumer/Specs", ["EnumNames.Generator", "VerificationGlue.Generators.Testing"]),
        new("samples/MigrateFromDependencyModulesXunit/After", ["ModulesShop", "DependencyModules.Testing"]),
        new("samples/MigrateFromWebApplicationFactory/After", [AspNetCore, "ShopApi"], ProjectGenerators.AspNetCore),
        new("samples/MigrateFromXunit/After", ["Checkout"]),
        new("samples/ModulesConsumer", [DependencyInjection, "DependencyModules.Runtime"], ProjectGenerators.DependencyInjection | ProjectGenerators.DependencyModules),
        new("samples/PackageConsumer", []),
        new("samples/TestsAspNetCore", [AspNetCore, "ShopApi", "Microsoft.Extensions.TimeProvider.Testing"], ProjectGenerators.AspNetCore),
        new("samples/TestsCi", []),
        new("samples/TestsContainers", ["Microsoft.Extensions.DependencyInjection"]),
        new("samples/TestsCulture", []),
        new("samples/TestsDataRows", []),
        new("samples/TestsDependencyInjection", [DependencyInjection], ProjectGenerators.DependencyInjection),
        new(
            "samples/TestsDependencyModules",
            [DependencyInjection, "ModulesShop", "DependencyModules.Runtime", "DependencyModules.Testing"],
            ProjectGenerators.DependencyInjection | ProjectGenerators.DependencyModules),
        new("samples/TestsFlaky", []),
        new("samples/TestsGettingStarted", []),
        new("samples/TestsLifecycle", []),
        new("samples/TestsModuleContainers", ["ModulesShop", "DependencyModules.Runtime", "DependencyModules.Testing"], ProjectGenerators.DependencyModules),
        new("samples/TestsModuleContainersRuntime", ["ModulesShop", "DependencyModules.Runtime", "Microsoft.Extensions.DependencyInjection"], ProjectGenerators.DependencyModules),
        new("samples/TestsMutation", [DependencyInjection, "MutationShop"], ProjectGenerators.DependencyInjection),
        new("samples/TestsOwnProcess", []),
        new("samples/TestsPartitions", []),
        new("samples/TestsPlaywright", [AspNetCore, Playwright, "ShopApi"], ProjectGenerators.AspNetCore),
        new("samples/TestsPools", [AspNetCore, "OrdersApi"], ProjectGenerators.AspNetCore),
        new("samples/TestsRunParameters", []),
        new("samples/TestsScheduling", []),
        new("samples/TestsSkipping", [DependencyInjection, "TestsSkippingConditions"], ProjectGenerators.DependencyInjection),
        new("samples/TestsSnapshots", []),
        new("samples/TestsTimeLimits", []),
        new("test/Hardening.Lifecycle.Fixture", []),
        new(
            "test/VerificationGlue.Tests.AspNetCore.Fixture",
            [
                AspNetCore, "FixtureShop", "AppClock", "VoidApp", "IntApp", "TaskApp", "TaskIntApp", "MainApp", "InternalApp", "InternalIvtApp",
                "StartupApp", "ThrowApp", "ReturnApp", "NoArgsApp", "AuthApp", "OutboundApp", "Microsoft.Extensions.TimeProvider.Testing",
            ],
            ProjectGenerators.AspNetCore),
        new("test/VerificationGlue.Tests.Fixture", ["FixtureLedger"]),
        new("test/VerificationGlue.Tests.Playwright.Fixture", [AspNetCore, Playwright, "PageApp"], ProjectGenerators.AspNetCore),
    ];

    /// <summary>The sample and fixture projects with <c>[VerifyTest]</c> methods that <see cref="All"/> leaves out, with the reason.</summary>
    public static IReadOnlyDictionary<string, string> Excluded { get; } = new Dictionary<string, string>
    {
        ["test/VerificationGlue.Tests.AspNetCore.SharedMock"] = "its build fails with VGT0008 on purpose",
        ["test/ColdBuild"] = "it is a benchmark, and its [VerifyTest] methods are in the text of the projects it writes and builds, including the suite folders in test/ColdBuild/Suites",
    };

    public override string ToString() => Directory;
}

/// <summary>
/// The test sources of a <see cref="ShapeProject"/> compiled with one registration shape and loaded in a load context
/// of their own. The context loads its own copy of every assembly this specs project carries, so the tests register
/// in their own <c>TestRegistry</c> and run on their own runner.
/// </summary>
internal sealed class ShapeBuild
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    /// <summary>The path of each assembly the process can load, by simple name.</summary>
    private static readonly Dictionary<string, string> Paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .GroupBy(path => Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, MetadataReference> References = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The System.Text.Json generator, which the SDK runs for every project, from the targeting pack of the running .NET.</summary>
    private static readonly Lazy<IIncrementalGenerator[]> JsonGenerators = new(LoadJsonGenerators);

    /// <summary>What the SDK's implicit usings and build/VerificationGlue.Tests.targets add to a test project.</summary>
    private const string Usings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using MockAttribute = VerificationGlue.Mocks.MockAttribute;
        global using static VerificationGlue.Tests.TrackSyntax;
        """;

    private ShapeBuild(string shape, AssemblyLoadContext context, Assembly tests, IReadOnlyDictionary<string, string> files)
    {
        Shape = shape;
        Context = context;
        Tests = tests;
        Runtime = context.LoadFromAssemblyName(new AssemblyName("VerificationGlue.Tests"));
        Files = files;
    }

    public string Shape { get; }

    /// <summary>
    /// The load context of <see cref="Tests"/>. A collectible context starts to unload when nothing references it,
    /// so the build holds it.
    /// </summary>
    public AssemblyLoadContext Context { get; }

    /// <summary>The compiled test assembly.</summary>
    public Assembly Tests { get; }

    /// <summary>The copy of VerificationGlue.Tests that <see cref="Tests"/> runs on.</summary>
    public Assembly Runtime { get; }

    /// <summary>The text of each file the test generator wrote, by hint name.</summary>
    public IReadOnlyDictionary<string, string> Files { get; }

    /// <summary>Compiles the test sources of <paramref name="project"/> with the build properties of a shape and loads them.</summary>
    public static ShapeBuild Compile(ShapeProject project, string shape, IReadOnlyDictionary<string, string> properties)
    {
        var buildProperties = new Dictionary<string, string>(properties) { ["ProjectDir"] = Path.Combine(GeneratorHarness.RepositoryRoot, project.Directory) + Path.DirectorySeparatorChar };
        var driver = GeneratorHarness.Driver(buildProperties, Generators(project.Generators))
            .RunGeneratorsAndUpdateCompilation(Input(project), out var output, out _, CancellationToken.None);
        var files = driver.GetRunResult().Results
            .Single(result => result.Generator.GetGeneratorType() == typeof(TestGenerator))
            .GeneratedSources.ToDictionary(source => source.HintName, source => source.SourceText.ToString());

        using var stream = new MemoryStream();
        var emitted = output.Emit(stream, cancellationToken: CancellationToken.None);
        var errors = emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Take(20).ToList();
        Assert.True(emitted.Success, $"{project} does not compile with the {shape} shape:\n" + string.Join("\n", errors));

        stream.Position = 0;
        var context = new IsolatedContext(project + " " + shape);
        var tests = context.LoadFromStream(stream);
        RuntimeHelpers.RunModuleConstructor(tests.ManifestModule.ModuleHandle);
        return new ShapeBuild(shape, context, tests, files);
    }

    /// <summary>The test sources of <paramref name="project"/> and its references, before the generators run.</summary>
    public static CSharpCompilation Input(ShapeProject project)
    {
        var directory = Path.Combine(GeneratorHarness.RepositoryRoot, project.Directory);
        var name = Path.GetFileNameWithoutExtension(Directory.GetFiles(directory, "*.csproj").Single());
        var parseOptions = GeneratorHarness.ParseOptions.WithPreprocessorSymbols(Symbols());
        var trees = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(directory, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Order(StringComparer.Ordinal)
            .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), parseOptions, path))
            .Append(CSharpSyntaxTree.ParseText(Usings, parseOptions, Path.Combine(directory, "obj", "GlobalUsings.g.cs")))
            .ToList();
        return CSharpCompilation.Create(
            name,
            trees,
            ReferencesOf(["VerificationGlue.Tests", "VerificationGlue", "VerificationGlue.Mocks", .. project.References]),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    /// <summary>
    /// The <c>TestDescriptor</c> of each registered test, after discovery has replaced each test with data
    /// sources by its rows, in registration order.
    /// </summary>
    public object[] Descriptors()
    {
        var tests = Type("TestRegistry").GetProperty("Tests", Members)!.GetValue(null)!;
        var task = (Task)Type("RowExpansion").GetMethod("ExpandAsync", Members)!.Invoke(null, [tests, CancellationToken.None])!;
        task.GetAwaiter().GetResult();
        return ((System.Collections.IEnumerable)task.GetType().GetProperty("Result")!.GetValue(task)!).Cast<object>().ToArray();
    }

    /// <summary>A <c>TestRunner</c> for <paramref name="descriptors"/>, as <see cref="Registrations.CreateRunner"/> creates one.</summary>
    public object Runner(object[] descriptors)
    {
        var selected = Array.CreateInstance(Type("TestDescriptor"), descriptors.Length);
        Array.Copy(descriptors, selected, descriptors.Length);
        var leftRunning = Activator.CreateInstance(Type("LeftRunningTasks"), nonPublic: true)!;
        return Activator.CreateInstance(
            Type("TestRunner"),
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            [selected, Path.GetTempPath(), leftRunning, CancellationToken.None],
            null)!;
    }

    /// <summary>Runs <paramref name="descriptor"/> on <paramref name="runner"/> and returns its <c>TestOutcome</c>.</summary>
    public static async Task<object> RunAsync(object runner, object descriptor)
    {
        var task = (Task)runner.GetType().GetMethod("RunAsync", Members)!.Invoke(runner, [descriptor])!;
        await task;
        return task.GetType().GetProperty("Result")!.GetValue(task)!;
    }

    private Type Type(string name) => Runtime.GetType("VerificationGlue.Tests." + name, throwOnError: true)!;

    /// <summary>The symbols the SDK defines for the running framework and the configuration of this build.</summary>
    private static IEnumerable<string> Symbols()
    {
        var major = Environment.Version.Major;
        string[] configuration =
#if DEBUG
            ["DEBUG"];
#else
            ["RELEASE"];
#endif
        return ["TRACE", "NET", "NETCOREAPP", $"NET{major}_0", .. Enumerable.Range(5, major - 4).Select(version => $"NET{version}_0_OR_GREATER"), .. configuration];
    }

    public static IIncrementalGenerator[] Generators(ProjectGenerators generators) =>
    [
        .. JsonGenerators.Value,
        new VerificationGlueGenerator(),
        new MockGenerator(),
        new TestGenerator(),
        .. generators.HasFlag(ProjectGenerators.DependencyInjection) ? [new ConfigureGenerator()] : Array.Empty<IIncrementalGenerator>(),
        .. generators.HasFlag(ProjectGenerators.AspNetCore) ? [new EntryGenerator()] : Array.Empty<IIncrementalGenerator>(),
        .. generators.HasFlag(ProjectGenerators.DependencyModules) ? DependencyModulesSpecs.DependencyModulesGenerators.Value : [],
    ];

    /// <summary>
    /// The framework assemblies, the assemblies named in <paramref name="roots"/> and every assembly of this build
    /// that they reference, directly or through another.
    /// </summary>
    private static List<MetadataReference> ReferencesOf(IEnumerable<string> roots)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<string>(roots);
        foreach (var root in pending)
        {
            Assert.True(Paths.ContainsKey(root), $"This specs project does not carry {root}.");
        }

        while (pending.TryDequeue(out var name))
        {
            if (Paths.TryGetValue(name, out var path) && IsLocal(path) && names.Add(name))
            {
                using var reader = new PEReader(File.OpenRead(path));
                var metadata = reader.GetMetadataReader();
                foreach (var handle in metadata.AssemblyReferences)
                {
                    pending.Enqueue(metadata.GetString(metadata.GetAssemblyReference(handle).Name));
                }
            }
        }

        lock (References)
        {
            return Paths
                .Where(pair => !IsLocal(pair.Value) || names.Contains(pair.Key))
                .Select(pair => References.TryGetValue(pair.Value, out var reference)
                    ? reference
                    : References[pair.Value] = MetadataReference.CreateFromFile(pair.Value))
                .ToList();
        }
    }

    /// <summary>
    /// The generators of System.Text.Json.SourceGeneration.dll in packs/Microsoft.NETCore.App.Ref of the dotnet
    /// directory that runs this process: the pack of the running version, or else the newest of its major version.
    /// </summary>
    private static IIncrementalGenerator[] LoadJsonGenerators()
    {
        var runtime = new DirectoryInfo(Path.GetDirectoryName(typeof(object).Assembly.Location)!);
        var packs = new DirectoryInfo(Path.Combine(runtime.Parent!.Parent!.Parent!.FullName, "packs", "Microsoft.NETCore.App.Ref"));
        var pack = packs.EnumerateDirectories().FirstOrDefault(directory => directory.Name == runtime.Name)
            ?? packs.EnumerateDirectories($"{Environment.Version.Major}.*")
                .Where(directory => Version.TryParse(directory.Name, out _))
                .MaxBy(directory => Version.Parse(directory.Name));
        Assert.True(pack is not null, $"No targeting pack for .NET {Environment.Version} in {packs.FullName}.");

        var generators = Assembly.LoadFrom(Path.Combine(pack.FullName, "analyzers", "dotnet", "cs", "System.Text.Json.SourceGeneration.dll")).GetTypes()
            .Where(type => type is { IsAbstract: false } && typeof(IIncrementalGenerator).IsAssignableFrom(type) && type.IsDefined(typeof(GeneratorAttribute), false))
            .Select(type => (IIncrementalGenerator)Activator.CreateInstance(type)!)
            .ToArray();
        Assert.NotEmpty(generators);
        return generators;
    }

    private static bool IsLocal(string path) => path.StartsWith(AppContext.BaseDirectory, StringComparison.Ordinal);

    private sealed class IsolatedContext(string name) : AssemblyLoadContext(name, isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name is { } simple && Paths.TryGetValue(simple, out var path) && IsLocal(path) ? LoadFromAssemblyPath(path) : null;
    }
}
