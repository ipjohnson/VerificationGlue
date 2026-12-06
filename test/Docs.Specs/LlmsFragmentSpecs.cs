using System.Text.RegularExpressions;

namespace Docs.Specs;

/// <summary>
/// The build writes each package's llms.txt from <c>src/&lt;Package&gt;/llms/header.md</c> and one file for each bullet
/// under <c>llms/rules</c> and <c>llms/docs</c>, as <c>eng/LlmsTxt.targets</c> does. These specs check the fragment
/// files and that no generated llms.txt under src is tracked.
/// </summary>
public partial class LlmsFragmentSpecs
{
    private static readonly string SourceDirectory = Path.Combine(RepositoryRoot.Path, "src");

    [VerifyTest]
    public void Fragments_are_found()
    {
        Assert.Contains(Fragments(), fragment => fragment.EndsWith("/llms/rules/010-reference-only-tests.md", StringComparison.Ordinal));
    }

    [VerifyTest]
    public void Each_fragment_is_one_bullet_line_with_an_order_prefix()
    {
        var problems = Fragments()
            .SelectMany(fragment => Problems(fragment, File.ReadAllText(Path.Combine(RepositoryRoot.Path, fragment))))
            .ToList();

        Assert.Empty(problems);
    }

    [VerifyTest]
    public void Each_package_with_fragments_has_a_header()
    {
        var problems = Directory.GetDirectories(SourceDirectory)
            .Where(project => Directory.Exists(Path.Combine(project, "llms")))
            .Where(project => !File.Exists(Path.Combine(project, "llms", "header.md")))
            .Select(project => $"src/{Path.GetFileName(project)}/llms has no header.md")
            .ToList();

        Assert.Empty(problems);
    }

    [VerifyTest]
    [Row("010-own-process.md", "- A rule.\n")]
    [Row("010-own-process.md", "- A rule.")]
    [Row("999-a.md", "- [Guide](https://example.com/guide.md): what it covers.\r\n")]
    public void A_fragment_passes(string name, string text)
    {
        Assert.Empty(Problems("src/P/llms/rules/" + name, text));
    }

    [VerifyTest]
    [Row("own-process.md", "- A rule.\n", "has no three-digit order prefix")]
    [Row("10-own-process.md", "- A rule.\n", "has no three-digit order prefix")]
    [Row("0100-own-process.md", "- A rule.\n", "has no three-digit order prefix")]
    [Row("010own-process.md", "- A rule.\n", "has no three-digit order prefix")]
    [Row("010-own-process.txt", "- A rule.\n", "is not a .md file")]
    [Row("010-own-process.md", "- A rule.\n- Another rule.\n", "is not a single line")]
    [Row("010-own-process.md", "- A rule.\n\n", "is not a single line")]
    [Row("010-own-process.md", "A rule.\n", "does not start with '- '")]
    [Row("010-own-process.md", "  - A rule.\n", "does not start with '- '")]
    [Row("010-own-process.md", "", "does not start with '- '")]
    [Row("010-own-process.md", "- \n", "has no text after '- '")]
    public void A_fragment_fails(string name, string text, string problem)
    {
        var problems = Problems("src/P/llms/docs/" + name, text);

        Assert.Contains(problems, found => found == $"src/P/llms/docs/{name} {problem}");
    }

    [VerifyTest]
    public void No_package_llms_txt_is_tracked()
    {
        var (exitCode, output) = FrameworkReportSpecs.Run("git", RepositoryRoot.Path, "ls-files", "--", "src/*/llms.txt");

        Assert.True(exitCode == 0, "git ls-files failed:\n" + output);
        Assert.True(output.Trim().Length == 0, "llms.txt under src is generated during the build. Add a fragment under src/<Package>/llms instead of tracking:\n" + output);
    }

    [VerifyTest]
    public void The_root_llms_txt_is_still_there()
    {
        Assert.True(File.Exists(Path.Combine(RepositoryRoot.Path, "llms.txt")), "The root llms.txt is hand-written for readers on GitHub.");
    }

    internal static IReadOnlyList<string> Problems(string fragment, string text)
    {
        var problems = new List<string>();
        var name = fragment[(fragment.LastIndexOf('/') + 1)..];
        if (!OrderPrefix().IsMatch(name))
        {
            problems.Add($"{fragment} has no three-digit order prefix");
        }

        if (!name.EndsWith(".md", StringComparison.Ordinal))
        {
            problems.Add($"{fragment} is not a .md file");
        }

        var line = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (line.EndsWith('\n'))
        {
            line = line[..^1];
        }

        if (line.Contains('\n', StringComparison.Ordinal) || line.Contains('\r', StringComparison.Ordinal))
        {
            problems.Add($"{fragment} is not a single line");
        }
        else if (!line.StartsWith("- ", StringComparison.Ordinal))
        {
            problems.Add($"{fragment} does not start with '- '");
        }
        else if (line[2..].Trim().Length == 0)
        {
            problems.Add($"{fragment} has no text after '- '");
        }

        return problems;
    }

    private static IEnumerable<string> Fragments() =>
        Directory.GetDirectories(SourceDirectory)
            .SelectMany(project => new[] { Path.Combine(project, "llms", "rules"), Path.Combine(project, "llms", "docs") })
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.GetFiles(directory))
            .Select(file => Path.GetRelativePath(RepositoryRoot.Path, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);

    [GeneratedRegex(@"^[0-9]{3}-")]
    private static partial Regex OrderPrefix();
}
