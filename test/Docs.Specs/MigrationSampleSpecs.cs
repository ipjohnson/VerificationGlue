namespace Docs.Specs;

/// <summary>
/// docs/guide/migrate-from-fluentassertions.md says a test moves from FluentAssertions by changing its
/// using directive. The two sides of its sample hold the same test code apart from the using directives
/// and the snippet regions, and CI runs both.
/// </summary>
public class MigrationSampleSpecs
{
    [VerifyTest]
    public void The_FluentAssertions_sample_differs_only_in_its_using_directives()
    {
        var sample = Path.Combine(RepositoryRoot.Path, "samples", "MigrateFromFluentAssertions");

        var before = Code(Path.Combine(sample, "Before", "OrderTests.cs"));
        var after = Code(Path.Combine(sample, "After", "OrderTests.cs"));

        Assert.Equal(before, after);
    }

    private static IReadOnlyList<string> Code(string file) =>
        File.ReadAllLines(file)
            .Select(line => line.Trim())
            .Where(line => !line.StartsWith("using ", StringComparison.Ordinal) && !line.StartsWith("#region", StringComparison.Ordinal) && !line.StartsWith("#endregion", StringComparison.Ordinal))
            .ToList();
}
