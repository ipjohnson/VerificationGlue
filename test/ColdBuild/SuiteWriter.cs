using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ColdBuild;

/// <summary>What a project of a comparison suite holds.</summary>
public enum SuiteProjectKind
{
    /// <summary>Tests with the setup of Suites/Shared/Setup.txt and the suite's Checks.txt.</summary>
    Checks,

    /// <summary>The same tests with empty bodies.</summary>
    Empty,

    /// <summary>The one failing test of Failing.cs, kept apart for the failure table.</summary>
    Failing,

    /// <summary>One test for each check, with the setup of Suites/Shared/Breaks.txt that breaks it. Each test must fail.</summary>
    Breaks,
}

/// <summary>The size of a suite: <see cref="Tests"/> tests over <see cref="Assemblies"/> assemblies, ten to a class.</summary>
public sealed record SuiteSize(int Tests, int Assemblies)
{
    public const int TestsPerClass = 10;

    /// <summary>The size the design sets: 10,000 tests in three assemblies of 3,334, 3,333 and 3,333.</summary>
    public static SuiteSize Default { get; } = new(10_000, 3);

    public int TestsIn(int assembly) => (Tests / Assemblies) + (assembly < Tests % Assemblies ? 1 : 0);

    public int ClassesIn(int assembly) => (TestsIn(assembly) + TestsPerClass - 1) / TestsPerClass;

    public int Classes => Enumerable.Range(0, Assemblies).Sum(ClassesIn);
}

/// <summary>The text that every suite shares and no suite folder changes: Suites/Shared.</summary>
public sealed record SharedTexts(string Order, string Setup, string Failing, IReadOnlyList<string> Breaks)
{
    public static SharedTexts Load(string suites)
    {
        string Read(string name) => SuiteTemplate.ReadText(Path.Combine(suites, "Shared", name));
        return new(Read("Order.cs"), Read("Setup.txt"), Read("Failing.txt"), SuiteTemplate.Lines(Read("Breaks.txt")));
    }
}

/// <summary>One folder of test/ColdBuild/Suites: the text of one framework's suite, with its placeholders.</summary>
public sealed record SuiteTemplate(
    string Name,
    string Project,
    string Class,
    string Test,
    string EmptyTest,
    IReadOnlyList<string> Checks,
    string Failing,
    IReadOnlyList<(string Path, string Text)> Files)
{
    /// <summary>The suite folders, in the order the comparison lists them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["Plain", "XunitV3", "NUnit", "MSTest", "TUnit", "VerificationGlue"];

    public static SuiteTemplate Load(string suites, string name)
    {
        var folder = Path.Combine(suites, name);
        string Read(string file, params string[] placeholders)
        {
            var text = ReadText(Path.Combine(folder, file));
            foreach (var placeholder in placeholders)
            {
                if (!text.Contains($"${placeholder}$", StringComparison.Ordinal))
                {
                    throw new InvalidDataException($"Suites/{name}/{file} has no ${placeholder}$.");
                }
            }

            return text;
        }

        var files = Path.Combine(folder, "Files");
        string[] Arguments(string file, params string[] placeholders) =>
            File.Exists(Path.Combine(folder, file)) ? Lines(Read(file, placeholders)).Select(line => line.Trim()).ToArray() : [];
        var project = Read("Project.csproj");
        var noNativeAot = File.Exists(Path.Combine(folder, NoNativeAotFile)) ? Read(NoNativeAotFile).Trim() : null;
        return new SuiteTemplate(
            name,
            project,
            Read("Class.cs", "Namespace", "Class", "Tests"),
            Read("Test.cs", "Test", "Setup", "Checks"),
            Read("EmptyTest.cs", "Test"),
            Lines(Read("Checks.txt")),
            Read("Failing.cs", "Setup"),
            Directory.Exists(files)
                ? Directory.GetFiles(files).Order(StringComparer.Ordinal).Select(file => (Path.GetFileName(file), ReadText(file))).ToArray()
                : [])
        {
            ListTests = Arguments(ListTestsFile),
            OneTest = Arguments(OneTestFile, "Test"),
            NoNativeAot = noNativeAot,
            AotProject = noNativeAot is not null ? null : File.Exists(Path.Combine(folder, AotProjectFile)) ? Read(AotProjectFile) : WithPublishAot(name, project),
        };
    }

    public const string ListTestsFile = "ListTests.txt";

    public const string OneTestFile = "OneTest.txt";

    public const string AotProjectFile = "Project.Aot.csproj";

    public const string NoNativeAotFile = "NoNativeAot.md";

    /// <summary>
    /// Why the framework cannot publish its suite with Native AOT, from <see cref="NoNativeAotFile"/>. Null when it
    /// can, and then <see cref="AotProject"/> is set.
    /// </summary>
    public string? NoNativeAot { get; init; }

    /// <summary>
    /// The project file under Native AOT: <see cref="AotProjectFile"/> when the folder has one, and otherwise
    /// <see cref="Project"/> with <c>PublishAot</c> set in its first property group. Null when the framework has no
    /// Native AOT support.
    /// </summary>
    public string? AotProject { get; init; }

    /// <summary>Adds <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> as the last property of the first property group of <paramref name="project"/>.</summary>
    public static string WithPublishAot(string name, string project)
    {
        var end = project.IndexOf("</PropertyGroup>", StringComparison.Ordinal);
        if (end < 0)
        {
            throw new InvalidDataException($"Suites/{name}/Project.csproj has no property group to set PublishAot in.");
        }

        var lineStart = project.LastIndexOf('\n', end) + 1;
        var indent = project[lineStart..end];
        return string.Concat(project.AsSpan(0, lineStart), $"{indent}  <PublishAot>true</PublishAot>\n", project.AsSpan(lineStart));
    }

    /// <summary>
    /// The arguments of the test executable that list its tests, one to a line of <see cref="ListTestsFile"/>. Empty for
    /// the plain library, which has no executable.
    /// </summary>
    public IReadOnlyList<string> ListTests { get; init; } = [];

    /// <summary>
    /// The arguments of the test executable that run one test, one to a line of <see cref="OneTestFile"/>, with
    /// <c>$Namespace$</c>, <c>$Class$</c> and <c>$Test$</c>. Empty for the plain library, which has no executable.
    /// </summary>
    public IReadOnlyList<string> OneTest { get; init; } = [];

    /// <summary>The arguments of <see cref="OneTest"/> for test <paramref name="test"/> of project <paramref name="name"/>.</summary>
    public IReadOnlyList<string> OneTestArguments(string name, int test) =>
        OneTest.Select(argument => SuiteWriter.Fill(
            argument,
            ("Namespace", name),
            ("Class", $"OrderTests{test / SuiteSize.TestsPerClass}"),
            ("Test", $"Test{test}"))).ToArray();

    internal static string ReadText(string path) => File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);

    internal static IReadOnlyList<string> Lines(string text) => text.Split('\n').Where(line => line.Trim().Length > 0).ToArray();
}

