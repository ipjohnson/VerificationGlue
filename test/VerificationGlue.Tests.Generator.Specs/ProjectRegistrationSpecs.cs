namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// Compiles the test sources of each sample and fixture project with the generators of its build, and reads every
/// field of each registered <c>TestDescriptor</c>. test/VerificationGlue.Tests.Specs runs the tests of
/// test/VerificationGlue.Tests.Fixture and checks their outcomes.
/// </summary>
public class ProjectRegistrationSpecs
{
    public static IEnumerable<string> Projects => ShapeProject.All.Select(project => project.Directory);

    /// <summary>The fields that read an attribute whose constructor throws on purpose, by project.</summary>
    private static readonly Dictionary<string, string[]> ThrowsOnPurpose = new()
    {
        ["test/VerificationGlue.Tests.Fixture"] =
        [
            "\"Fixture.AllocationModeTests.Refuses_a_negative_tolerance()\": CreateMethodAttributes throws System.ArgumentOutOfRangeException(\"Tolerance is the bytes that the count may differ from Bytes by, 0 or more. (Parameter 'Tolerance')\")",
            "\"Fixture.AllocationTests.Refuses_0_operations()\": CreateMethodAttributes throws System.ArgumentOutOfRangeException(\"Operations is the calls of the body in one measured run, 1 or more. (Parameter 'Operations')\")",
            "\"Fixture.BrokenClassTests.Broken_class_first()\": CreateClassAttributes throws System.InvalidOperationException(\"The class attribute constructor failed.\")",
            "\"Fixture.BrokenClassTests.Broken_class_second()\": CreateClassAttributes throws System.InvalidOperationException(\"The class attribute constructor failed.\")",
            "\"Fixture.FailingTests.Has_an_attribute_that_throws(VerificationGlue.Tests.TestContext)\": CreateMethodAttributes throws System.InvalidOperationException(\"The attribute constructor failed.\")",
        ],
    };

    [VerifyTest, RowSource(nameof(Projects))]
    public void Each_project_compiles_and_registers_its_tests(string directory)
    {
        var build = ShapeBuild.Compile(ShapeProject.All.Single(project => project.Directory == directory));
        var descriptors = build.Descriptors();

        var problems = new List<string>();
        var uids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var descriptor in descriptors)
        {
            var fields = DescriptorFields.Of(descriptor);
            var uid = fields["Uid"];
            if (!uids.Add(uid))
            {
                problems.Add($"{uid} is registered twice");
            }

            problems.AddRange(fields
                .Where(field => field.Value.StartsWith("throws ", StringComparison.Ordinal))
                .Select(field => $"{uid}: {field.Key} {field.Value}"));
        }

        Assert.NotEmpty(descriptors);
        Assert.True(
            problems.SequenceEqual(ThrowsOnPurpose.GetValueOrDefault(directory, [])),
            $"{directory}:\n" + string.Join("\n", problems));

        // The attributes are created in the load context of the build, which unloads once nothing holds it.
        GC.KeepAlive(build);
    }

    /// <summary>
    /// Each project in samples and test that has a source file with <c>[VerifyTest]</c>, other than a .Specs project
    /// in test, is compiled or excluded with a reason. A project in a folder of an excluded project is excluded with it.
    /// </summary>
    [VerifyTest]
    public void Compiles_every_sample_and_fixture_project()
    {
        var projects = new[] { "samples", "test" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(GeneratorHarness.RepositoryRoot, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => File.ReadAllText(path).Contains("[VerifyTest", StringComparison.Ordinal))
            .Select(ProjectOf)
            .OfType<string>()
            .Where(project => !(project.StartsWith("test/", StringComparison.Ordinal) && project.EndsWith(".Specs", StringComparison.Ordinal)))
            .Where(project => !ShapeProject.Excluded.Keys.Any(excluded => project.StartsWith(excluded + "/", StringComparison.Ordinal)))
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            projects,
            ShapeProject.All.Select(project => project.Directory).Concat(ShapeProject.Excluded.Keys).Order(StringComparer.Ordinal));
    }

    /// <summary>The directory of the nearest project file above <paramref name="path"/>, relative to the repository, or null when none is.</summary>
    private static string? ProjectOf(string path)
    {
        for (var directory = new DirectoryInfo(Path.GetDirectoryName(path)!); directory is not null && directory.FullName.Length > GeneratorHarness.RepositoryRoot.Length; directory = directory.Parent)
        {
            if (directory.EnumerateFiles("*.csproj").Any())
            {
                return Path.GetRelativePath(GeneratorHarness.RepositoryRoot, directory.FullName).Replace(Path.DirectorySeparatorChar, '/');
            }
        }

        return null;
    }
}
