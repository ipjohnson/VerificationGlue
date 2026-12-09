using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Data.Generator.Specs;

public class PlanGeneratorSpecs
{
    [VerifyTest]
    public void The_generator_runs_and_reports_no_diagnostic()
    {
        var compilation = CSharpCompilation.Create(
            "Shop",
            [CSharpSyntaxTree.ParseText("namespace Shop; public sealed record Order(int Id, string Customer);")],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var result = CSharpGeneratorDriver.Create(new PlanGenerator()).RunGenerators(compilation).GetRunResult();

        Assert.Single(result.Results);
        Assert.Null(result.Results[0].Exception);
        Assert.Empty(result.Diagnostics);
    }
}
