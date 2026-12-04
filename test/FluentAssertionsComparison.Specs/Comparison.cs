extern alias FA;
extern alias Glue;

using System.Reflection;

namespace FluentAssertionsComparison.Specs;

/// <summary>The outcome of one case under both libraries.</summary>
public sealed record CaseResult(ComparisonCase Case, IReadOnlyList<Observation> FluentAssertions, IReadOnlyList<Observation> Glue)
{
    public bool Differs => !FluentAssertions.SequenceEqual(Glue);
}

/// <summary>The two case assemblies and their runs.</summary>
public static class Comparison
{
    public static readonly Assembly GlueCases = typeof(Glue::FluentAssertionsComparison.Cases.Objects).Assembly;

    public static readonly Assembly FluentAssertionsCases = typeof(FA::FluentAssertionsComparison.Cases.Objects).Assembly;

    /// <summary>The FluentAssertions version the cases ran against, such as 7.2.2.</summary>
    public static string FluentAssertionsVersion =>
        FluentAssertionsCases.GetReferencedAssemblies().Single(name => name.Name == "FluentAssertions").Version!.ToString(3);

    public static IReadOnlyList<ComparisonCase> Cases(Assembly assembly) => ComparisonCase.All(assembly);

    public static async Task<CaseResult> Run(string id)
    {
        var glue = Cases(GlueCases).Single(@case => @case.Id == id);
        var fluentAssertions = Cases(FluentAssertionsCases).Single(@case => @case.Id == id);
        return new CaseResult(glue, await fluentAssertions.Run(), await glue.Run());
    }

    public static async Task<IReadOnlyList<CaseResult>> RunAll()
    {
        var results = new List<CaseResult>();
        foreach (var @case in Cases(GlueCases))
        {
            results.Add(await Run(@case.Id));
        }

        return results;
    }

    /// <summary>The observations of both runs side by side, for a failure message.</summary>
    public static string Describe(CaseResult result)
    {
        var lines = new List<string> { $"{result.Case.Id}:" };
        var count = Math.Max(result.FluentAssertions.Count, result.Glue.Count);
        for (var i = 0; i < count; i++)
        {
            var fluentAssertions = i < result.FluentAssertions.Count ? result.FluentAssertions[i] : null;
            var glue = i < result.Glue.Count ? result.Glue[i] : null;
            var mark = fluentAssertions == glue ? "  " : "! ";
            lines.Add($"{mark}{fluentAssertions?.Label ?? glue?.Label}: FluentAssertions {fluentAssertions?.Value ?? "(none)"}, VerificationGlue.Fluent {glue?.Value ?? "(none)"}");
        }

        return string.Join("\n", lines);
    }
}
