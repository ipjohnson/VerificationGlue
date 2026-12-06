using Messages;
using VerificationGlue;

namespace Docs.Specs;

/// <summary>
/// Each message of <c>docs/guide/messages.md</c> has a counterpart in the failure record of
/// <c>VerificationGlue.Tests</c>: the <c>check</c> section, which the runner writes from the
/// <see cref="CheckFailure"/> of the message's <see cref="VerifyException"/>. The page says so in
/// "What each message is in the record".
/// </summary>
public partial class MessagePageSpecs
{
    [VerifyTest]
    public void Each_message_on_the_page_has_a_check_that_holds_each_of_its_lines()
    {
        var names = Block().Matches(Read("messages.md")).Select(match => match.Groups["name"].Value).ToHashSet();
        var missing = new List<string>();
        foreach (var @case in Gallery.Cases.Where(@case => names.Contains(@case.Name)))
        {
            var thrown = Thrown(@case.Run);
            var checks = Checks(thrown).ToList();
            if (checks.Count == 0)
            {
                missing.Add($"{@case.Name} gives no CheckFailure.");
                continue;
            }

            var parts = checks.SelectMany(Parts).ToList();
            foreach (var line in Lines(thrown.Message))
            {
                // The record numbers the checks of a scope, as in "check 1 of 2".
                if (line == $"{checks.Count} checks failed")
                {
                    continue;
                }

                if (!parts.Exists(part => part.Contains(line, StringComparison.Ordinal)))
                {
                    missing.Add($"{@case.Name}: the record has no '{line}'.");
                }
            }
        }

        Assert.True(names.Count > 0);
        Assert.True(missing.Count == 0, string.Join("\n", missing));
    }

    /// <summary>The checks of a failure: its own, or each that a <see cref="VerifyScope"/> collected.</summary>
    private static IEnumerable<CheckFailure> Checks(VerifyException failure) =>
        failure.Check is { } check ? [check] : failure.Failures.SelectMany(Checks);

    /// <summary>The text of each part of a check that the record's <c>check</c> section shows.</summary>
    private static IEnumerable<string> Parts(CheckFailure check) =>
        new[] { check.Text, check.SubjectText, check.Actual, check.SubjectText + " = " + check.Actual, check.Expected, check.Because, Path.GetFileName(check.File) + ":" + check.Line }
            .Concat(check.Detail)
            .OfType<string>();

    /// <summary>
    /// The lines of a message without their labels: the condition of each <c>failed:</c> line, and each other
    /// line without its indent and without a leading <c>check</c>, <c>at</c>, <c>actual</c>, <c>expected</c>, <c>because</c> or <c>detail</c>.
    /// </summary>
    private static IEnumerable<string> Lines(string message)
    {
        foreach (var raw in message.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var failed = line.IndexOf(" failed: ", StringComparison.Ordinal);
            if (failed > 0 && !raw.StartsWith(' '))
            {
                yield return line.Substring(failed + " failed: ".Length);
                continue;
            }

            foreach (var label in new[] { "check ", "at ", "actual ", "expected ", "because ", "detail " })
            {
                if (line.StartsWith(label, StringComparison.Ordinal))
                {
                    line = line.Substring(label.Length).Trim();
                    break;
                }
            }

            yield return line;
        }
    }
}
