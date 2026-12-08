using System.Reflection;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// Compiles the test sources of each sample and fixture project with each shape of <see cref="GeneratorHarness.Shapes"/>,
/// and compares every field of each registered <c>TestDescriptor</c> and the outcome of each test of
/// test/VerificationGlue.Tests.Fixture. "How the change is checked" in docs/design/tests.md describes the check.
/// </summary>
public class ShapeComparisonSpecs
{
    private const string Fixture = "test/VerificationGlue.Tests.Fixture";

    public static IEnumerable<string> Projects => ShapeProject.All.Select(project => project.Directory);

    [VerifyTest, RowSource(nameof(Projects))]
    public void Each_project_registers_the_same_descriptors_in_each_shape(string directory)
    {
        var builds = Build(directory);

        var problems = DescriptorFields.Differences(builds[0].Shape, builds[0].Descriptors(), builds[1].Shape, builds[1].Descriptors());
        problems.AddRange(builds[1].Files
            .Where(file => file.Key.EndsWith(".Tests.g.cs", StringComparison.Ordinal) && !file.Value.Contains("TestRegistry.AddClass(", StringComparison.Ordinal))
            .Select(file => file.Key[..^".Tests.g.cs".Length])
            .Order(StringComparer.Ordinal)
            .Select(name => $"{name}: the {builds[1].Shape} shape writes it as descriptors"));

        Assert.True(problems.Count == 0, $"{directory}:\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// Each project in samples and test that has a source file with <c>[VerifyTest]</c>, other than a .Specs project
    /// in test, is compared or excluded with a reason. A project in a folder of an excluded project is excluded with it.
    /// </summary>
    [VerifyTest]
    public void Compares_every_sample_and_fixture_project()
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

    [VerifyTest]
    public void Names_the_test_and_the_field_that_differ()
    {
        static object[] Descriptors(string limit, string extra) => Registrations.Descriptors(Registrations.Assembly($$"""
            using VerificationGlue.Tests;

            namespace Shop
            {
                public class OrderTests
                {
                    [VerifyTest]
                    [TimeLimit({{limit}})]
                    public void Limited() { }

                    [VerifyTest]
                    public void Plain() { }
                    {{extra}}
                }
            }
            """));

        var differences = DescriptorFields.Differences(
            "first",
            Descriptors("1000", ""),
            "second",
            Descriptors("2000", "[VerifyTest] public void Added() { }"));

        // The method's attributes differ too, because they hold the [TimeLimit].
        Assert.Contains("Shop.OrderTests.Added(): only the second shape registers it", differences);
        Assert.Contains("Shop.OrderTests.Limited(): TimeLimit is 1000 in the first shape and 2000 in the second shape", differences);
        Assert.Contains(differences, difference => difference.StartsWith("Shop.OrderTests.Limited(): CreateMethodAttributes is ", StringComparison.Ordinal));
        Assert.All(differences, difference => Assert.DoesNotContain("Shop.OrderTests.Plain()", difference, StringComparison.Ordinal));
        Assert.Equal(3, differences.Count);
    }

    [VerifyTest]
    public async Task Each_fixture_test_has_the_same_outcome_in_each_shape()
    {
        var builds = Build(Fixture);
        var descriptors = builds.Select(build => build.Descriptors()).ToArray();
        var runners = builds.Select((build, index) => build.Runner(descriptors[index])).ToArray();
        var others = descriptors[1].ToDictionary(Uid);

        var differences = new List<string>();
        foreach (var descriptor in descriptors[0])
        {
            var uid = Uid(descriptor);
            var expected = await Outcome(runners[0], descriptor);
            var actual = await Outcome(runners[1], others[uid]);
            if (expected != actual)
            {
                differences.Add($"{uid}: the {builds[0].Shape} shape gives\n{expected}\nand the {builds[1].Shape} shape gives\n{actual}");
            }
        }

        Assert.Equal(descriptors[0].Length, descriptors[1].Length);
        Assert.True(differences.Count == 0, string.Join("\n\n", differences));
    }

    private static ShapeBuild[] Build(string directory)
    {
        var project = ShapeProject.All.Single(project => project.Directory == directory);
        return GeneratorHarness.Shapes.Select(shape => ShapeBuild.Compile(project, shape.Name, shape.Properties)).ToArray();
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

    private static string Uid(object descriptor) => (string)descriptor.GetType().GetProperty("Uid")!.GetValue(descriptor)!;

    /// <summary>
    /// The failures, skip reason, attempt and output of a run of <paramref name="descriptor"/>, without its times. A run
    /// that fails on its time limit gives the first line of that failure, its skip reason, its attempt and whether
    /// it was superseded. Whether its code ends within the grace period, and whether its cleanup runs in time,
    /// depend on the load of the machine, and the threads that earlier blocked tests still hold.
    /// </summary>
    private static async Task<string> Outcome(object runner, object descriptor)
    {
        object outcome;
        try
        {
            outcome = await ShapeBuild.RunAsync(runner, descriptor);
        }
        catch (Exception exception)
        {
            return "throws " + Failure(exception is TargetInvocationException { InnerException: { } inner } ? inner : exception);
        }

        var failures = ((IEnumerable<Exception>)outcome.GetType().GetProperty("Failures")!.GetValue(outcome)!).ToList();
        var timedOut = failures.FirstOrDefault()?.GetType().Name == "TestTimeLimitException";
        List<string> lines = timedOut
            ? [failures[0].GetType().FullName + ": " + failures[0].Message.Split('\n')[0]]
            : failures.Select(Failure).ToList();
        foreach (var name in timedOut ? (string[])["SkipReason", "Attempt", "IsSuperseded"] : ["SkipReason", "Attempt", "IsSuperseded", "IsStillRunning"])
        {
            lines.Add(name + ": " + DescriptorFields.Text(outcome.GetType().GetProperty(name)!.GetValue(outcome), 0));
        }

        if (timedOut)
        {
            return string.Join("\n", lines);
        }

        var output = outcome.GetType().GetProperty("Output")!.GetValue(outcome)!;
        lines.Add("Output: " + output.GetType().GetProperty("Text")!.GetValue(output));
        return string.Join("\n", lines);
    }

    /// <summary>An exception and its inner exceptions as types and messages, without the stacks, which name the generated code.</summary>
    private static string Failure(Exception exception) =>
        exception.GetType().FullName + ": " + exception.Message + exception switch
        {
            AggregateException aggregate => string.Concat(aggregate.InnerExceptions.Select(inner => " [" + Failure(inner) + "]")),
            { InnerException: { } inner } => " [" + Failure(inner) + "]",
            _ => "",
        };
}
