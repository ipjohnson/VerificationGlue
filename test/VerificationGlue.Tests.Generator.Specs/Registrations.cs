using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using VerificationGlue.Generators.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>Compiles a test source with the generators, loads it, and runs its registered tests through the runner.</summary>
internal static class Registrations
{
    // A collectible context starts to unload when nothing references it, even while code of its assembly
    // runs. Each loaded assembly keeps its context here until the assembly itself is collected.
    private static readonly ConditionalWeakTable<System.Reflection.Assembly, AssemblyLoadContext> Contexts = new();

    /// <summary>
    /// The emitted tests by ID, each as a function that runs it through the runner and returns its
    /// failures.
    /// </summary>
    public static Dictionary<string, Func<Task<IReadOnlyList<Exception>>>> Load(string source, params IIncrementalGenerator[] generators) =>
        Load(source, [], generators);

    /// <summary>The same, for a source that references <paramref name="libraries"/>.</summary>
    public static Dictionary<string, Func<Task<IReadOnlyList<Exception>>>> Load(string source, IReadOnlyList<Library> libraries, params IIncrementalGenerator[] generators) =>
        Tests(Compile([("/repo/Tests/OrderTests.cs", source)], generators, libraries, []));

    /// <summary>The same, for several source files that also reference <paramref name="references"/>.</summary>
    public static Dictionary<string, Func<Task<IReadOnlyList<Exception>>>> Load(
        IEnumerable<(string Path, string Text)> sources,
        IReadOnlyList<Library> libraries,
        IReadOnlyList<MetadataReference> references,
        params IIncrementalGenerator[] generators) =>
        Tests(Compile(sources, generators, libraries, references));

