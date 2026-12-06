using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace VerificationGlue.Tests;

/// <summary>
/// The JSON files of the failure record: <c>failures/&lt;test ID&gt;.json</c> under the results directory, with
/// the folder name rule of <see cref="TestFiles.FolderName"/>. A file holds an array with one record for each
/// failed attempt of the test's last run, in order.
/// </summary>
internal static class FailureFiles
{
    public const string FolderName = "failures";

    public static string PathOf(string resultsDirectory, string uid) =>
        Path.Combine(Path.GetFullPath(resultsDirectory), FolderName, TestFiles.FolderName(uid) + ".json");

    /// <summary>Writes <paramref name="records"/> to the test's file and returns its path.</summary>
    public static string Write(string resultsDirectory, string uid, IEnumerable<RecordNode> records)
    {
        var path = PathOf(resultsDirectory, uid);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        using var writer = new Utf8JsonWriter(file, FailureRecord.FileOptions);
        writer.WriteStartArray();
        foreach (var record in records)
        {
            record.WriteTo(writer);
        }

        writer.WriteEndArray();
        return path;
    }

    /// <summary>Deletes the test's file, which an earlier run wrote, when it has one.</summary>
    public static void Delete(string resultsDirectory, string uid)
    {
        var path = PathOf(resultsDirectory, uid);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>The records of the test with the ID <paramref name="uid"/>, or null when the results directory has none.</summary>
    public static IReadOnlyList<RecordNode>? Read(string resultsDirectory, string uid)
    {
        var path = PathOf(resultsDirectory, uid);
        if (!File.Exists(path))
        {
            return null;
        }

        var file = RecordNode.Parse(File.ReadAllBytes(path));
        var records = file.Kind == JsonValueKind.Array ? file.Items : [file];
        return records.FindAll(record => record["test"]?.StringOf("uid") == uid) is { Count: > 0 } found ? found : null;
    }
}
