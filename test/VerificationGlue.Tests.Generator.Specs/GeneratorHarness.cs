using System.Diagnostics.CodeAnalysis;
using VerificationGlue.Generators.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

internal static class GeneratorHarness
{
    /// <summary>
    /// The files of src/VerificationGlue.Tests that generated registrations call. They do not use MTP,
    /// so a spec compiles them with its input and runs the registrations without a reference to
    /// src/VerificationGlue.Tests.
    /// </summary>
    private static readonly string[] RuntimeFiles =
    [
        "Scheduling.cs", "VerifyTestAttribute.cs", "TestDescriptor.cs", "TestRegistry.cs", "TestClassInfo.cs", "TestMethodInfo.cs", "TestParameterInfo.cs", "TestSettings.cs", "TestClassHooks.cs", "TestContext.cs", "SnapshotNames.cs", "TestRuntime.cs", "TestParameter.cs",
        "TestScope.cs", "TestContainer.cs", "ContainerAttribute.cs", "ExtensionPoints.cs", "TestRunner.cs", "TestOutput.cs",
        "RowAttribute.cs", "ValuesAttribute.cs", "NameFormatter.cs", "DataSource.cs", "TraitAttribute.cs", "ExplicitAttribute.cs", "CultureAttribute.cs", "Skip.cs", "SkipWhenAttribute.cs", "SkipConditions.cs",
        "TimeLimitAttribute.cs", "TimeLimit.cs", "RetryAttribute.cs", "RepeatAttribute.cs", "AttemptResults.cs", "FakeAttribute.cs",
        "Fixtures.cs", "Pools.cs", "FailureRecord.cs", "FailureRecord.State.cs", "FailureFrames.cs", "RecordPaths.cs", "RecordValues.cs", "RecordForm.cs", "RecordNode.cs", "RecordText.cs", "HttpExchange.cs",
        "Tracker.cs", "TrackSyntax.cs", "ValueChange.cs", "TestClassState.cs", "OwnProcessAttribute.cs", "OwnProcessMiddleware.cs", "EnvVarAttribute.cs", "RunParameters.cs", "ChildProcess.cs",
        "AllowNoChecksAttribute.cs", "NoChecks.cs", "FlakyTests.cs", "SoftChecksAttribute.cs",
    ];

    public static readonly CSharpParseOptions ParseOptions = new CSharpParseOptions(LanguageVersion.Latest)
        .WithFeatures([new("InterceptorsNamespaces", "VerificationGlue.Generated;VerificationGlue.Mocks.Generated")]);

    public static string RepositoryRoot { get; } = FindRoot();

    /// <summary>
    /// Each registration shape the test generator writes, as the build properties that select it. The second is
    /// the default build.
    /// </summary>
    public static IReadOnlyList<(string Name, IReadOnlyDictionary<string, string> Properties)> Shapes { get; } =
    [
        ("Descriptors", new Dictionary<string, string> { ["VerificationGlueRegistration"] = TestGenerator.DescriptorsRegistration }),
        ("Compact", new Dictionary<string, string> { ["VerificationGlueRegistration"] = TestGenerator.CompactRegistration }),
    ];

    public static GeneratorDriverRunResult Run(IIncrementalGenerator generator, string source, params MetadataReference[] references)
    {
        var compilation = CSharpCompilation.Create(
            "SpecsInput",
            [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location), .. references],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        return CSharpGeneratorDriver.Create(generator).RunGenerators(compilation).GetRunResult();
    }

    /// <summary>A compilation of <paramref name="sources"/>, the runtime files, VerificationGlue and VerificationGlue.Mocks.</summary>
    public static CSharpCompilation Compilation(IEnumerable<(string Path, string Text)> sources, params MetadataReference[] references) =>
        CSharpCompilation.Create(
            "SpecsInput",
            sources
                .Concat(RuntimeFiles.Select(file => (file, File.ReadAllText(Path.Combine(RepositoryRoot, "src", "VerificationGlue.Tests", file)))))
                .Append(("Usings.cs", "global using System; global using System.Linq; global using System.Threading; global using System.Threading.Tasks; global using System.Collections.Generic;"))
                .Select(source => CSharpSyntaxTree.ParseText(source.Item2, ParseOptions, source.Item1)),
            [
                .. PlatformReferences.All,
                MetadataReference.CreateFromFile(typeof(VerifySyntax).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(VerificationGlue.Mocks.Mock).Assembly.Location),
                .. references,
            ],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>A driver for <paramref name="generators"/> with the project directory set.</summary>
    public static GeneratorDriver Driver(params IIncrementalGenerator[] generators) =>
        Driver(new Dictionary<string, string>(), generators);

    /// <summary>A driver for <paramref name="generators"/> with the project directory and the build properties in <paramref name="properties"/> set.</summary>
    public static GeneratorDriver Driver(IReadOnlyDictionary<string, string> properties, params IIncrementalGenerator[] generators) =>
        CSharpGeneratorDriver.Create(
            generators.Select(generator => generator.AsSourceGenerator()),
            parseOptions: ParseOptions,
            optionsProvider: new Options(properties));

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VerificationGlue.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"No VerificationGlue.slnx above {AppContext.BaseDirectory}.");
    }

    /// <summary>
    /// The build properties, each named without <c>build_property.</c>, and the project directory, which is
    /// <c>/repo/Tests/</c> unless the properties set <c>ProjectDir</c>.
    /// </summary>
    private sealed class Options(IReadOnlyDictionary<string, string> properties) : AnalyzerConfigOptionsProvider
    {
        private readonly Values _values = new(properties);

        public override AnalyzerConfigOptions GlobalOptions => _values;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _values;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _values;

        private sealed class Values(IReadOnlyDictionary<string, string> properties) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
            {
                const string Prefix = "build_property.";
                value = key.StartsWith(Prefix, StringComparison.Ordinal) && properties.TryGetValue(key.Substring(Prefix.Length), out var property) ? property
                    : key == "build_property.ProjectDir" ? "/repo/Tests/"
                    : null;
                return value is not null;
            }
        }
    }
}
