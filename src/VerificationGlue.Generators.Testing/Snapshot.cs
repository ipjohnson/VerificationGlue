using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Generators.Testing;

/// <summary>
/// Compares text with a file named <c>Snapshots/{SpecsClass}.{Spec}.verified.txt</c> in the specs
/// project. On a difference it writes the actual text next to it as <c>.received.txt</c> and throws
/// with the lines that differ. Set <c>VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1</c> to write the actual text
/// as the verified file. It has no effect while a CI variable such as <c>CI</c> is set.
/// </summary>
/// <remarks>
/// <c>VerifySnapshot</c> in the VerificationGlue package compares files the same way, for any text a
/// test produces.
/// </remarks>
public static class Snapshot
{
    /// <summary>The environment variable that accepts the actual text when it is <c>1</c>.</summary>
    public const string AcceptVariable = SnapshotFile.AcceptVariable;

    /// <summary>
    /// The key of the <see cref="AssemblyMetadataAttribute"/> that holds the directory of the specs
    /// project. The package's <c>build/VerificationGlue.Generators.Testing.props</c> adds it.
    /// </summary>
    public const string ProjectDirectoryKey = SnapshotFile.ProjectDirectoryKey;

    /// <summary>
    /// Compares <paramref name="actual"/> with the verified file of <paramref name="spec"/> in
    /// <paramref name="specs"/>. Line endings and a final line break do not count.
    /// </summary>
    /// <exception cref="SnapshotMismatchException">The text differs from the verified file, or the file does not exist.</exception>
    public static void Match(Type specs, string spec, string actual)
    {
        var directory = Path.Combine(ProjectDirectory(specs.Assembly), "Snapshots");
        var name = $"{specs.Name}.{spec}";
        var result = SnapshotFile.Compare(directory, name, "txt", actual);
        if (!result.Passed)
        {
            throw new SnapshotMismatchException($"Snapshot {name} does not match: {result.Problem}\n  {string.Join("\n  ", result.Details)}");
        }
    }

    private static string ProjectDirectory(Assembly assembly) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>().SingleOrDefault(attribute => attribute.Key == ProjectDirectoryKey)?.Value
        ?? throw new InvalidOperationException($"{assembly.GetName().Name} has no {ProjectDirectoryKey} assembly metadata. A project that references the VerificationGlue.Generators.Testing package gets it from the package's build props.");
}

/// <summary>Thrown by <see cref="Snapshot.Match"/> when the text differs from the verified file.</summary>
/// <param name="message">The paths of the verified and received files and the lines that differ.</param>
public sealed class SnapshotMismatchException(string message) : Exception(message);

/// <summary>Snapshots of a generator run: its diagnostics, then each generated file in output order.</summary>
public static class GeneratorSnapshot
{
    /// <summary>The text of a run: each generator's diagnostics, then each generated file with its hint name.</summary>
    public static string Render(GeneratorDriverRunResult run)
    {
        var text = new StringBuilder();
        foreach (var result in run.Results)
        {
            text.Append("// Generator: ").Append(result.Generator.GetGeneratorType().FullName).Append('\n');
            text.Append("// Diagnostics:").Append(result.Diagnostics.IsEmpty ? " none" : "").Append('\n');
            foreach (var diagnostic in result.Diagnostics)
            {
                text.Append("//   ").Append(diagnostic.ToString()).Append('\n');
            }

            foreach (var source in result.GeneratedSources)
            {
                text.Append('\n').Append("// File: ").Append(source.HintName).Append('\n');
                text.Append(source.SourceText.ToString().TrimEnd()).Append('\n');
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// Compares <see cref="Render"/> of <paramref name="run"/> with
    /// <c>Snapshots/{TSpecs}.{spec}.verified.txt</c>, where <paramref name="spec"/> defaults to the calling method.
    /// </summary>
    /// <exception cref="SnapshotMismatchException">The output differs from the verified file, or the file does not exist.</exception>
    public static void Match<TSpecs>(GeneratorDriverRunResult run, [CallerMemberName] string spec = "") =>
        Snapshot.Match(typeof(TSpecs), spec, Render(run));
}
