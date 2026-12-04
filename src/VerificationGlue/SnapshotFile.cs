using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace VerificationGlue;

// This file is compiled into VerificationGlue and into VerificationGlue.Generators.Testing, which does
// not reference VerificationGlue, so both compare snapshots the same way.

/// <summary>What <see cref="SnapshotFile.Compare(string, string, string, string)"/> found.</summary>
internal sealed class SnapshotComparison
{
    internal SnapshotComparison(string verifiedPath, string receivedPath)
    {
        VerifiedPath = verifiedPath;
        ReceivedPath = receivedPath;
    }

    /// <summary>The path of the approved baseline.</summary>
    public string VerifiedPath { get; }

    /// <summary>The path the text is written to when it differs from the baseline.</summary>
    public string ReceivedPath { get; }

    /// <summary>True when the text matches the baseline, or was written as the baseline.</summary>
    public bool Passed => Problem is null;

    /// <summary>True when the text was written as the baseline because acceptance was on.</summary>
    public bool Accepted { get; internal set; }

    /// <summary>Why the comparison failed, or null when it passed.</summary>
    public string? Problem { get; internal set; }

    /// <summary>The lines under <see cref="Problem"/>: the two paths, the difference and how to approve it.</summary>
    public List<string> Details { get; } = new();
}

/// <summary>Compares text with a verified file and writes the received file next to it.</summary>
internal static class SnapshotFile
{
    /// <summary>The environment variable that writes the received text as the verified file when it is <c>1</c>.</summary>
    internal const string AcceptVariable = "VERIFICATIONGLUE_ACCEPT_SNAPSHOTS";

    /// <summary>The runtime configuration key and assembly metadata key that hold the test project's directory.</summary>
    internal const string ProjectDirectoryKey = "VerificationGlue.ProjectDirectory";

    /// <summary>The longest file name stem before it is shortened with a hash.</summary>
    internal const int MaxStemLength = 120;

    private const int MaxDiffLines = 40;
    private const int ContextLines = 2;
    private const long MaxDiffCells = 1_000_000;

    // Variables that CI services set. CI is set by GitHub Actions, GitLab, CircleCI, Travis, Bitbucket, AppVeyor and Buildkite.
    private static readonly string[] s_ciVariables = ["CI", "TF_BUILD", "GITHUB_ACTIONS", "TEAMCITY_VERSION", "JENKINS_URL", "BUILDKITE"];

    // The hash of the text each verified path was compared with in this process.
    private static readonly ConcurrentDictionary<string, string> s_compared = new(StringComparer.Ordinal);

    /// <summary>Compares <paramref name="actual"/> with the verified file of <paramref name="name"/>, reading the process environment.</summary>
    internal static SnapshotComparison Compare(string directory, string name, string extension, string actual) =>
        Compare(directory, name, extension, actual, Environment.GetEnvironmentVariable);

    /// <summary>
    /// Compares <paramref name="actual"/> with <c>{directory}/{name}.verified.{extension}</c>. Line
    /// endings and a final line break do not count, and each file written ends with one. On a match the received file is deleted. On a
    /// difference the text is written to <c>{name}.received.{extension}</c>, unless acceptance is on
    /// and no CI variable is set, in which case it is written as the verified file. A missing verified
    /// file is never created without acceptance.
    /// </summary>
    internal static SnapshotComparison Compare(string directory, string name, string extension, string actual, Func<string, string?> environment)
    {
        actual = Normalize(actual);
        var stem = Path.Combine(Path.GetFullPath(directory), FileStem(name));
        var result = new SnapshotComparison(stem + ".verified." + extension, stem + ".received." + extension);
        var conflict = !Register(result.VerifiedPath, actual);
        var verified = File.Exists(result.VerifiedPath) ? Normalize(File.ReadAllText(result.VerifiedPath)) : null;

        if (verified is not null && Same(verified, actual))
        {
            File.Delete(result.ReceivedPath);
            return result;
        }

        string? refusal = null;
        if (environment(AcceptVariable) == "1")
        {
            var ci = CiVariable(environment);
            if (ci is null && !conflict)
            {
                Write(result.VerifiedPath, actual);
                File.Delete(result.ReceivedPath);
                result.Accepted = true;
                return result;
            }

            refusal = ci is not null
                ? $"{AcceptVariable}=1 has no effect while {ci} is set, so the verified file was not written."
                : $"{AcceptVariable}=1 did not write the verified file, because another call in this run gave it different text.";
        }

        Write(result.ReceivedPath, actual);
        result.Problem = verified is null ? "the verified file does not exist" : "the received text differs from the verified file";
        result.Details.Add("verified: " + result.VerifiedPath);
        result.Details.Add("received: " + result.ReceivedPath);
        foreach (var line in Diff(Lines(verified ?? ""), Lines(actual)))
        {
            result.Details.Add("  " + line);
        }

        if (conflict)
        {
            result.Details.Add("Another call in this run compared different text with this verified file. Give each call its own name.");
        }

        if (refusal is not null)
        {
            result.Details.Add(refusal);
        }

        result.Details.Add(
            $"Review the received file. To approve it, rename it to {Path.GetFileName(result.VerifiedPath)}, " +
            $"or run the tests again with {AcceptVariable}=1 outside CI.");
        return result;
    }

