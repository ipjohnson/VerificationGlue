using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Tests for OutputDirectorySpecs, which starts the fixture from another directory. The build copies
/// <c>output-directory-rows.txt</c> to the output directory, so a relative path finds it only there. They are
/// explicit, because one fails on purpose.
/// </summary>
[Explicit]
public partial class OutputDirectoryTests
{
    private const string RowsFile = "output-directory-rows.txt";

    public static IEnumerable<string> Rows() => File.ReadAllLines(RowsFile);

    [VerifyTest]
    public void Finds_a_file_by_a_relative_path() => File.Exists(RowsFile).Should().BeTrue();

    [VerifyTest]
    [RowSource(nameof(Rows))]
    public void Gets_a_row_from_a_file(string row) => new[] { "first", "second" }.Should().Contain(row);

    [VerifyTest]
    [OwnProcess]
    public void Finds_a_file_by_a_relative_path_in_its_own_process() => File.Exists(RowsFile).Should().BeTrue();

    /// <summary>The middleware moves the child to another directory, and the data source still reads its file.</summary>
    [VerifyTest]
    [OwnProcess]
    [MarkedDirectory]
    [RowSource(nameof(Rows))]
    public void Runs_in_the_directory_of_its_middleware(string row)
    {
        File.Exists(MarkedDirectoryAttribute.Marker).Should().BeTrue();
        File.Exists(RowsFile).Should().BeFalse();
        new[] { "first", "second" }.Should().Contain(row);
    }

    [VerifyTest]
    public void Attaches_a_file_and_fails(TestContext context)
    {
        context.AddFile(RowsFile);
        File.Exists(RowsFile).Should().BeFalse();
    }
}

/// <summary>Starts the child in a new directory that holds a file named <see cref="Marker"/>.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MarkedDirectoryAttribute : Attribute, IOwnProcessMiddleware
{
    public const string Marker = "marker.txt";

    public async ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next)
    {
        var directory = Directory.CreateTempSubdirectory("vg-fixture-directory-");
        File.WriteAllText(Path.Combine(directory.FullName, Marker), "");
        context.WorkingDirectory = directory.FullName;
        try
        {
            await next();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
