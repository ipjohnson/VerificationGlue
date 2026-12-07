using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ColdBuild;

/// <summary>
/// The <c>--suites</c> mode: writes the six suites of docs/design/comparison.md from test/ColdBuild/Suites into the
/// work folder and lists their projects in <c>suites.json</c>. With <c>--check</c>, it then builds every project and
/// runs it: each suite passes with the number of tests it was written with, the failing test fails, and each break
/// test fails.
/// </summary>
public static partial class ComparisonSuites
{
    public static int Run(SuiteSize size, string? packages, bool check, string output, string work)
    {
        var projects = Write(size, packages, output, work);
        return check ? Check(projects) : 0;
    }

    /// <summary>The folder of the suite folders that the build copies next to the harness.</summary>
    public static string SuitesFolder => Path.Combine(AppContext.BaseDirectory, "Suites");

    /// <summary>Writes every suite into <paramref name="work"/> and lists their projects in <c>suites.json</c>.</summary>
    public static IReadOnlyList<SuiteProject> Write(SuiteSize size, string? packages, string output, string work)
    {
        var suites = SuitesFolder;
        var feed = Path.GetFullPath(packages ?? throw new ArgumentException("--suites needs --packages, the folder that holds the packed VerificationGlue, VerificationGlue.Mocks and VerificationGlue.Tests packages."));
        var version = SuiteWriter.FeedVersion(feed);

        // The packed version keeps its number from one commit to the next, so a package folder of its own keeps an earlier pack out.
        var packageFolder = Path.Combine(output, "packages");
        if (Directory.Exists(packageFolder))
        {
            foreach (var stale in Directory.GetDirectories(packageFolder, "verificationglue*"))
            {
                Directory.Delete(stale, recursive: true);
            }
        }

        var repositoryConfig = SuiteTemplate.ReadText(Path.Combine(AppContext.BaseDirectory, "repository.NuGet.config"));
        File.WriteAllText(Path.Combine(work, "NuGet.config"), SuiteWriter.NuGetConfig(repositoryConfig, feed, packageFolder));
        var writer = new SuiteWriter(SharedTexts.Load(suites), version);
        var projects = SuiteTemplate.Names.SelectMany(name => writer.Write(SuiteTemplate.Load(suites, name), size, work)).ToArray();
        Console.WriteLine($"Wrote {size.Tests:N0} tests in {size.Classes:N0} classes and {size.Assemblies} assemblies, with checks bodies and with empty bodies, the failing test and the break tests, for each of {SuiteTemplate.Names.Count} suites under {work}. VerificationGlue.Tests is {version} from {feed}.");
        File.WriteAllText(Path.Combine(output, "suites.json"), JsonSerializer.Serialize(new
        {
            size.Tests,
            size.Assemblies,
            size.Classes,
            VerificationGlue = version,
            Projects = projects.Select(project => new
            {
                project.Suite,
                Kind = project.Kind.ToString(),
                project.Name,
                project.ProjectFile,
                project.Tests,
                FailingCheck = project.Check is { } failing ? new { File = SuiteWriter.FailingFile, failing.Line, failing.Text } : null,
            }),
        }, new JsonSerializerOptions { WriteIndented = true }));

        return projects;
    }

    /// <summary>
    /// Writes every suite whose framework supports Native AOT into <paramref name="work"/>, with the project file of
    /// <see cref="SuiteTemplate.AotProject"/>, to build and publish for <paramref name="runtimeIdentifier"/>. The
    /// NuGet.config that <see cref="Write"/> wrote in a parent folder applies to them.
    /// </summary>
    public static IReadOnlyList<SuiteProject> WriteAot(SuiteSize size, string? packages, string work, string runtimeIdentifier)
    {
        var suites = SuitesFolder;
        var version = SuiteWriter.FeedVersion(Path.GetFullPath(packages ?? throw new ArgumentException("--compare needs --packages, the folder that holds the packed VerificationGlue packages.")));
        var writer = new SuiteWriter(SharedTexts.Load(suites), version);
        var templates = SuiteTemplate.Names.Select(name => SuiteTemplate.Load(suites, name)).Where(template => template.AotProject is not null).ToArray();
        var projects = templates.SelectMany(template => writer.Write(template, size, work, runtimeIdentifier)).ToArray();
        Console.WriteLine($"Wrote the suites of {string.Join(", ", templates.Select(template => ComparisonReport.SuiteName(template.Name)))} under Native AOT for {runtimeIdentifier} under {work}.");
        return projects;
    }

