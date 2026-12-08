using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VerificationGlue.Tests;

/// <summary>
/// The quarantine list of part 5 of docs/design/empty-and-flaky-tests.md: the file that <c>--vg-quarantine</c>
/// names. Each line holds a pattern, a <c>#</c> comment or nothing. The comment lines directly above a group of
/// patterns are their reason. A test that a pattern matches and that fails is published as skipped.
/// </summary>
internal sealed class QuarantineList
{
    private readonly List<QuarantineEntry> _entries;

    private QuarantineList(string name, List<QuarantineEntry> entries)
    {
        Name = name;
        _entries = entries;
    }

    /// <summary>The file name of the list, without its directory, as a reason names it.</summary>
    public string Name { get; }

    public IReadOnlyList<QuarantineEntry> Entries => _entries;

    /// <summary>Reads the list at <paramref name="path"/>.</summary>
    public static QuarantineList Read(string path) => Parse(Path.GetFileName(path), File.ReadAllText(path, Encoding.UTF8));

    /// <summary>The list in <paramref name="text"/>, for a file called <paramref name="name"/>.</summary>
    public static QuarantineList Parse(string name, string text)
    {
        var entries = new List<QuarantineEntry>();
        var comments = new List<string>();
        string? reason = null;
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.Length == 0)
            {
                comments.Clear();
                reason = null;
            }
            else if (line[0] == '#')
            {
                if (reason is not null)
                {
                    comments.Clear();
                    reason = null;
                }

                if (line.TrimStart('#').Trim() is { Length: > 0 } comment)
                {
                    comments.Add(comment);
                }
            }
            else
            {
                reason ??= comments.Count == 0 ? "" : string.Join(" ", comments);
                entries.Add(new QuarantineEntry(line, index + 1, reason.Length == 0 ? null : reason));
            }
        }

        return new QuarantineList(name, entries);
    }

    /// <summary>
    /// The first entry whose pattern matches the ID of <paramref name="test"/> or its namespace, type and method,
    /// or null.
    /// </summary>
    public QuarantineEntry? Find(TestDescriptor test)
    {
        var method = (test.Namespace.Length == 0 ? "" : test.Namespace + ".") + test.TypeName + "." + test.MethodName;
        foreach (var entry in _entries)
        {
            if (Matches(entry.Pattern, test.Uid) || Matches(entry.Pattern, method))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>
    /// The skip reason of a quarantined test that failed with <paramref name="failures"/>, such as
    /// <c>Quarantined by quarantine.txt line 4: The sandbox drops the first request. It failed: VerifyException: 1 check failed</c>.
    /// </summary>
    public string Reason(QuarantineEntry entry, IReadOnlyList<Exception> failures)
    {
        var text = new StringBuilder("Quarantined by ").Append(Where(entry));
        if (entry.Reason is { } reason)
        {
            text.Append(": ").Append(reason);
            if (!reason.EndsWith('.'))
            {
                text.Append('.');
            }
        }
        else
        {
            text.Append('.');
        }

        var failure = failures[0];
        var message = failure.Message;
        var end = message.IndexOfAny(['\r', '\n']);
        return text.Append(" It failed: ").Append(failure.FailureTypeName()).Append(": ").Append(end < 0 ? message : message[..end]).ToString();
    }

    /// <summary>The file and line of <paramref name="entry"/>, such as <c>quarantine.txt line 4</c>.</summary>
    public string Where(QuarantineEntry entry) => Name + " line " + entry.Line;

    /// <summary>
    /// True when <paramref name="pattern"/> matches the whole of <paramref name="name"/> by ordinal comparison,
    /// where <c>*</c> matches any run of characters and <c>?</c> matches one character.
    /// </summary>
    public static bool Matches(string pattern, string name)
    {
        int p = 0, n = 0, star = -1, resume = 0;
        while (n < name.Length)
        {
            if (p < pattern.Length && (pattern[p] == '?' || (pattern[p] != '*' && pattern[p] == name[n])))
            {
                p++;
                n++;
            }
            else if (p < pattern.Length && pattern[p] == '*')
            {
                star = p++;
                resume = n;
            }
            else if (star >= 0)
            {
                p = star + 1;
                n = ++resume;
            }
            else
            {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*')
        {
            p++;
        }

        return p == pattern.Length;
    }
}

/// <summary>A pattern of the quarantine list, its line from 1, and the comment above it, or null.</summary>
internal sealed record QuarantineEntry(string Pattern, int Line, string? Reason);
