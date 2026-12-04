using System;
using System.Linq;

namespace VerificationGlue.Tests;

/// <summary>The names that <c>VerifySnapshot</c> gives the files of a test under this runner.</summary>
internal static class SnapshotNames
{
    /// <summary>Makes <c>VerifySnapshot</c> name its files after the test that runs on the calling flow.</summary>
    internal static void Register() => SnapshotSettings.CurrentTestName = static () => TestContext.Current?.SnapshotName;

    /// <summary>
    /// The class and method of <paramref name="test"/>, and for a row the part of its ID that tells it
    /// from the other rows: <c>Totals(2, 10)</c> for values, <c>Totals(2, 10)#2</c> for the second row
    /// with the same values, <c>Bills[ann]</c> for a key and <c>Pays[#0]</c> for an index. A generic
    /// method's type arguments follow its name in square brackets, such as <c>Swap[Int32](1, 2)</c>,
    /// because Windows does not allow angle brackets in a file name.
    /// </summary>
    internal static string For(TestDescriptor test) =>
        test.TypeName.Replace('+', '.') + "." + test.MethodName +
        (test.MethodTypeArguments.Count > 0 ? "[" + string.Join(", ", test.MethodTypeArguments).Replace('<', '[').Replace('>', ']') + "]" : "") +
        Row(test);

    private static string Row(TestDescriptor test)
    {
        var start = test.Uid.IndexOf(")#", StringComparison.Ordinal);
        if (start < 0)
        {
            return "";
        }

        var identity = test.Uid[(start + 2)..];
        if (identity.StartsWith("row(", StringComparison.Ordinal))
        {
            var occurrence = identity[(identity.LastIndexOf(')') + 1)..];
            return "(" + string.Join(", ", test.Arguments.Select(Value)) + ")" + occurrence;
        }

        if (identity.StartsWith("key(\"", StringComparison.Ordinal) && identity.EndsWith("\")", StringComparison.Ordinal))
        {
            return "[" + identity[5..^2] + "]";
        }

        if (identity.StartsWith("index(", StringComparison.Ordinal) && identity.EndsWith(')'))
        {
            return "[#" + identity[6..^1] + "]";
        }

        return "[" + identity + "]";
    }

    // A string is in single quotes, because Windows does not allow a double quote in a file name.
    private static string Value(object? value) => value is string text ? "'" + text + "'" : DefaultNameFormatter.FormatValue(value);
}
