using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Shared;

namespace Shared.Generator.Specs;

public class VerifyRewriteRulesSpecs
{
    [VerifyTest]
    [Row(null, true)]
    [Row("", true)]
    [Row("  ", true)]
    [Row("true", true)]
    [Row("True", true)]
    [Row("yes", true)]
    [Row("false", false)]
    [Row("False", false)]
    [Row(" FALSE ", false)]
    public void Tier_3_is_on_unless_VerificationGlueRewrite_is_false(string? value, bool expected)
    {
        Assert.Equal(expected, VerifyRewriteRules.IsEnabled(new Options(value)));
    }

    /// <summary>Global options that hold <c>VerificationGlueRewrite</c> only when <paramref name="rewrite"/> is not null.</summary>
    private sealed class Options(string? rewrite) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
        {
            value = key == VerifyRewriteRules.RewriteProperty ? rewrite : null;
            return value is not null;
        }
    }
}