/// <summary>
/// A project the writer wrote. <see cref="Check"/> is set on the failing project only. <see cref="RuntimeIdentifier"/>
/// is set on a project under Native AOT, which builds and publishes for that runtime.
/// </summary>
public sealed record SuiteProject(string Suite, SuiteProjectKind Kind, string Name, string ProjectFile, int Tests, FailingCheck? Check, string? RuntimeIdentifier = null)
{
    public string Directory => Path.GetDirectoryName(ProjectFile)!;

    /// <summary>The output folder of a Release build: <c>bin/Release/net10.0</c>, and under Native AOT the folder of the runtime in it.</summary>
    public string Output => RuntimeIdentifier is null
        ? Path.Combine(Directory, "bin", "Release", "net10.0")
        : Path.Combine(Directory, "bin", "Release", "net10.0", RuntimeIdentifier);

    /// <summary>The folder <c>dotnet publish</c> writes under Native AOT.</summary>
    public string PublishFolder => Path.Combine(Output, "publish");

    /// <summary>The folder of the native code that the Native AOT compiler writes, which a publish skips when it is current.</summary>
    public string NativeFolder => Path.Combine(Directory, "obj", "Release", "net10.0", RuntimeIdentifier ?? "", "native");

    /// <summary>The assembly of a Release build.</summary>
    public string Assembly => Path.Combine(Output, Name + ".dll");

    /// <summary>The app host of a Release build, which a test project has and the plain library does not.</summary>
    public string Host => Path.Combine(Output, Name + ExecutableSuffix);

    /// <summary>The test executable that the measures run: the app host under the JIT, and the published binary under Native AOT.</summary>
    public string Executable => RuntimeIdentifier is null ? Host : Path.Combine(PublishFolder, Name + ExecutableSuffix);

    /// <summary>The arguments that give <c>dotnet restore</c>, <c>build</c> and <c>publish</c> the runtime of a project under Native AOT.</summary>
    public IReadOnlyList<string> RuntimeArguments => RuntimeIdentifier is null ? [] : ["-r", RuntimeIdentifier];

    private static string ExecutableSuffix => OperatingSystem.IsWindows() ? ".exe" : "";
}

