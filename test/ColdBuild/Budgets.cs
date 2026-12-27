using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ColdBuild;

/// <summary>The limits for one configuration: added seconds at 100,000 calls and the ratio to the generator-off build.</summary>
public sealed record ConfigurationBudget(double MaxAddedSecondsAt100000Calls, double MaxRatioToGeneratorOff);

/// <summary>One limit compared with what the run measured.</summary>
public sealed record BudgetCheck(Configuration Configuration, string Measure, double Limit, double Measured)
{
    public bool Passed => Measured <= Limit;
}

/// <summary>
/// The approved build budgets, read from <c>budgets.json</c>. The cold-build figures and where they come
/// from are in <c>docs/design/verification-glue.md</c>, Performance. <paramref name="MaxGeneratorSecondsAfterAnEdit"/>
/// is the line of <see cref="EditBudget"/>, and docs/design/comparison.md says how it was set.
/// </summary>
public sealed record Budgets(ConfigurationBudget GeneratorOn, double MaxGeneratorSecondsAfterAnEdit)
{
    public static Budgets Load(string path) =>
        JsonSerializer.Deserialize<Budgets>(File.ReadAllText(path)) ?? throw new InvalidOperationException($"{path} holds no budget.");

    public IReadOnlyList<BudgetCheck> Check(Report report) =>
        report.Results.Where(result => result.Configuration == Configuration.GeneratorOn).SelectMany(result => new[]
        {
            new BudgetCheck(result.Configuration, "Added seconds at 100,000 calls", GeneratorOn.MaxAddedSecondsAt100000Calls, result.AddedSecondsAt100000Calls),
            new BudgetCheck(result.Configuration, "Ratio to generator off", GeneratorOn.MaxRatioToGeneratorOff, result.RatioToGeneratorOff),
        }).ToArray();

    public static string ToMarkdown(IReadOnlyList<BudgetCheck> checks)
    {
        var text = new StringBuilder("\n### Budget\n\n| Build | Measure | Limit | Measured | Result |\n|---|---|---:|---:|---|\n");
        foreach (var check in checks)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"| {Report.Name(check.Configuration)} | {check.Measure} | {check.Limit:F2} | {check.Measured:F2} | {(check.Passed ? "Passed" : "Over budget")} |\n");
        }

        return text.ToString();
    }
}
