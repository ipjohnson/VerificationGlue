using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VerificationGlue;

/// <summary>
/// How a <c>VerifySnapshot</c> or <c>CheckSnapshot</c> call names its files and prepares its text.
/// Pass a lambda that calls these methods, such as <c>options =&gt; options.Name("header").ScrubGuids()</c>.
/// </summary>
/// <remarks>
/// The text is prepared in this order: <see cref="Json"/> formats it, then each scrubber runs in the
/// order it was added. The verified file holds the prepared text.
/// </remarks>
public sealed partial class SnapshotOptions
{
    private readonly List<Func<string, string>> _scrubbers = new();

    internal SnapshotOptions()
    {
    }

    internal string? NameValue { get; private set; }

    internal string ExtensionValue { get; private set; } = "txt";

    internal string? DirectoryValue { get; private set; }

    internal bool FormatsJson { get; private set; }

    /// <summary>
    /// Adds <paramref name="name"/> to the file name, after the test's name. Give each snapshot of one
    /// test its own name, such as <c>Name("request")</c> and <c>Name("response")</c>.
    /// </summary>
    /// <param name="name">The name of this snapshot within its test.</param>
    public SnapshotOptions Name(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A snapshot name must have a character that is not white space.", nameof(name));
        }

        NameValue = name;
        return this;
    }

    /// <summary>
    /// The extension of the verified and received files, such as <c>json</c> or <c>html</c>, so an
    /// editor shows them with the right highlighting. The default is <c>txt</c>.
    /// </summary>
    /// <param name="extension">Letters and digits, without the dot.</param>
    public SnapshotOptions Extension(string extension)
    {
        if (string.IsNullOrEmpty(extension) || !IsWord(extension))
        {
            throw new ArgumentException($"The extension '{extension}' must be letters and digits only, such as json.", nameof(extension));
        }

        ExtensionValue = extension;
        return this;
    }

    /// <summary>
    /// The folder of the verified and received files. A relative path starts at the test project's
    /// directory. The default is the <c>Snapshots</c> folder of the test project.
    /// </summary>
    /// <param name="path">The folder.</param>
    public SnapshotOptions Directory(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            throw new ArgumentException("The snapshot directory must not be empty.", nameof(path));
        }

        DirectoryValue = path;
        return this;
    }

    /// <summary>
    /// Reads the text as JSON and writes it indented by two spaces, one member per line, so a
    /// difference shows on the line of the member that changed. Non-ASCII text stays readable. The
    /// extension becomes <c>json</c> unless <see cref="Extension"/> sets another.
    /// </summary>
    public SnapshotOptions Json()
    {
        FormatsJson = true;
        if (ExtensionValue == "txt")
        {
            ExtensionValue = "json";
        }

        return this;
    }

    /// <summary>Replaces each occurrence of <paramref name="value"/> with <paramref name="replacement"/>.</summary>
    /// <param name="value">The text that changes from run to run, such as a temporary path.</param>
    /// <param name="replacement">The text the verified file holds instead.</param>
    public SnapshotOptions Scrub(string value, string replacement)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentException("The value to scrub must not be empty.", nameof(value));
        }

        _scrubbers.Add(text => text.Replace(value, replacement, StringComparison.Ordinal));
        return this;
    }

    /// <summary>
    /// Replaces each match of <paramref name="pattern"/> with <paramref name="replacement"/>, as
    /// <see cref="Regex.Replace(string, string)"/> does, so <c>$1</c> keeps the first group.
    /// </summary>
    /// <param name="pattern">The pattern of the text that changes from run to run.</param>
    /// <param name="replacement">The text the verified file holds instead.</param>
    public SnapshotOptions Scrub(Regex pattern, string replacement)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        _scrubbers.Add(text => pattern.Replace(text, replacement));
        return this;
    }

    /// <summary>
    /// Replaces each distinct match of <paramref name="pattern"/> with <paramref name="label"/>, an
    /// underscore and a number from 1, in the order the values first appear. The same value gets the
    /// same number each time, so the verified file still shows which values were equal.
    /// </summary>
    /// <param name="pattern">The pattern of the values that change from run to run.</param>
    /// <param name="label">The word before the number, such as <c>OrderId</c>.</param>
    public SnapshotOptions ScrubNumbered(Regex pattern, string label)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (string.IsNullOrEmpty(label))
        {
            throw new ArgumentException("The label must not be empty.", nameof(label));
        }

        _scrubbers.Add(text =>
        {
            var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
            return pattern.Replace(text, match =>
            {
                if (!numbers.TryGetValue(match.Value, out var number))
                {
                    number = numbers.Count + 1;
                    numbers.Add(match.Value, number);
                }

                return label + "_" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            });
        });
        return this;
    }

    /// <summary>
    /// Replaces each distinct GUID, such as <c>8f2c0a4e-5b1d-4c3e-9a7f-1e2d3c4b5a69</c>, with
    /// <c>Guid_1</c>, <c>Guid_2</c> and so on, in the order they first appear.
    /// </summary>
    public SnapshotOptions ScrubGuids() => ScrubNumbered(GuidPattern(), "Guid");

    /// <summary>
    /// Replaces each distinct ISO 8601 date and time, such as <c>2026-12-03T14:22:44.147+00:00</c> or
    /// <c>2026-12-03 14:22:44Z</c>, with <c>DateTime_1</c>, <c>DateTime_2</c> and so on, in the order
    /// they first appear. A date without a time stays.
    /// </summary>
    public SnapshotOptions ScrubDateTimes() => ScrubNumbered(DateTimePattern(), "DateTime");

    internal string Prepare(string text)
    {
        if (FormatsJson)
        {
            text = FormatJson(text);
        }

        foreach (var scrubber in _scrubbers)
        {
            text = scrubber(text);
        }

        return text;
    }

    private static string FormatJson(string text)
    {
        using var document = JsonDocument.Parse(text);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            document.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray()).Replace("\r\n", "\n") + "\n";
    }

    private static bool IsWord(string text)
    {
        foreach (var character in text)
        {
            if (!char.IsAsciiLetterOrDigit(character))
            {
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex(@"(?<![0-9A-Fa-f-])[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}(?![0-9A-Fa-f-])", RegexOptions.CultureInvariant)]
    private static partial Regex GuidPattern();

    [GeneratedRegex(@"(?<!\d)\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:\d{2})?(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DateTimePattern();
}

/// <summary>Settings that apply to every <c>VerifySnapshot</c> and <c>CheckSnapshot</c> call in the process.</summary>
public static class SnapshotSettings
{
    /// <summary>
    /// The environment variable that approves snapshots: when it is <c>1</c>, a call whose text differs
    /// writes the text as the verified file and passes. It has no effect while a CI variable such as
    /// <c>CI</c>, <c>TF_BUILD</c> or <c>GITHUB_ACTIONS</c> is set.
    /// </summary>
    public const string AcceptVariable = SnapshotFile.AcceptVariable;

    /// <summary>
    /// The runtime configuration key that holds the test project's directory. The VerificationGlue
    /// package's build targets add it to a test project, or to any project that sets the
    /// <c>VerificationGlueProjectDirectory</c> property.
    /// </summary>
    public const string ProjectDirectoryKey = SnapshotFile.ProjectDirectoryKey;

    /// <summary>
    /// Returns the name of the test that runs on the calling flow, or null. A snapshot's file name
    /// starts with it when it is not null, and with the calling file's name and the calling member
    /// otherwise. VerificationGlue.Tests sets it to the test class, the method and the row's values,
    /// so each row of a test gets its own files. Set it in another test framework to name rows the
    /// same way.
    /// </summary>
    public static Func<string?>? CurrentTestName { get; set; }

    /// <summary>The test project's directory from the runtime configuration, or null.</summary>
    public static string? ProjectDirectory => AppContext.GetData(ProjectDirectoryKey) as string;
}

/// <summary>The work of <c>VerifySnapshot</c> and <c>CheckSnapshot</c>.</summary>
internal static class Snapshots
{
    internal static void Compare(string kind, string actual, Func<SnapshotOptions, SnapshotOptions>? configure, string? name, string? file, string? member, int line)
    {
        ArgumentNullException.ThrowIfNull(actual);
        var options = new SnapshotOptions();
        if (name is not null)
        {
            options.Name(name);
        }

        options = configure?.Invoke(options) ?? options;
        var snapshot = SnapshotName(options.NameValue, file, member);
        var directory = Directory(options.DirectoryValue);

        string text;
        try
        {
            text = options.Prepare(actual);
        }
        catch (JsonException error)
        {
            Report(kind, new VerifyException(VerifyFailure.Compose(kind, snapshot, "the text is not JSON: " + error.Message, null, null, VerifyFailure.FileName(file), line)));
            return;
        }

        var result = SnapshotFile.Compare(directory, snapshot, options.ExtensionValue, text);
        if (!result.Passed)
        {
            Report(kind, new VerifyException(VerifyFailure.Compose(kind, snapshot, result.Problem, string.Join("\n  ", result.Details), null, VerifyFailure.FileName(file), line)));
        }
    }

    /// <summary>The test's name, or the file and member of the call, followed by the snapshot's own name.</summary>
    internal static string SnapshotName(string? name, string? file, string? member)
    {
        var test = SnapshotSettings.CurrentTestName?.Invoke();
        if (string.IsNullOrEmpty(test))
        {
            var fileName = VerifyFailure.FileName(file);
            var stem = fileName is null ? "Snapshot" : Path.GetFileNameWithoutExtension(fileName);
            test = string.IsNullOrEmpty(member) ? stem : stem + "." + member;
        }

        return name is null ? test! : test + "." + name;
    }

    private static string Directory(string? configured)
    {
        var project = SnapshotSettings.ProjectDirectory;
        if (configured is not null && Path.IsPathFullyQualified(configured))
        {
            return configured;
        }

        if (string.IsNullOrEmpty(project))
        {
            throw new InvalidOperationException(
                $"VerifySnapshot cannot find the test project's directory, because the runtime configuration has no {SnapshotSettings.ProjectDirectoryKey}. " +
                "The VerificationGlue package adds it to a test project. For another project, set the VerificationGlueProjectDirectory property " +
                "to the folder that holds the Snapshots folder, or pass options => options.Directory(path) with a full path.");
        }

        return Path.Combine(project, configured ?? "Snapshots");
    }

    private static void Report(string kind, VerifyException failure)
    {
        if (kind == "CheckSnapshot")
        {
            VerifyScope.Report(failure);
            return;
        }

        throw failure;
    }
}
