using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ColdBuild;

/// <summary>One limit compared with what the run measured.</summary>
public sealed record BudgetCheck(string Measure, double Limit, double Measured)
{
    public bool Passed => Measured <= Limit;
}

/// <summary>
/// The approved cold-build budget for the build with the generator on, read from <c>budgets.json</c>:
/// added seconds at 100,000 calls and the ratio to the generator-off build. The figures and where they
/// come from are in <c>docs/design/verification-glue.md</c>, Performance.
/// </summary>
public sealed record Budgets(double MaxAddedSecondsAt100000Calls, double MaxRatioToGeneratorOff)
{
    public static Budgets Load(string path) =>
        JsonSerializer.Deserialize<Budgets>(File.ReadAllText(path)) ?? throw new InvalidOperationException($"{path} holds no budget.");

    public IReadOnlyList<BudgetCheck> Check(Report report)
    {
        var result = report.Results.Single(result => result.Configuration == Configuration.GeneratorOn);
        return
        [
            new BudgetCheck("Added seconds at 100,000 calls", MaxAddedSecondsAt100000Calls, result.AddedSecondsAt100000Calls),
            new BudgetCheck("Ratio to generator off", MaxRatioToGeneratorOff, result.RatioToGeneratorOff),
        ];
    }

    public static string ToMarkdown(IReadOnlyList<BudgetCheck> checks)
    {
        var text = new StringBuilder("\n### Budget\n\n| Build | Measure | Limit | Measured | Result |\n|---|---|---:|---:|---|\n");
        foreach (var check in checks)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"| {Report.Name(Configuration.GeneratorOn)} | {check.Measure} | {check.Limit:F2} | {check.Measured:F2} | {(check.Passed ? "Passed" : "Over budget")} |\n");
        }

        return text.ToString();
    }
}