/// <summary>The line of the failing check in the written <see cref="SuiteWriter.FailingFile"/>, for the failure table.</summary>
public sealed record FailingCheck(int Line, string Text);

/// <summary>
/// Writes the comparison suites of docs/design/comparison.md from the folders of test/ColdBuild/Suites. Each suite
/// gets the same tests: <see cref="SuiteSize.Tests"/> tests with checks bodies and the same tests with empty bodies,
/// over <see cref="SuiteSize.Assemblies"/> projects each, then a project with the one failing test and a project
/// with one breaking test for each check. Test <c>n</c> of a project is <c>Test{n}</c> in class
/// <c>OrderTests{n / 10}</c>, with id <c>n + 1</c> and name <c>order{n}</c>.
/// </summary>
public sealed partial class SuiteWriter(SharedTexts shared, string verificationGlueVersion)
{
    public const string FailingFile = "Failing.cs";

    private const string FailingClass = "FailingTests";

    private const string BreaksClass = "BreakTests";

    /// <summary>
    /// Writes every project of <paramref name="suite"/> under <c>work/{suite.Name}</c>. With
    /// <paramref name="aotRuntimeIdentifier"/>, each project is the suite's <see cref="SuiteTemplate.AotProject"/>,
    /// built and published for that runtime.
    /// </summary>
    public IReadOnlyList<SuiteProject> Write(SuiteTemplate suite, SuiteSize size, string work, string? aotRuntimeIdentifier = null)
    {
        var aot = aotRuntimeIdentifier is not null;
        if (aot && suite.AotProject is null)
        {
            throw new InvalidOperationException($"Suites/{suite.Name} has no Native AOT support: {suite.NoNativeAot}");
        }

        if (suite.Checks.Count != shared.Breaks.Count)
        {
            throw new InvalidDataException($"Suites/{suite.Name}/Checks.txt has {suite.Checks.Count} checks, and Suites/Shared/Breaks.txt breaks {shared.Breaks.Count}.");
        }

        var projects = new List<SuiteProject>();
        foreach (var kind in Enum.GetValues<SuiteProjectKind>())
        {
            var count = kind is SuiteProjectKind.Checks or SuiteProjectKind.Empty ? size.Assemblies : 1;
            for (var index = 0; index < count; index++)
            {
                var name = ProjectName(kind, index);
                var tests = kind switch
                {
                    SuiteProjectKind.Failing => 1,
                    SuiteProjectKind.Breaks => shared.Breaks.Count,
                    _ => size.TestsIn(index),
                };
                var directory = Path.Combine(work, suite.Name, name);
                System.IO.Directory.CreateDirectory(directory);
                FailingCheck? check = null;
                foreach (var (path, text) in Files(suite, kind, name, tests, aot))
                {
                    File.WriteAllText(Path.Combine(directory, path), text);
                    if (kind == SuiteProjectKind.Failing && path == FailingFile)
                    {
                        check = FindFailingCheck(text);
                    }
                }

                projects.Add(new(suite.Name, kind, name, Path.Combine(directory, name + ".csproj"), tests, check, aotRuntimeIdentifier));
            }
        }

        return projects;
    }

    public static string ProjectName(SuiteProjectKind kind, int index) =>
        kind is SuiteProjectKind.Checks or SuiteProjectKind.Empty ? $"{kind}{index}" : kind.ToString();

    /// <summary>The files of one project, by path in its folder. With <paramref name="aot"/>, the project file is the one under Native AOT.</summary>
    public IEnumerable<(string Path, string Text)> Files(SuiteTemplate suite, SuiteProjectKind kind, string name, int tests, bool aot = false)
    {
        var (projectName, project) = aot ? (SuiteTemplate.AotProjectFile, suite.AotProject!) : ("Project.csproj", suite.Project);
        yield return (name + ".csproj", NoPlaceholder(suite, projectName, Fill(project, ("VerificationGlueVersion", verificationGlueVersion))));
        if (kind != SuiteProjectKind.Empty)
        {
            yield return ("Order.cs", Fill(shared.Order, ("Namespace", name)));
        }

        switch (kind)
        {
            case SuiteProjectKind.Failing:
                yield return (FailingFile, Class(suite, name, FailingClass, [Fill(suite.Failing, ("Setup", shared.Failing))]));
                break;
            case SuiteProjectKind.Breaks:
                var breaks = shared.Breaks.Select((setup, check) => Test(suite, $"Break{check + 1}", check, setup, [suite.Checks[check]]));
                yield return (BreaksClass + ".cs", Class(suite, name, BreaksClass, breaks));
                break;
            default:
                for (var index = 0; index * SuiteSize.TestsPerClass < tests; index++)
                {
                    var numbers = Enumerable.Range(index * SuiteSize.TestsPerClass, Math.Min(SuiteSize.TestsPerClass, tests - (index * SuiteSize.TestsPerClass)));
                    var methods = numbers.Select(test => kind == SuiteProjectKind.Empty
                        ? Fill(suite.EmptyTest, ("Test", $"Test{test}"))
                        : Test(suite, $"Test{test}", test, shared.Setup, suite.Checks));
                    yield return ($"OrderTests{index}.cs", Class(suite, name, $"OrderTests{index}", methods));
                }

                break;
        }

        foreach (var file in suite.Files)
        {
            yield return file;
        }
    }

