using VerificationGlue.Generators.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Tests.AspNetCore.Generator.Specs;

internal static class GeneratorHarness
{
    /// <summary>
    /// <c>IWebAppEntry</c> as src/VerificationGlue.Tests.AspNetCore declares it. That project depends on
    /// the MTP 3 preview, which these xunit specs cannot load, so the specs compile the interface with
    /// their input.
    /// </summary>
    private const string Interface = """
        namespace VerificationGlue.Tests.AspNetCore;

        public interface IWebAppEntry
        {
            static abstract string ApplicationName { get; }

            static abstract int Run(string[] args);
        }
        """;

    public static string RepositoryRoot { get; } = FindRoot();

    /// <summary>
    /// Runs <see cref="EntryGenerator"/> on <paramref name="source"/> with the runtime's
    /// <c>WebAppEntryAttribute</c> and <c>WebAppEntryAttribute&lt;TApp&gt;</c>, and returns the run and the compilation with the generated files.
    /// </summary>
    public static (GeneratorDriverRunResult Run, Compilation Output) Run(string source, params MetadataReference[] references)
    {
        var driver = Driver().RunGeneratorsAndUpdateCompilation(Compilation(source, references), out var output, out _, CancellationToken.None);
        return (driver.GetRunResult(), output);
    }

    public static CSharpCompilation Compilation(string source, params MetadataReference[] references) =>
        CSharpCompilation.Create(
            "SpecsInput",
            [
                CSharpSyntaxTree.ParseText(source, path: "Entry.cs"),
                CSharpSyntaxTree.ParseText(Interface, path: "IWebAppEntry.cs"),
                CSharpSyntaxTree.ParseText(AttributeSource, path: "WebAppEntryAttribute.cs"),
                CSharpSyntaxTree.ParseText(GenericAttributeSource, path: "WebAppEntryAttributeOfTApp.cs"),
            ],
            [.. PlatformReferences.All, .. references],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>A <see cref="GeneratorDriverHarness"/> for <see cref="EntryGenerator"/> that holds <c>IWebAppEntry</c> and both forms of <c>WebAppEntryAttribute</c>.</summary>
    public static GeneratorDriverHarness Pipeline() =>
        new GeneratorDriverHarness(new EntryGenerator())
            .WithSource("IWebAppEntry.cs", Interface)
            .WithSource("WebAppEntryAttribute.cs", AttributeSource)
            .WithSource("WebAppEntryAttributeOfTApp.cs", GenericAttributeSource);

    private static string AttributeSource { get; } =
        File.ReadAllText(Path.Combine(RepositoryRoot, "src", "VerificationGlue.Tests.AspNetCore", "WebAppEntryAttribute.cs"));

    private static string GenericAttributeSource { get; } =
        File.ReadAllText(Path.Combine(RepositoryRoot, "src", "VerificationGlue.Tests.AspNetCore", "WebAppEntryAttributeOfTApp.cs"));

    public static GeneratorDriver Driver() =>
        CSharpGeneratorDriver.Create(
            [new EntryGenerator().AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    public static byte[] Emit(Compilation compilation)
    {
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        return stream.ToArray();
    }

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
}
