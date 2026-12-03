# VerificationGlue.Generators.Testing

Test an incremental source generator. The package runs the generator over in-memory sources, tells you why each tracked step ran again after an edit, and compares the generated files with a reviewed snapshot.

It works in any test framework that runs on `net10.0` or `net8.0`.

```xml
<ItemGroup>
  <PackageReference Include="VerificationGlue.Generators.Testing" Version="$(VerificationGlueVersion)" />
  <ProjectReference Include="../MyGenerator/MyGenerator.csproj" />
</ItemGroup>
```

## Check that an edit leaves the output cached

`GeneratorDriverHarness` keeps the generator driver between runs. Run once, edit a source file, run again, and read the `IncrementalStepRunReason` of each output of a step with `StepReasons`. The step name is one the generator gives with `WithTrackingName`, or `SourceOutput` for the source output step.

```cs
var harness = new GeneratorDriverHarness(new DescribeGenerator())
    .WithSource("Person.cs", person);
harness.Run();

harness.WithSource("Person.cs", person.Replace("=> Age", "=> Age + 1"));
harness.Run();

// The model compares equal, so the source output is not written again.
Assert.Equal([IncrementalStepRunReason.Unchanged], harness.StepReasons("Model"));
Assert.Equal([IncrementalStepRunReason.Cached], harness.StepReasons("SourceOutput"));
```

An unknown step name throws an `ArgumentException` that lists the tracked steps.

## Compare the output with a snapshot

`GeneratorSnapshot.Match<TSpecs>(run)` renders the diagnostics and generated files of a run and compares them with `Snapshots/{TSpecs}.{Spec}.verified.txt` in the test project. On a difference it writes `.received.txt` next to it and throws `SnapshotMismatchException`, which names both files and shows the lines that differ. Review the received file, then rename it to the verified file or run the tests with `VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1` to accept it. The variable has no effect while a CI variable such as `CI` is set.

```cs
var run = harness.Run();

GeneratorSnapshot.Match<DescribeGeneratorSpecs>(run);
Assert.Empty(harness.OutputCompilationDiagnostics());
```

The package's build props record the test project's directory in the test assembly, so the snapshot files are found when the tests run from `bin`.

The guide [Test a source generator](../../docs/guide/test-a-source-generator.md) walks through a full example.