    /// <summary>The same, with each test's output as well as its failures.</summary>
    public static Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string Output)>>> LoadOutcomes(
        IEnumerable<(string Path, string Text)> sources,
        IReadOnlyList<Library> libraries,
        IReadOnlyList<MetadataReference> references,
        params IIncrementalGenerator[] generators) =>
        Outcomes(Compile(sources, generators, libraries, references));

    /// <summary>The emitted tests of <paramref name="source"/> by ID, each as a function that runs it and returns its failures and its skip reason.</summary>
    public static Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string? SkipReason)>>> LoadSkips(string source) =>
        LoadSkips(Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], [], []));

    /// <summary>The registered tests of a loaded <paramref name="assembly"/> by ID, each as a function that runs it and returns its failures and its skip reason.</summary>
    public static Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string? SkipReason)>>> LoadSkips(System.Reflection.Assembly assembly)
    {
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        var runnerType = assembly.GetType("VerificationGlue.Tests.TestRunner", throwOnError: true)!;
        var descriptors = Expand(assembly);
        var selected = Array.CreateInstance(descriptorType, descriptors.Length);
        Array.Copy(descriptors, selected, descriptors.Length);
        var runner = CreateRunner(assembly, selected);
        return descriptors.ToDictionary(
            descriptor => (string)descriptorType.GetProperty("Uid")!.GetValue(descriptor)!,
            descriptor => (Func<Task<(IReadOnlyList<Exception>, string?)>>)(async () =>
            {
                var task = (Task)runnerType.GetMethod("RunAsync")!.Invoke(runner, [descriptor])!;
                await task;
                var outcome = task.GetType().GetProperty("Result")!.GetValue(task)!;
                return (
                    (IReadOnlyList<Exception>)outcome.GetType().GetProperty("Failures")!.GetValue(outcome)!,
                    (string?)outcome.GetType().GetProperty("SkipReason")!.GetValue(outcome));
            }));
    }

    /// <summary>A <c>TestRunner</c> of <paramref name="assembly"/> for <paramref name="selected"/>.</summary>
    public static object CreateRunner(System.Reflection.Assembly assembly, Array selected)
    {
        var runnerType = assembly.GetType("VerificationGlue.Tests.TestRunner", throwOnError: true)!;
        var leftRunning = Activator.CreateInstance(assembly.GetType("VerificationGlue.Tests.LeftRunningTasks", throwOnError: true)!)!;
        return Activator.CreateInstance(runnerType, [selected, Path.GetTempPath(), leftRunning, CancellationToken.None])!;
    }

    private static Dictionary<string, Func<Task<IReadOnlyList<Exception>>>> Tests(System.Reflection.Assembly assembly) =>
        Outcomes(assembly).ToDictionary(
            pair => pair.Key,
            pair => (Func<Task<IReadOnlyList<Exception>>>)(async () => (await pair.Value()).Failures));

    private static Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string Output)>>> Outcomes(System.Reflection.Assembly assembly)
    {
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        var runnerType = assembly.GetType("VerificationGlue.Tests.TestRunner", throwOnError: true)!;
        var uid = descriptorType.GetProperty("Uid")!;
        var runAsync = runnerType.GetMethod("RunAsync")!;

        var descriptors = Expand(assembly);
        var selected = Array.CreateInstance(descriptorType, descriptors.Length);
        Array.Copy(descriptors, selected, descriptors.Length);
        var runner = CreateRunner(assembly, selected);

        var tests = new Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string Output)>>>();
        foreach (var descriptor in descriptors)
        {
            tests.Add((string)uid.GetValue(descriptor)!, async () =>
            {
                var task = (Task)runAsync.Invoke(runner, [descriptor])!;
                await task;
                var outcome = task.GetType().GetProperty("Result")!.GetValue(task)!;
                var output = outcome.GetType().GetProperty("Output")!.GetValue(outcome)!;
                return (
                    (IReadOnlyList<Exception>)outcome.GetType().GetProperty("Failures")!.GetValue(outcome)!,
                    (string)output.GetType().GetProperty("Text")!.GetValue(output)!);
            });
        }

        return tests;
    }

    /// <summary>The assembly compiled from <paramref name="source"/> with the test generator, loaded and not run.</summary>
    public static System.Reflection.Assembly Assembly(string source) =>
        Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], [], []);

    /// <summary>The assembly compiled from <paramref name="source"/> with <paramref name="generators"/> only, loaded and not run.</summary>
    public static System.Reflection.Assembly Assembly(string source, IReadOnlyList<IIncrementalGenerator> generators) =>
        Compile([("/repo/Tests/OrderTests.cs", source)], [.. generators], [], []);

    /// <summary>
    /// The assembly compiled from <paramref name="sources"/> with the test generator and the build properties in
    /// <paramref name="properties"/>, loaded and not run.
    /// </summary>
    public static System.Reflection.Assembly Assembly(IEnumerable<(string Path, string Text)> sources, IReadOnlyDictionary<string, string> properties) =>
        Compile(sources, [new TestGenerator()], [], [], properties);

    /// <summary>The same, with <paramref name="generators"/> in place of the test generator alone.</summary>
    public static System.Reflection.Assembly Assembly(
        IEnumerable<(string Path, string Text)> sources,
        IReadOnlyDictionary<string, string> properties,
        IReadOnlyList<IIncrementalGenerator> generators) =>
        Compile(sources, [.. generators], [], [], properties);

    /// <summary>The same, for sources that also reference <paramref name="libraries"/> and <paramref name="references"/>.</summary>
    public static System.Reflection.Assembly Assembly(
        IEnumerable<(string Path, string Text)> sources,
        IReadOnlyDictionary<string, string> properties,
        IReadOnlyList<Library> libraries,
        IReadOnlyList<MetadataReference> references,
        IReadOnlyList<IIncrementalGenerator> generators) =>
        Compile(sources, [.. generators], libraries, references, properties);

    /// <summary>The registered tests of a loaded <paramref name="assembly"/> by ID, each as a function that runs it and returns its failures.</summary>
    public static Dictionary<string, Func<Task<IReadOnlyList<Exception>>>> Load(System.Reflection.Assembly assembly) => Tests(assembly);

    /// <summary>The registered tests of a loaded <paramref name="assembly"/> by ID, each as a function that runs it and returns its failures and its output.</summary>
    public static Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string Output)>>> LoadOutcomes(System.Reflection.Assembly assembly) =>
        Outcomes(assembly);

    /// <summary>The <c>TestDescriptor</c> of each registered test of a loaded <paramref name="assembly"/>, after discovery, in registration order.</summary>
    public static object[] Descriptors(System.Reflection.Assembly assembly) => Expand(assembly);

    /// <summary>The ID and display name of each emitted test, in registration order.</summary>
    public static (string Uid, string DisplayName)[] Names(string source)
    {
        var assembly = Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], [], []);
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        return Expand(assembly)
            .Select(descriptor => ((string)descriptorType.GetProperty("Uid")!.GetValue(descriptor)!, (string)descriptorType.GetProperty("DisplayName")!.GetValue(descriptor)!))
            .ToArray();
    }

    /// <summary>The ID of each emitted test and its traits, each as <c>Name=Value</c> and joined with <c>", "</c>, in registration order.</summary>
    public static (string Uid, string Traits)[] Traits(string source)
    {
        var assembly = Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], [], []);
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        return Expand(assembly)
            .Select(descriptor => (
                (string)descriptorType.GetProperty("Uid")!.GetValue(descriptor)!,
                string.Join(", ", ((IEnumerable<KeyValuePair<string, string>>)descriptorType.GetProperty("Traits")!.GetValue(descriptor)!).Select(trait => trait.Key + "=" + trait.Value))))
            .ToArray();
    }

    /// <summary>The ID of each emitted test and its <c>IsExplicit</c>, in registration order.</summary>
    public static (string Uid, bool IsExplicit)[] Explicit(string source)
    {
        var assembly = Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], [], []);
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        return Expand(assembly)
            .Select(descriptor => ((string)descriptorType.GetProperty("Uid")!.GetValue(descriptor)!, (bool)descriptorType.GetProperty("IsExplicit")!.GetValue(descriptor)!))
            .ToArray();
    }

    /// <summary>The ID of each emitted test and its <c>OwnProcess</c>, in registration order.</summary>
    public static (string Uid, bool OwnProcess)[] OwnProcess(string source)
    {
        var assembly = Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], [], []);
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        return Expand(assembly)
            .Select(descriptor => ((string)descriptorType.GetProperty("Uid")!.GetValue(descriptor)!, (bool)descriptorType.GetProperty("OwnProcess")!.GetValue(descriptor)!))
            .ToArray();
    }

    /// <summary>The ID of each emitted test and its <c>AllowNoChecks</c>, in registration order, under each registration shape.</summary>
    public static (string Uid, bool AllowNoChecks)[] AllowNoChecks(string source, IReadOnlyDictionary<string, string> properties, params Library[] libraries)
    {
        var assembly = Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], libraries, [], properties);
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        return Expand(assembly)
            .Select(descriptor => ((string)descriptorType.GetProperty("Uid")!.GetValue(descriptor)!, (bool)descriptorType.GetProperty("AllowNoChecks")!.GetValue(descriptor)!))
            .ToArray();
    }

    /// <summary>The ID of each emitted test with its <c>TimeLimit</c> and <c>TimeLimitSource</c>, in registration order.</summary>
    public static (string Uid, int TimeLimit, string Source)[] TimeLimits(string source)
    {
        var assembly = Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], [], []);
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        return Expand(assembly)
            .Select(descriptor => (
                (string)descriptorType.GetProperty("Uid")!.GetValue(descriptor)!,
                (int)descriptorType.GetProperty("TimeLimit")!.GetValue(descriptor)!,
                (string)descriptorType.GetProperty("TimeLimitSource")!.GetValue(descriptor)!))
            .ToArray();
    }

    /// <summary>The ID of each emitted test with its <c>Retry</c>, <c>RetryDelay</c> and <c>Repeat</c>, in registration order.</summary>
    public static (string Uid, int Retry, int RetryDelay, int Repeat)[] Attempts(string source)
    {
        var assembly = Compile([("/repo/Tests/OrderTests.cs", source)], [new TestGenerator()], [], []);
        var descriptorType = assembly.GetType("VerificationGlue.Tests.TestDescriptor", throwOnError: true)!;
        return Expand(assembly)
            .Select(descriptor => (
                (string)descriptorType.GetProperty("Uid")!.GetValue(descriptor)!,
                (int)descriptorType.GetProperty("Retry")!.GetValue(descriptor)!,
                (int)descriptorType.GetProperty("RetryDelay")!.GetValue(descriptor)!,
                (int)descriptorType.GetProperty("Repeat")!.GetValue(descriptor)!))
            .ToArray();
    }

    /// <summary>
    /// The registered tests after discovery has replaced each test with data sources by its rows, or by
    /// the failed node of its sources, in registration order.
    /// </summary>
    private static object[] Expand(System.Reflection.Assembly assembly)
    {
        var registry = assembly.GetType("VerificationGlue.Tests.TestRegistry", throwOnError: true)!;
        var expansion = assembly.GetType("VerificationGlue.Tests.RowExpansion", throwOnError: true)!;
        var tests = registry.GetProperty("Tests")!.GetValue(null)!;
        var task = (Task)expansion.GetMethod("ExpandAsync")!.Invoke(null, [tests, CancellationToken.None])!;
        task.GetAwaiter().GetResult();
        return ((System.Collections.IEnumerable)task.GetType().GetProperty("Result")!.GetValue(task)!).Cast<object>().ToArray();
    }

    private static System.Reflection.Assembly Compile(
        IEnumerable<(string Path, string Text)> sources,
        IIncrementalGenerator[] generators,
        IReadOnlyList<Library> libraries,
        IReadOnlyList<MetadataReference> references,
        IReadOnlyDictionary<string, string>? properties = null)
    {
        var input = GeneratorHarness.Compilation(sources, [.. libraries.Select(library => library.Reference), .. references]);
        GeneratorHarness.Driver(properties ?? new Dictionary<string, string>(), generators)
            .RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics, CancellationToken.None);
        Assert.Empty(diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        using var stream = new MemoryStream();
        var emitted = output.Emit(stream, cancellationToken: CancellationToken.None);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));

        stream.Position = 0;
        var context = new AssemblyLoadContext("Registrations", isCollectible: true);
        context.Resolving += (loading, name) =>
            libraries.FirstOrDefault(library => library.Name == name.Name) is { } library ? loading.LoadFromStream(new MemoryStream(library.Image)) : null;
        var assembly = context.LoadFromStream(stream);
        Contexts.Add(assembly, context);
        return assembly;
    }
}

/// <summary>An assembly compiled from source that a spec's input references, through <see cref="Alias"/> when it is set.</summary>
internal sealed record Library(string Name, byte[] Image, string? Alias)
{
    public MetadataReference Reference =>
        Alias is null ? MetadataReference.CreateFromImage(Image) : MetadataReference.CreateFromImage(Image).WithAliases([Alias]);

    public static Library Compile(string name, string source, string? alias = null)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source)],
            PlatformReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        return new Library(name, stream.ToArray(), alias);
    }
}