    /// <summary>
    /// <paramref name="name"/> as a file name stem that every platform accepts. Characters that Windows,
    /// macOS or Linux reject become <c>_</c>, and a stem longer than <see cref="MaxStemLength"/> keeps
    /// its start and ends with a hash of the whole name, so two long names stay distinct.
    /// </summary>
    internal static string FileStem(string name)
    {
        var text = new StringBuilder(name.Length);
        foreach (var character in name)
        {
            text.Append(character < 32 || character is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' ? '_' : character);
        }

        var stem = text.ToString().TrimEnd('.', ' ');
        if (stem.Length > MaxStemLength)
        {
            stem = stem.Substring(0, MaxStemLength - 9).TrimEnd('.', ' ') + "~" + Hash(name).Substring(0, 8);
        }

        return stem;
    }

    /// <summary>The first CI variable that is set, or null. <c>CI=false</c> and <c>CI=0</c> do not count.</summary>
    internal static string? CiVariable(Func<string, string?> environment)
    {
        foreach (var variable in s_ciVariables)
        {
            var value = environment(variable);
            if (!string.IsNullOrEmpty(value) && !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) && value != "0")
            {
                return variable;
            }
        }

        return null;
    }

    /// <summary>Records the text compared with <paramref name="path"/>. False when an earlier call compared different text with it.</summary>
    private static bool Register(string path, string text)
    {
        var hash = Hash(TrimFinalLineBreak(text));
        return s_compared.GetOrAdd(path, hash) == hash;
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n");

    private static string TrimFinalLineBreak(string text) => text.EndsWith("\n", StringComparison.Ordinal) ? text.Substring(0, text.Length - 1) : text;

    private static bool Same(string verified, string actual) => TrimFinalLineBreak(verified) == TrimFinalLineBreak(actual);

    private static string[] Lines(string text)
    {
        text = TrimFinalLineBreak(text);
        return text.Length == 0 ? [] : text.Split('\n');
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>
    /// Writes the text with a final line break through a temporary file in the same folder, so a
    /// reader, or another process that writes the same file, never sees part of it.
    /// </summary>
    private static void Write(string path, string text)
    {
        if (text.Length > 0 && !text.EndsWith("\n", StringComparison.Ordinal))
        {
            text += "\n";
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, text);
            Replace(temporary, path);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private const int ReplaceAttempts = 20;

    // Windows refuses to replace a file that another thread or process is replacing or reading at the
    // same moment, with "Access to the path is denied" or a sharing violation. The other writer
    // finishes within milliseconds, so the move is tried again.
    private static void Replace(string temporary, string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temporary, path, overwrite: true);
                return;
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or IOException && attempt < ReplaceAttempts)
            {
                Thread.Sleep(attempt * 5);
            }
        }
    }

