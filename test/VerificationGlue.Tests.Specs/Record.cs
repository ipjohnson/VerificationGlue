namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Reads the failure record that a failed test's TRX message holds. VerificationGlue.Tests.AspNetCore.Specs
/// compiles this file too.
/// </summary>
internal static class Record
{
    private const string Indent = "            ";

    /// <summary>
    /// The message of the first exception in the record's <c>error</c> or <c>message</c> section,
    /// without its type, or <paramref name="message"/> when it is not a record with one.
    /// </summary>
    public static string Thrown(string message)
    {
        var lines = message.Replace("\r\n", "\n").Split('\n');
        if (!lines[0].StartsWith("FAILED  ", StringComparison.Ordinal) && !lines[0].StartsWith("RETRIED ", StringComparison.Ordinal))
        {
            return message;
        }

        var start = Array.FindIndex(lines, line => line.StartsWith("  error     ", StringComparison.Ordinal) || line.StartsWith("  message   ", StringComparison.Ordinal));
        if (start < 0)
        {
            return message;
        }

        var first = lines[start].Substring(Indent.Length);
        var text = new List<string> { first.Substring(first.IndexOf(": ", StringComparison.Ordinal) + 2) };
        for (var i = start + 1; i < lines.Length && lines[i].StartsWith(Indent, StringComparison.Ordinal) && !lines[i].StartsWith(Indent + "... ", StringComparison.Ordinal); i++)
        {
            text.Add(lines[i].Substring(Indent.Length));
        }

        return string.Join("\n", text);
    }
}
