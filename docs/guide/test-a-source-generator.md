# Test a source generator

At the end of this page you can run an incremental source generator over in-memory sources, check why each of its tracked steps ran again after an edit, and compare its generated files with a snapshot you reviewed.

The examples test `EnumNamesGenerator` in [`samples/GeneratorConsumer`](../../samples/GeneratorConsumer). It writes a `{Enum}Names.NameOf(value)` method for each enum marked `[GenerateNames]`. The sample is outside the repository's solution, and `eng/pack-and-consume.sh` runs its specs on the packed package for `net10.0` and `net8.0`.

## Install

Add the `VerificationGlue.Generators.Testing` package to the test project, and reference the generator project as a normal project reference:

<!-- snippet: reference-verificationglue-generators-testing -->
<a id='snippet-reference-verificationglue-generators-testing'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Generators.Testing" Version="$(VerificationGlueVersion)" />
  <ProjectReference Include="../Generator/EnumNames.Generator.csproj" />
</ItemGroup>
```
<sup><a href='/samples/GeneratorConsumer/Specs/EnumNames.Specs.csproj#L14-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-verificationglue-generators-testing' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The package supports test projects that target `net10.0` or `net8.0`. It depends on `Microsoft.CodeAnalysis.CSharp` 4.14.0 or later. The harness works in any test framework. The specs below run on `VerificationGlue.Tests` and use fluent checks.

## Give each step a tracking name

`StepReasons` reads the steps that the generator names with `WithTrackingName`. The source output step is always tracked as `SourceOutput`.

<!-- snippet: generator-tracking-name -->
<a id='snippet-generator-tracking-name'></a>
```cs
public const string ModelStep = "EnumModel";

public void Initialize(IncrementalGeneratorInitializationContext context)
{
    context.RegisterPostInitializationOutput(output => output.AddSource("GenerateNamesAttribute.g.cs", AttributeSource));

    var models = context.SyntaxProvider
        .ForAttributeWithMetadataName(
            "EnumNames.GenerateNamesAttribute",
            static (_, _) => true,
            static (attribute, _) => EnumModel.From((INamedTypeSymbol)attribute.TargetSymbol))
        .WithTrackingName(ModelStep);

    context.RegisterSourceOutput(models, static (output, model) => output.AddSource($"{model.HintName}.Names.g.cs", model.Emit()));
}
```
<sup><a href='/samples/GeneratorConsumer/Generator/EnumNamesGenerator.cs#L18-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-generator-tracking-name' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The model that `EnumModel.From` returns holds strings, not symbols, and compares by value. Without value equality every run sees a new model, and the source output is written again each time.

## Check that an edit leaves the output cached

`GeneratorDriverHarness` keeps the generator driver between runs. Run once, change a source file with `WithSource` and the same path, then run again. `StepReasons` returns the `IncrementalStepRunReason` of each output of the step in the last run:

<!-- snippet: generator-caching-spec -->
<a id='snippet-generator-caching-spec'></a>
```cs
[VerifyTest]
public void Edit_to_another_file_leaves_the_output_cached()
{
    var harness = new GeneratorDriverHarness(new EnumNamesGenerator())
        .WithSource("Color.cs", Color)
        .WithSource("Palette.cs", Palette);
    harness.Run();

    harness.WithSource("Palette.cs", Palette.Replace("Color.Red", "Color.Green"));
    harness.Run();

    harness.StepReasons(EnumNamesGenerator.ModelStep).Should().Equal([IncrementalStepRunReason.Unchanged]);
    harness.StepReasons("SourceOutput").Should().Equal([IncrementalStepRunReason.Cached]);
}
```
<sup><a href='/samples/GeneratorConsumer/Specs/EnumNamesGeneratorSpecs.cs#L47-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-generator-caching-spec' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The edit to `Palette.cs` changes the compilation, so the transform of `EnumModel` runs again. Its model compares equal to the last one, so the step reports `Unchanged` and the source output reports `Cached`. An edit that adds a member to `Color` reports `Modified` for both steps. `WithoutSource` removes a file, and the source output then reports `Removed`.

A name that no step has throws an `ArgumentException` that lists the tracked steps.

## Compare the output with a snapshot

`GeneratorSnapshot.Match<TSpecs>(run)` renders the diagnostics of the run and each generated file, and compares the text with `Snapshots/{TSpecs}.{Spec}.verified.txt` in the test project. The spec name defaults to the calling method:

<!-- snippet: generator-snapshot-spec -->
<a id='snippet-generator-snapshot-spec'></a>
```cs
[VerifyTest]
public void Generated_source_matches_the_snapshot()
{
    var harness = new GeneratorDriverHarness(new EnumNamesGenerator())
        .WithSource("Color.cs", Color);

    var run = harness.Run();

    GeneratorSnapshot.Match<EnumNamesGeneratorSpecs>(run);
    harness.OutputCompilationDiagnostics().Should().BeEmpty();
}
```
<sup><a href='/samples/GeneratorConsumer/Specs/EnumNamesGeneratorSpecs.cs#L33-L45' title='Snippet source file'>snippet source</a> | <a href='#snippet-generator-snapshot-spec' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OutputCompilationDiagnostics` returns the errors and warnings of the compilation with the generated files added, so the spec also checks that the generated code compiles.

The verified file of this spec is [`EnumNamesGeneratorSpecs.Generated_source_matches_the_snapshot.verified.txt`](../../samples/GeneratorConsumer/Specs/Snapshots/EnumNamesGeneratorSpecs.Generated_source_matches_the_snapshot.verified.txt).

When the output differs, `Match` writes it to a `.received.txt` file next to the verified file and throws `SnapshotMismatchException`. The message names both files and shows the lines that differ, with `-` before a line of the verified file and `+` before a line of the output. Compare the received file with the verified file. When the change is the one you want, rename the received file to the verified file, or run the tests again with `VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1`. Each snapshot spec then writes its output as the verified file and deletes the received file. The variable has no effect while a CI variable such as `CI` is set, so a CI run never writes a verified file. Commit the verified files and ignore `*.received.*`.

For a new spec, the first run fails because the verified file does not exist. Review the received file and accept it the same way.

The package's `build/VerificationGlue.Generators.Testing.props` records the test project's directory in the test assembly as `VerificationGlue.ProjectDirectory` metadata. `Match` reads it to find the `Snapshots` folder when the tests run from `bin`.

## Choose the references and the language version

A new `GeneratorDriverHarness` compiles against `PlatformReferences.All`, the `System.*` assemblies of the running .NET, and parses with the preview language version. Pass a list of `MetadataReference` and a `CSharpParseOptions` to the constructor to change them. `WithReference` adds or replaces a reference under a name, as when a referenced project changes.
