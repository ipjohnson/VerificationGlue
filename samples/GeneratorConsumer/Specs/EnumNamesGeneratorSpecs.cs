using EnumNames;
using Microsoft.CodeAnalysis;
using VerificationGlue.Generators.Testing;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace EnumNames.Specs;

public partial class EnumNamesGeneratorSpecs
{
    private const string Color = """
        using EnumNames;

        namespace Paint;

        [GenerateNames]
        public enum Color
        {
            Red,
            Green,
        }
        """;

    private const string Palette = """
        namespace Paint;

        public static class Palette
        {
            public static Color Default() => Color.Red;
        }
        """;

    #region generator-snapshot-spec
    [VerifyTest]
    public void Generated_source_matches_the_snapshot()
    {
        var harness = new GeneratorDriverHarness(new EnumNamesGenerator())
            .WithSource("Color.cs", Color);

        var run = harness.Run();

        GeneratorSnapshot.Match<EnumNamesGeneratorSpecs>(run);
        Verify(harness.OutputCompilationDiagnostics().Count == 0);
    }
    #endregion

    #region generator-caching-spec
    [VerifyTest]
    public void Edit_to_another_file_leaves_the_output_cached()
    {
        var harness = new GeneratorDriverHarness(new EnumNamesGenerator())
            .WithSource("Color.cs", Color)
            .WithSource("Palette.cs", Palette);
        harness.Run();

        harness.WithSource("Palette.cs", Palette.Replace("Color.Red", "Color.Green"));
        harness.Run();

        Verify(harness.StepReasons(EnumNamesGenerator.ModelStep) is [IncrementalStepRunReason.Unchanged]);
        Verify(harness.StepReasons("SourceOutput") is [IncrementalStepRunReason.Cached]);
    }
    #endregion

    [VerifyTest]
    public void New_member_modifies_the_model_and_the_output()
    {
        var harness = new GeneratorDriverHarness(new EnumNamesGenerator())
            .WithSource("Color.cs", Color);
        harness.Run();

        harness.WithSource("Color.cs", Color.Replace("Green,", "Green,\n    Blue,"));
        harness.Run();

        Verify(harness.StepReasons(EnumNamesGenerator.ModelStep) is [IncrementalStepRunReason.Modified]);
        Verify(harness.StepReasons("SourceOutput") is [IncrementalStepRunReason.Modified]);
        Verify(harness.LastRun.GeneratedTrees.Single(tree => tree.FilePath.EndsWith("Paint.Color.Names.g.cs")).ToString().Contains("Color.Blue => \"Blue\""));
    }

    [VerifyTest]
    public void Removing_the_file_removes_the_output()
    {
        var harness = new GeneratorDriverHarness(new EnumNamesGenerator())
            .WithSource("Color.cs", Color);
        harness.Run();

        harness.WithoutSource("Color.cs");
        harness.Run();

        Verify(harness.StepReasons("SourceOutput") is [IncrementalStepRunReason.Removed]);
    }
}
