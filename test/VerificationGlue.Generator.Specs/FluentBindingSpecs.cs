using Microsoft.CodeAnalysis;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Generator.Specs;

/// <summary>Which fluent checks compile on a subject type, for the calls that only the compiler can reject.</summary>
public class FluentBindingSpecs
{
    [VerifyTest]
    [Row("true.Should().BeNull();")]
    [Row("true.Should().NotBeNull();")]
    [Row("true.Should().HaveValue();")]
    [Row("true.Should().NotHaveValue();")]
    public void A_bool_has_no_null_checks(string body)
    {
        Assert.Equal("CS1061", Assert.Single(Errors(body)).Id);
    }

    [VerifyTest]
    [Row("bool? flag = null; flag.Should().BeNull().And.NotHaveValue().And.Be(null);")]
    [Row("bool? flag = true; flag.Should().NotBeNull().And.HaveValue().And.BeTrue();")]
    [Row("int? count = null; count.Should().BeNull().And.NotHaveValue();")]
    [Row("long? count = 1; count.Should().NotBeNull().And.HaveValue().And.Be(1);")]
    public void A_nullable_bool_or_number_has_the_null_checks(string body)
    {
        Assert.Empty(Errors(body));
    }

    private static IEnumerable<Diagnostic> Errors(string body) =>
        GeneratorHarness.Compilation(("/repo/Project/Input.cs", "using VerificationGlue.Fluent;\n\nstatic class Tests\n{\n    static void M()\n    {\n        " + body + "\n    }\n}\n"))
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
}