    /// <summary>
    /// The lines that differ, with up to two lines of context around each change, in hunks that start
    /// with <c>@@ -line,count +line,count @@</c>. Removed lines start with <c>-</c> and added lines with
    /// <c>+</c>. The list stops after 40 lines and then says how many more there are.
    /// </summary>
    internal static List<string> Diff(string[] expected, string[] actual)
    {
        var script = EditScript(expected, actual);
        var output = new List<string>();
        var index = 0;
        while (index < script.Count)
        {
            if (script[index].Kind == ' ')
            {
                index++;
                continue;
            }

            var start = Math.Max(0, index - ContextLines);
            var end = index;
            var quiet = 0;
            while (end < script.Count && quiet <= 2 * ContextLines)
            {
                quiet = script[end].Kind == ' ' ? quiet + 1 : 0;
                end++;
            }

            end -= Math.Max(0, quiet - ContextLines);
            int expectedCount = 0, actualCount = 0;
            for (var i = start; i < end; i++)
            {
                expectedCount += script[i].Kind != '+' ? 1 : 0;
                actualCount += script[i].Kind != '-' ? 1 : 0;
            }

            output.Add($"@@ -{script[start].Expected + 1},{expectedCount} +{script[start].Actual + 1},{actualCount} @@");
            for (var i = start; i < end; i++)
            {
                output.Add(script[i].Kind + " " + script[i].Text);
            }

            index = end;
        }

        if (output.Count > MaxDiffLines)
        {
            var more = output.Count - MaxDiffLines;
            output.RemoveRange(MaxDiffLines, more);
            output.Add($"… {more} more {(more == 1 ? "line" : "lines")} of the difference");
        }

        return output;
    }

    private readonly record struct Edit(char Kind, string Text, int Expected, int Actual);

    /// <summary>
    /// Each line of the two texts as kept, removed or added. The longest common subsequence decides
    /// the lines in between a common start and end. When the part in between is too large for it,
    /// every line there counts as removed and then added.
    /// </summary>
    private static List<Edit> EditScript(string[] expected, string[] actual)
    {
        var prefix = 0;
        while (prefix < expected.Length && prefix < actual.Length && expected[prefix] == actual[prefix])
        {
            prefix++;
        }

        var suffix = 0;
        while (suffix < expected.Length - prefix && suffix < actual.Length - prefix
               && expected[expected.Length - 1 - suffix] == actual[actual.Length - 1 - suffix])
        {
            suffix++;
        }

        var script = new List<Edit>(expected.Length + actual.Length);
        for (var i = 0; i < prefix; i++)
        {
            script.Add(new Edit(' ', expected[i], i, i));
        }

        var n = expected.Length - prefix - suffix;
        var m = actual.Length - prefix - suffix;
        if ((long)n * m <= MaxDiffCells)
        {
            var common = new int[n + 1, m + 1];
            for (var i = n - 1; i >= 0; i--)
            {
                for (var j = m - 1; j >= 0; j--)
                {
                    common[i, j] = expected[prefix + i] == actual[prefix + j]
                        ? common[i + 1, j + 1] + 1
                        : Math.Max(common[i + 1, j], common[i, j + 1]);
                }
            }

            int x = 0, y = 0;
            while (x < n || y < m)
            {
                if (x < n && y < m && expected[prefix + x] == actual[prefix + y])
                {
                    script.Add(new Edit(' ', expected[prefix + x], prefix + x, prefix + y));
                    x++;
                    y++;
                }
                else if (y == m || (x < n && common[x + 1, y] >= common[x, y + 1]))
                {
                    script.Add(new Edit('-', expected[prefix + x], prefix + x, prefix + y));
                    x++;
                }
                else
                {
                    script.Add(new Edit('+', actual[prefix + y], prefix + x, prefix + y));
                    y++;
                }
            }
        }
        else
        {
            for (var i = 0; i < n; i++)
            {
                script.Add(new Edit('-', expected[prefix + i], prefix + i, prefix));
            }

            for (var j = 0; j < m; j++)
            {
                script.Add(new Edit('+', actual[prefix + j], prefix + n, prefix + j));
            }
        }

        for (var i = 0; i < suffix; i++)
        {
            script.Add(new Edit(' ', expected[expected.Length - suffix + i], expected.Length - suffix + i, actual.Length - suffix + i));
        }

        return script;
    }
}
