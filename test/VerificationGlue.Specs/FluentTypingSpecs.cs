using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VerificationGlue.Fluent;

namespace VerificationGlue.Specs;

/// <summary>
/// The fluent checks are typed: a check takes the subject's type, so comparing values of two types
/// that do not convert is a build error. Each spec compiles a test against the built library.
/// </summary>
public class FluentTypingSpecs
{
    private static readonly IReadOnlyList<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => path.StartsWith(RuntimeEnvironment.GetRuntimeDirectory(), StringComparison.Ordinal))
            .Select(path => MetadataReference.CreateFromFile(path)),
        MetadataReference.CreateFromFile(typeof(ShouldExtensions).Assembly.Location),
    ];

    [VerifyTest]
    public void Comparing_an_int_with_a_string_is_error_CS1503()
    {
        var errors = Compile("count.Should().Be(\"3\");");

        var error = Assert.Single(errors);
        Assert.Equal("CS1503", error.Id);
        Assert.Contains("'string' to 'int'", error.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    [VerifyTest]
    [Row("total.Should().Be(\"30\");")]
    [Row("name.Should().Be(3);")]
    [Row("lines.Should().Contain(\"10\");")]
    [Row("maybe.Should().Be(\"3\");")]
    [Row("ready.Should().Be(1);")]
    [Row("count.Should().BeGreaterThan(\"2\");")]
    public void A_check_with_an_argument_of_another_type_is_error_CS1503(string check)
    {
        var error = Assert.Single(Compile(check));

        Assert.Equal("CS1503", error.Id);
    }

    [VerifyTest]
    public void The_same_checks_with_arguments_of_the_subject_type_compile()
    {
        Assert.Empty(Compile("""
            count.Should().Be(3);
            total.Should().Be(30);
            name.Should().Be("3");
            lines.Should().Contain(10);
            maybe.Should().Be(3);
            ready.Should().Be(true);
            count.Should().BeGreaterThan(2);
            """));
    }

    [VerifyTest]
    public void A_set_and_a_sorted_sequence_get_the_collection_checks_in_another_assembly()
    {
        Assert.Empty(Compile("""
            tags.Should().Contain("a");
            lines.Order().Should().Equal([10]);
            new SortedDictionary<string, int>().Should().BeEmpty();
            name.Should().StartWith("3");
            """));
    }

    [VerifyTest]
    [Row(LanguageVersion.CSharp12)]
    [Row(LanguageVersion.Latest)]
    public void Contain_null_on_a_collection_of_a_nullable_type_compiles_without_a_warning(LanguageVersion version)
    {
        Assert.Empty(Compile("""
            List<int?> lengths = [1, null];
            List<string?> names = ["a", null];
            List<System.Func<int, bool>?> rules = [null];
            lengths.Should().Contain(1).And.Contain(null).And.Contain(null, "a line has no length");
            names.Should().Contain(null).And.Contain(null, "a name is missing", 1);
            rules.Should().Contain(null);
            lengths.Should().Contain(length => length > 1).And.Contain(length => length == null, "one is missing");
            """, version, DiagnosticSeverity.Warning));
    }

    private static List<Diagnostic> Compile(string checks) => Compile(checks, LanguageVersion.Latest, DiagnosticSeverity.Error);

    private static List<Diagnostic> Compile(string checks, LanguageVersion version, DiagnosticSeverity severity)
    {
        var source = $$"""
            using System.Collections.Generic;
            using System.Linq;
            using VerificationGlue.Fluent;

            public static class Checks
            {
                public static void Run(int count, decimal total, string name, List<int> lines, int? maybe, bool ready, HashSet<string> tags)
                {
                    {{checks}}
                }
            }
            """;
        var compilation = CSharpCompilation.Create(
            "FluentTyping",
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(version))],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        return compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= severity).ToList();
    }
}