    /// <summary>
    /// The NuGet.config of the work folder: the repository's sources, the folder of packed VerificationGlue packages
    /// as the only source of VerificationGlue packages, and a package folder of the comparison's own.
    /// </summary>
    public static string NuGetConfig(string repositoryConfig, string feed, string packages)
    {
        var document = XDocument.Parse(repositoryConfig);
        var configuration = document.Root!;
        configuration.AddFirst(new XElement("config", Add("globalPackagesFolder", packages)));
        configuration.Element("packageSources")!.Add(Add("verificationglue", feed));
        configuration.Element("packageSourceMapping")?.Add(new XElement(
            "packageSource",
            new XAttribute("key", "verificationglue"),
            new XElement("package", new XAttribute("pattern", "VerificationGlue")),
            new XElement("package", new XAttribute("pattern", "VerificationGlue.*"))));
        return document + "\n";

        static XElement Add(string key, string value) => new("add", new XAttribute("key", key), new XAttribute("value", value));
    }

    /// <summary>The version of the VerificationGlue.Tests package in <paramref name="feed"/>.</summary>
    public static string FeedVersion(string feed)
    {
        const string prefix = "VerificationGlue.Tests.";
        var versions = Directory.GetFiles(feed, prefix + "*.nupkg")
            .Select(path => Path.GetFileNameWithoutExtension(path)[prefix.Length..])
            .Where(version => char.IsAsciiDigit(version[0]))
            .ToArray();
        return versions.Length == 1
            ? versions[0]
            : throw new InvalidOperationException($"{feed} holds {versions.Length} versions of VerificationGlue.Tests, and the comparison needs one.");
    }

    /// <summary>
    /// Replaces each <c>$Key$</c> with its value, in order. A value of more than one line gets the indent of the
    /// line it replaces on each line after its first. A placeholder left over fails.
    /// </summary>
    public static string Fill(string template, params (string Key, string Value)[] values)
    {
        var text = template;
        foreach (var (key, value) in values)
        {
            var token = $"${key}$";
            var lines = text.Split('\n');
            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index];
                if (line.Contains(token, StringComparison.Ordinal))
                {
                    var indent = line[..(line.Length - line.TrimStart().Length)];
                    lines[index] = line.Replace(token, value.TrimEnd('\n').Replace("\n", "\n" + indent, StringComparison.Ordinal), StringComparison.Ordinal);
                }
            }

            text = string.Join('\n', lines);
        }

        return text;
    }

    private static string Test(SuiteTemplate suite, string method, int test, string setup, IEnumerable<string> checks) =>
        Fill(
            suite.Test,
            ("Test", method),
            ("Setup", setup),
            ("Checks", string.Join('\n', checks)),
            ("Id", (test + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Name", $"order{test}"));

    private static string Class(SuiteTemplate suite, string name, string className, IEnumerable<string> methods)
    {
        var text = Fill(suite.Class, ("Namespace", name), ("Class", className), ("Tests", string.Join("\n\n", methods.Select(method => method.TrimEnd('\n')))));
        return NoPlaceholder(suite, className, text);
    }

    private static string NoPlaceholder(SuiteTemplate suite, string written, string text) =>
        Placeholder().Match(text) is { Success: true } left
            ? throw new InvalidDataException($"Suites/{suite.Name} leaves {left.Value} in {written}.")
            : text;

    /// <summary>The first line after the setup of Suites/Shared/Failing.txt, with its 1-based number.</summary>
    private FailingCheck FindFailingCheck(string text)
    {
        var lastSetupLine = SuiteTemplate.Lines(shared.Failing)[^1].Trim();
        var lines = text.Split('\n');
        var setup = Array.FindIndex(lines, line => line.Trim() == lastSetupLine);
        var check = Array.FindIndex(lines, setup + 1, line => line.Trim().Length > 0);
        return new(check + 1, lines[check].Trim());
    }

    [GeneratedRegex(@"\$[A-Za-z]+\$")]
    private static partial Regex Placeholder();
}
