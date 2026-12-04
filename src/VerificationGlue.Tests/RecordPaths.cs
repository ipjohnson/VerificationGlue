using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;

namespace VerificationGlue.Tests;

/// <summary>
/// The paths a failure record writes, from the metadata that VerificationGlue.Tests.targets adds to the
/// test assembly: the record root, the test project's folder and each referenced project's folder by
/// assembly name. A path under the root is written relative to it, and any other path in full.
/// </summary>
internal sealed class RecordPaths
{
    private static readonly ConcurrentDictionary<Assembly, RecordPaths> s_paths = new();

    private readonly string? _root;
    private readonly string? _projectDirectory;
    private readonly Dictionary<string, string> _references = new(StringComparer.Ordinal);

    private RecordPaths(Assembly assembly)
    {
        foreach (var metadata in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            switch (metadata.Key)
            {
                case "VerificationGlue.Record.Root" when !string.IsNullOrEmpty(metadata.Value):
                    _root = Normalize(metadata.Value).TrimEnd('/');
                    break;
                case "VerificationGlue.Record.Project" when !string.IsNullOrEmpty(metadata.Value):
                    _projectDirectory = Normalize(metadata.Value).TrimEnd('/');
                    break;
                case "VerificationGlue.Record.ProjectReference" when metadata.Value?.IndexOf('|') is > 0 and var bar:
                    var project = Normalize(metadata.Value.Substring(bar + 1));
                    var slash = project.LastIndexOf('/');
                    _references[metadata.Value.Substring(0, bar)] = slash < 0 ? project : project.Substring(0, slash);
                    break;
            }
        }
    }

    public static RecordPaths For(Assembly assembly) => s_paths.GetOrAdd(assembly, static assembly => new RecordPaths(assembly));

    /// <summary>The test project's folder as the record writes it, or null when the build did not say.</summary>
    public string? Project => _projectDirectory is null ? null : Relative(_projectDirectory);

    /// <summary>
    /// <paramref name="path"/> as the record writes it. A path that a deterministic build mapped to
    /// <c>/_/</c> loses that prefix. A relative path, which tier 3 writes from the project folder, is
    /// written from the root.
    /// </summary>
    public string Relative(string path)
    {
        var normalized = Normalize(path);
        if (normalized.StartsWith("/_/", StringComparison.Ordinal))
        {
            return normalized.Substring(3);
        }

        if (!IsRooted(normalized))
        {
            return _projectDirectory is null ? normalized : Relative(_projectDirectory + "/" + normalized);
        }

        return _root is not null && normalized.StartsWith(_root + "/", StringComparison.OrdinalIgnoreCase)
            ? normalized.Substring(_root.Length + 1)
            : normalized;
    }

    /// <summary>The folder of the referenced project that builds <paramref name="type"/>, or null when the test project does not reference it.</summary>
    public string? ProjectOf(Type type) =>
        type.Assembly.GetName().Name is { } name && _references.TryGetValue(name, out var directory) && !FailureFrames.IsOurs(name)
            ? Relative(directory)
            : null;

    private static string Normalize(string path) => path.Replace('\\', '/');

    private static bool IsRooted(string path) => path.StartsWith("/", StringComparison.Ordinal) || (path.Length > 1 && path[1] == ':');
}
