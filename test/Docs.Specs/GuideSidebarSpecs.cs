using System.Text.RegularExpressions;

namespace Docs.Specs;

/// <summary>
/// Each page under <c>docs/guide</c> has a link in the sidebar of the docs site, and each sidebar link to a guide names a
/// page. The specs read <c>spikes/docs-site/.vitepress/config.mjs</c> as text. A guide link there is a
/// <c>['text', 'slug']</c> pair of the <c>group</c> helper or a literal <c>'/docs/guide/slug'</c>.
/// </summary>
public partial class GuideSidebarSpecs
{
    private static readonly string GuideDirectory = Path.Combine(RepositoryRoot.Path, "docs", "guide");

    private static readonly string ConfigPath = Path.Combine(RepositoryRoot.Path, "spikes", "docs-site", ".vitepress", "config.mjs");

    [VerifyTest]
    public void Guides_and_sidebar_links_are_found()
    {
        Assert.Contains("getting-started-verify", Guides());
        Assert.Contains("generated/interceptors", Guides());
        Assert.Contains("getting-started-verify", SidebarLinks());
        Assert.Contains("generated/interceptors", SidebarLinks());
    }

    [VerifyTest]
    public void Every_guide_has_a_sidebar_link()
    {
        var links = SidebarLinks();
        var missing = Guides()
            .Where(guide => !links.Contains(guide))
            .Select(guide => $"docs/guide/{guide}.md has no link in the sidebar of spikes/docs-site/.vitepress/config.mjs")
            .ToList();

        Assert.Empty(missing);
    }

    [VerifyTest]
    public void Every_sidebar_link_names_a_guide()
    {
        var guides = Guides();
        var missing = SidebarLinks()
            .Where(link => !guides.Contains(link))
            .Select(link => $"The sidebar links '{link}', and there is no docs/guide/{link}.md")
            .ToList();

        Assert.Empty(missing);
    }

    /// <summary>The path of each page under docs/guide, relative to it and without <c>.md</c>, such as <c>generated/mocks</c>.</summary>
    private static HashSet<string> Guides() =>
        Directory.GetFiles(GuideDirectory, "*.md", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(GuideDirectory, file).Replace('\\', '/')[..^".md".Length])
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>The guide slugs that the sidebar links, without an anchor or an extension.</summary>
    private static HashSet<string> SidebarLinks()
    {
        var config = File.ReadAllText(ConfigPath);
        var start = config.IndexOf("sidebar:", StringComparison.Ordinal);
        Assert.True(start >= 0, "spikes/docs-site/.vitepress/config.mjs has no 'sidebar:'");
        var sidebar = config[start..];

        return GroupSlug().Matches(sidebar).Select(match => match.Groups["slug"].Value)
            .Concat(LiteralLink().Matches(sidebar).Select(match => match.Groups["slug"].Value))
            .Select(slug => Regex.Replace(slug.Split('#')[0], @"\.(md|html)$", ""))
            .ToHashSet(StringComparer.Ordinal);
    }

    [GeneratedRegex(@"\[\s*'[^']*'\s*,\s*'(?<slug>[^'/][^']*)'\s*\]")]
    private static partial Regex GroupSlug();

    [GeneratedRegex(@"'/docs/guide/(?<slug>[^']+)'")]
    private static partial Regex LiteralLink();
}
