using System.Reflection;
using Microsoft.CodeAnalysis;

namespace Docs.Specs;

public class DiagnosticPageSpecs
{
    private const string HelpLinkBase = "https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/";

    private static readonly string[] GeneratorAssemblies =
    [
        "VerificationGlue.Generator",
        "VerificationGlue.Migrate.Analyzers",
        "VerificationGlue.Mocks.Generator",
        "VerificationGlue.Data.Generator",
        "VerificationGlue.Tests.Generator",
        "VerificationGlue.Tests.AspNetCore.Generator",
        "VerificationGlue.Tests.DependencyInjection.Generator",
    ];

    private static readonly string[] PageSections =
    [
        "## What it means",
        "## Example that triggers it",
        "## The fix",
        "## When to suppress it",
    ];

    private static readonly string DiagnosticsDirectory = Path.Combine(RepositoryRoot.Path, "docs", "diagnostics");

    [VerifyTest]
    public void Descriptors_are_found()
    {
        Assert.Contains(Descriptors(), descriptor => descriptor.Id == "VGT0007");
        Assert.Contains(Descriptors(), descriptor => descriptor.Id == "VGX0001");
    }

    [VerifyTest]
    public void Every_descriptor_has_a_page()
    {
        var missing = Descriptors()
            .Where(descriptor => !File.Exists(PagePath(descriptor.Id)))
            .Select(descriptor => $"{descriptor.Id} has no page at docs/diagnostics/{descriptor.Id}.md")
            .ToList();

        Assert.Empty(missing);
    }

    [VerifyTest]
    public void Suppressions_are_found()
    {
        Assert.Contains(Suppressions(), suppression => suppression.Id == "VGX0003");
    }

    [VerifyTest]
    public void Every_suppression_has_a_page()
    {
        var missing = Suppressions()
            .Where(suppression => !File.Exists(PagePath(suppression.Id)))
            .Select(suppression => $"{suppression.Id} has no page at docs/diagnostics/{suppression.Id}.md")
            .ToList();

        Assert.Empty(missing);
    }

    [VerifyTest]
    public void Build_errors_are_found()
    {
        Assert.Contains(BuildErrors(), error => error.Id == "VGT1001");
    }

    [VerifyTest]
    public void Every_build_error_has_a_page_and_links_to_it()
    {
        var problems = BuildErrors()
            .SelectMany(error => new[]
            {
                File.Exists(PagePath(error.Id)) ? null : $"{error.Id} in {error.File} has no page at docs/diagnostics/{error.Id}.md",
                error.HelpLink == HelpLinkBase + error.Id + ".md" ? null : $"{error.Id} in {error.File} has HelpLink '{error.HelpLink}'",
            })
            .OfType<string>()
            .ToList();

        Assert.Empty(problems);
    }

    [VerifyTest]
    public void Every_page_has_a_descriptor_unless_it_says_the_diagnostic_was_removed()
    {
        var ids = Descriptors().Select(descriptor => descriptor.Id)
            .Concat(Suppressions().Select(suppression => suppression.Id))
            .Concat(BuildErrors().Select(error => error.Id))
            .ToHashSet();

        var problems = Pages()
            .Select(page => (Id: Path.GetFileNameWithoutExtension(page)!, Removed: IsRemoved(page)))
            .Where(page => ids.Contains(page.Id) == page.Removed)
            .Select(page => page.Removed
                ? $"docs/diagnostics/{page.Id}.md says the diagnostic was removed, but a descriptor still has its ID"
                : $"docs/diagnostics/{page.Id}.md names no descriptor")
            .ToList();

        Assert.Empty(problems);
    }

    [VerifyTest]
    public void Removed_pages_are_found()
    {
        Assert.Contains(Pages(), page => Path.GetFileNameWithoutExtension(page) == "VG0009" && IsRemoved(page));
    }

    [VerifyTest]
    public void Every_descriptor_links_to_its_page()
    {
        var wrong = Descriptors()
            .Where(descriptor => descriptor.HelpLinkUri != HelpLinkBase + descriptor.Id + ".md")
            .Select(descriptor => $"{descriptor.Id} has HelpLinkUri '{descriptor.HelpLinkUri}'")
            .ToList();

        Assert.Empty(wrong);
    }

    [VerifyTest]
    public void Every_page_has_the_standard_sections()
    {
        var problems = new List<string>();
        foreach (var page in Pages())
        {
            var id = Path.GetFileNameWithoutExtension(page);
            var lines = File.ReadAllLines(page);
            if (lines.Length == 0 || !lines[0].StartsWith($"# {id}: ", StringComparison.Ordinal))
            {
                problems.Add($"{id}.md does not start with '# {id}: <title>'");
            }

            problems.AddRange(PageSections
                .Where(section => !lines.Contains(section))
                .Select(section => $"{id}.md has no '{section}' section"));
        }

        Assert.Empty(problems);
    }

    private static string PagePath(string id) => Path.Combine(DiagnosticsDirectory, id + ".md");

    /// <summary>Whether the page's title is <c># {id}: Removed</c>, which marks a diagnostic that no descriptor reports any more.</summary>
    private static bool IsRemoved(string page) =>
        File.ReadLines(page).FirstOrDefault() == $"# {Path.GetFileNameWithoutExtension(page)}: Removed";

    /// <summary>The <c>Error</c> tasks with a VG code in the packages' MSBuild files, such as VGT1001.</summary>
    private static List<(string Id, string HelpLink, string File)> BuildErrors() =>
        Directory.GetFiles(Path.Combine(RepositoryRoot.Path, "src"), "*.targets", SearchOption.AllDirectories)
            .SelectMany(file => System.Xml.Linq.XDocument.Load(file).Descendants()
                .Where(element => element.Name.LocalName == "Error" && (element.Attribute("Code")?.Value.StartsWith("VG", StringComparison.Ordinal) ?? false))
                .Select(element => (element.Attribute("Code")!.Value, element.Attribute("HelpLink")?.Value ?? "", Path.GetRelativePath(RepositoryRoot.Path, file))))
            .ToList();

    private static IEnumerable<string> Pages() =>
        Directory.Exists(DiagnosticsDirectory) ? Directory.GetFiles(DiagnosticsDirectory, "*.md") : [];

    private static List<DiagnosticDescriptor> Descriptors() =>
        StaticFields<DiagnosticDescriptor>().DistinctBy(descriptor => descriptor.Id).ToList();

    /// <summary>The suppressions of the generator assemblies, such as VGX0003. A suppression has no help link, so only its page is checked.</summary>
    private static List<SuppressionDescriptor> Suppressions() =>
        StaticFields<SuppressionDescriptor>().DistinctBy(suppression => suppression.Id).ToList();

    private static IEnumerable<T> StaticFields<T>() =>
        GeneratorAssemblies
            .Select(Assembly.Load)
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(field => field.FieldType == typeof(T))
            .Select(field => (T)field.GetValue(null)!);
}
