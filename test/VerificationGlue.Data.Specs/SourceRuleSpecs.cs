using System.Reflection;

namespace VerificationGlue.Data.Specs;

/// <summary>
/// A seed gives the same values on every platform only while no draw uses <see cref="Random"/>, whose seeded output
/// belongs to the runtime, or a function such as <see cref="Math.Log(double)"/> whose last bit can differ by platform.
/// </summary>
public class SourceRuleSpecs
{
    private static readonly string[] Forbidden =
    [
        "System.Random", "new Random", "Random.Shared",
        "Math.Log", "Math.Pow", "Math.Exp", "Math.Sqrt", "Math.Sin", "Math.Cos", "Math.Tan", "MathF.",
    ];

    [VerifyTest]
    public void The_package_calls_no_runtime_random_number_generator_or_transcendental_function()
    {
        var files = Directory.GetFiles(PackageDirectory(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                           && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();

        var found = files
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line: line.Trim(), number: index + 1)))
            .Where(entry => !entry.line.StartsWith("//", StringComparison.Ordinal))
            .SelectMany(entry => Forbidden.Where(name => entry.line.Contains(name, StringComparison.Ordinal))
                .Select(name => $"{Path.GetFileName(entry.file)}:{entry.number} uses {name}"))
            .ToList();

        Assert.Contains(files, file => file.EndsWith("GenerateSource.cs", StringComparison.Ordinal));
        Assert.Empty(found);
    }

    private static string PackageDirectory()
    {
        var project = typeof(SourceRuleSpecs).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "VerificationGlue.ProjectDirectory").Value!;
        return Path.GetFullPath(Path.Combine(project, "..", "..", "src", "VerificationGlue.Data"));
    }
}
