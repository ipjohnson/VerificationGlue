using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Migrate.Specs;

/// <summary>The references and parse options of a test project that references VerificationGlue, without its generator.</summary>
internal static class MigrateHarness
{
    public static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    public static IReadOnlyList<MetadataReference> References { get; } =
        [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(VerifySyntax).Assembly.Location)];
}
