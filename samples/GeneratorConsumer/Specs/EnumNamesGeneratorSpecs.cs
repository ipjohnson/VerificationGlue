using EnumNames;
using Microsoft.CodeAnalysis;
using VerificationGlue.Fluent;
using VerificationGlue.Generators.Testing;
using VerificationGlue.Tests;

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
        harness.OutputCompilationDiagnostics().Should().BeEmpty();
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

        harness.StepReasons(EnumNamesGenerator.ModelStep).Should().Equal([IncrementalStepRunReason.Unchanged]);
        harness.StepReasons("SourceOutput").Should().Equal([IncrementalStepRunReason.Cached]);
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

        harness.StepReasons(EnumNamesGenerator.ModelStep).Should().Equal([IncrementalStepRunReason.Modified]);
        harness.StepReasons("SourceOutput").Should().Equal([IncrementalStepRunReason.Modified]);
        harness.LastRun.GeneratedTrees.Single(tree => tree.FilePath.EndsWith("Paint.Color.Names.g.cs")).ToString().Should().Contain("Color.Blue => \"Blue\"");
    }

    [VerifyTest]
    public void Removing_the_file_removes_the_output()
    {
        var harness = new GeneratorDriverHarness(new EnumNamesGenerator())
            .WithSource("Color.cs", Color);
        harness.Run();

        harness.WithoutSource("Color.cs");
        harness.Run();

        harness.StepReasons("SourceOutput").Should().Equal([IncrementalStepRunReason.Removed]);
    }
}