    /// <summary>The tests a run of <paramref name="project"/> must report, and how many of them fail.</summary>
    public static RunCounts Expected(SuiteProject project) => project.Kind switch
    {
        SuiteProjectKind.Failing or SuiteProjectKind.Breaks => new(project.Tests, project.Tests),
        _ => new(project.Tests, 0),
    };

    /// <summary>
    /// The counts in the summary a test executable prints at its end: <c>total: 10</c> and <c>failed: 0</c> from the
    /// Microsoft Testing Platform, or <c>Total: 10, Errors: 0, Failed: 0</c> from the xunit v3 command line.
    /// </summary>
    public static RunCounts? ParseCounts(string output)
    {
        var total = Total().Matches(output);
        var failed = Failed().Matches(output);
        return total.Count == 0 || failed.Count == 0
            ? null
            : new(int.Parse(total[^1].Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(failed[^1].Groups[1].Value, CultureInfo.InvariantCulture));
    }

    /// <summary>Restores, builds and runs each project, and fails when one does not run as <see cref="Expected"/> says.</summary>
    internal static int Check(IReadOnlyList<SuiteProject> projects)
    {
        var wrong = new List<string>();
        foreach (var project in projects)
        {
            Program.Dotnet("restore", project.ProjectFile, "--nologo", "-v:q");
            Program.Dotnet("build", project.ProjectFile, "-c", "Release", "--no-restore", "--nologo", "-v:q");
            var (counts, exitCode, text) = IsExecutable(project) ? RunExecutable(project) : (RunLibrary(project.Assembly), (int?)null, "");
            var expected = Expected(project);
            Console.WriteLine($"{project.Suite}/{project.Name}: {counts?.Total.ToString(CultureInfo.InvariantCulture) ?? "no"} tests, {counts?.Failed.ToString(CultureInfo.InvariantCulture) ?? "no"} failed, exit code {exitCode?.ToString(CultureInfo.InvariantCulture) ?? "none"}.");
            if (counts != expected || (exitCode is { } code && code == 0 != (expected.Failed == 0)))
            {
                wrong.Add($"{project.Suite}/{project.Name} ran {counts?.ToString() ?? "no summary"} with exit code {exitCode}, and {expected} was expected.\n{text}");
            }
        }

        foreach (var message in wrong)
        {
            Console.Error.WriteLine(message);
        }

        Console.WriteLine(wrong.Count == 0 ? $"All {projects.Count} projects ran as written." : $"{wrong.Count} of {projects.Count} projects did not run as written.");
        return wrong.Count == 0 ? 0 : 1;
    }

    /// <summary>Whether the built assembly of <paramref name="project"/> has an entry point. The plain library has none.</summary>
    internal static bool IsExecutable(SuiteProject project)
    {
        using var stream = File.OpenRead(project.Assembly);
        using var pe = new PEReader(stream);
        return pe.PEHeaders.CorHeader!.EntryPointTokenOrRelativeVirtualAddress != 0;
    }

    /// <summary>
    /// Runs the test executable of <paramref name="project"/>, the app host or the published binary, with
    /// <paramref name="args"/> and reads the counts of its summary.
    /// </summary>
    internal static (RunCounts? Counts, int? ExitCode, string Output) RunExecutable(SuiteProject project, params IEnumerable<string> args)
    {
        var host = project.Executable;
        var info = new ProcessStartInfo(host) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = project.Directory };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info)!;
        var stderr = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEnd();
        if (!process.WaitForExit(TimeSpan.FromMinutes(10)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{host} ran for over 10 minutes.");
        }

        var text = stdout + stderr.Result;
        return (ParseCounts(text), process.ExitCode, text);
    }

    /// <summary>
    /// The plain library has no runner, so this calls each public method of each class with a public constructor
    /// that takes nothing. <c>Order</c> has none.
    /// </summary>
    internal static RunCounts RunLibrary(string assembly)
    {
        var context = new AssemblyLoadContext(assembly, isCollectible: true);
        try
        {
            var total = 0;
            var failed = 0;
            foreach (var type in context.LoadFromAssemblyPath(assembly).GetExportedTypes().Where(type => type.GetConstructor(Type.EmptyTypes) is not null))
            {
                var instance = Activator.CreateInstance(type);
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    total++;
                    try
                    {
                        method.Invoke(instance, null);
                    }
                    catch (TargetInvocationException)
                    {
                        failed++;
                    }
                }
            }

            return new(total, failed);
        }
        finally
        {
            context.Unload();
        }
    }

    [GeneratedRegex(@"\btotal:\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Total();

    [GeneratedRegex(@"\bfailed:\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Failed();
}

/// <summary>The tests a run reported and how many of them failed.</summary>
public sealed record RunCounts(int Total, int Failed);
