using System.Text.RegularExpressions;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

/// <summary>
/// VerifySnapshot and CheckSnapshot in a temporary folder, and the shared engine for approval, CI and
/// file names. The names are the same under VerificationGlue.Tests and the xunit shim, because the
/// file and the class are both SnapshotSpecs.
/// </summary>
public class SnapshotSpecs
{
    private const string Review =
        "Review the received file. To approve it, rename it to {0}, or run the tests again with VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 outside CI.";

    [VerifyTest]
    public void A_missing_verified_file_fails_names_both_files_and_writes_the_received_file() => InFolder(folder =>
    {
        var stem = Path.Combine(folder, "SnapshotSpecs." + nameof(A_missing_verified_file_fails_names_both_files_and_writes_the_received_file));

        var error = Throws<VerifyException>(() => VerifySnapshot("total 30\nshipped", options => options.Directory(folder)));

        Assert.StartsWith(
            "VerifySnapshot failed: SnapshotSpecs." + nameof(A_missing_verified_file_fails_names_both_files_and_writes_the_received_file) + "\n" +
            "  the verified file does not exist\n" +
            "  verified: " + stem + ".verified.txt\n" +
            "  received: " + stem + ".received.txt\n" +
            "    @@ -1,0 +1,2 @@\n" +
            "    + total 30\n" +
            "    + shipped\n" +
            "  " + string.Format(Review, Path.GetFileName(stem) + ".verified.txt") + "\n" +
            "  at SnapshotSpecs.cs:",
            error.Message);
        Assert.False(File.Exists(stem + ".verified.txt"));
        Assert.Equal("total 30\nshipped\n", File.ReadAllText(stem + ".received.txt"));
    });

    [VerifyTest]
    public void A_matching_verified_file_passes_and_deletes_the_received_file() => InFolder(folder =>
    {
        var stem = Path.Combine(folder, "SnapshotSpecs." + nameof(A_matching_verified_file_passes_and_deletes_the_received_file));
        File.WriteAllText(stem + ".verified.txt", "total 30\r\nshipped\r\n");
        File.WriteAllText(stem + ".received.txt", "an earlier run");

        VerifySnapshot("total 30\nshipped", options => options.Directory(folder));

        Assert.False(File.Exists(stem + ".received.txt"));
        Assert.Equal("total 30\r\nshipped\r\n", File.ReadAllText(stem + ".verified.txt"));
    });

    [VerifyTest]
    public void A_differing_verified_file_fails_with_the_lines_that_differ_and_two_lines_around_them() => InFolder(folder =>
    {
        var stem = Path.Combine(folder, "SnapshotSpecs." + nameof(A_differing_verified_file_fails_with_the_lines_that_differ_and_two_lines_around_them));
        File.WriteAllText(stem + ".verified.txt", "one\ntwo\nthree\nfour\nfive\nsix\nseven\neight\nnine\nten\n");

        var error = Throws<VerifyException>(() =>
            VerifySnapshot("one\ntwo\nthree\nfour\nFIVE\nsix\nseven\neight\nnine\nten\neleven", options => options.Directory(folder)));

        Assert.Contains(
            "  the received text differs from the verified file\n" +
            "  verified: " + stem + ".verified.txt\n" +
            "  received: " + stem + ".received.txt\n" +
            "    @@ -3,5 +3,5 @@\n" +
            "      three\n" +
            "      four\n" +
            "    - five\n" +
            "    + FIVE\n" +
            "      six\n" +
            "      seven\n" +
            "    @@ -9,2 +9,3 @@\n" +
            "      nine\n" +
            "      ten\n" +
            "    + eleven\n" +
            "  Review the received file.",
            error.Message);
        Assert.Equal("one\ntwo\nthree\nfour\nfive\nsix\nseven\neight\nnine\nten\n", File.ReadAllText(stem + ".verified.txt"));
    });

    [VerifyTest]
    public void A_long_difference_is_cut_after_forty_lines() => InFolder(folder =>
    {
        var lines = Enumerable.Range(1, 60).Select(number => "line " + number).ToArray();

        var error = Throws<VerifyException>(() => VerifySnapshot(string.Join("\n", lines), options => options.Directory(folder)));

        Assert.Contains("    + line 39\n    … 21 more lines of the difference\n", error.Message);
        Assert.DoesNotContain("+ line 40", error.Message);
    });

    [VerifyTest]
    public void The_default_folder_is_Snapshots_in_the_test_project_and_a_name_tells_two_snapshots_apart()
    {
        VerifySnapshot("GET /orders/7", "request");
        VerifySnapshot("200 OK\n{ \"id\": 7 }", "response");
    }

    [VerifyTest]
    public void CheckSnapshot_in_a_scope_writes_each_received_file_and_reports_each_failure() => InFolder(folder =>
    {
        var stem = Path.Combine(folder, "SnapshotSpecs." + nameof(CheckSnapshot_in_a_scope_writes_each_received_file_and_reports_each_failure));

        var error = Throws<VerifyException>(() =>
        {
            using (VerifyScope.Begin())
            {
                CheckSnapshot("GET /orders/7", options => options.Name("request").Directory(folder));
                CheckSnapshot("200 OK", options => options.Name("response").Directory(folder));
            }
        });

        Assert.StartsWith("2 checks failed", error.Message);
        Assert.Contains("CheckSnapshot failed: SnapshotSpecs." + nameof(CheckSnapshot_in_a_scope_writes_each_received_file_and_reports_each_failure) + ".request", error.Message);
        Assert.Equal("GET /orders/7\n", File.ReadAllText(stem + ".request.received.txt"));
        Assert.Equal("200 OK\n", File.ReadAllText(stem + ".response.received.txt"));
    });

    [VerifyTest]
    public void Scrubbers_replace_volatile_values_before_the_comparison() => InFolder(folder =>
    {
        var stem = Path.Combine(folder, "SnapshotSpecs." + nameof(Scrubbers_replace_volatile_values_before_the_comparison));
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var text =
            $"order {first} for {second}, again {first}\n" +
            $"placed {DateTimeOffset.UtcNow:O}, shipped 2026-12-03 14:22:44Z, due 2026-12-24\n" +
            $"file {Path.GetTempPath()}receipt.pdf\n" +
            "took 153 ms\n" +
            "ticket A-17 then A-18 then A-17";
        File.WriteAllText(stem + ".verified.txt",
            "order Guid_1 for Guid_2, again Guid_1\n" +
            "placed DateTime_1, shipped DateTime_2, due 2026-12-24\n" +
            "file {temp}receipt.pdf\n" +
            "took {n} ms\n" +
            "ticket Ticket_1 then Ticket_2 then Ticket_1\n");

        VerifySnapshot(text, options => options
            .Directory(folder)
            .ScrubGuids()
            .ScrubDateTimes()
            .Scrub(Path.GetTempPath(), "{temp}")
            .Scrub(new Regex(@"took \d+ ms"), "took {n} ms")
            .ScrubNumbered(new Regex(@"A-\d+"), "Ticket"));
    });

    [VerifyTest]
    public void Json_writes_the_text_indented_with_the_json_extension() => InFolder(folder =>
    {
        var stem = Path.Combine(folder, "SnapshotSpecs." + nameof(Json_writes_the_text_indented_with_the_json_extension));

        Throws<VerifyException>(() => VerifySnapshot("{\"id\":7,\"name\":\"Zoë\",\"lines\":[1,2]}", options => options.Directory(folder).Json()));

        Assert.Equal("{\n  \"id\": 7,\n  \"name\": \"Zoë\",\n  \"lines\": [\n    1,\n    2\n  ]\n}\n", File.ReadAllText(stem + ".received.json"));
    });

    [VerifyTest]
    public void Json_fails_on_text_that_is_not_json() => InFolder(folder =>
    {
        var error = Throws<VerifyException>(() => VerifySnapshot("total: 30", options => options.Directory(folder).Json()));

        Assert.StartsWith("VerifySnapshot failed: SnapshotSpecs." + nameof(Json_fails_on_text_that_is_not_json) + "\n  the text is not JSON: ", error.Message);
        Assert.Empty(Directory.GetFiles(folder));
    });

    [VerifyTest]
    public void Two_calls_that_give_one_name_different_text_are_told_to_use_their_own_names() => InFolder(folder =>
    {
        Throws<VerifyException>(() => VerifySnapshot("first call", options => options.Name("shared").Directory(folder)));

        var error = Throws<VerifyException>(() => VerifySnapshot("second call", options => options.Name("shared").Directory(folder)));

        Assert.Contains("  Another call in this run compared different text with this verified file. Give each call its own name.\n", error.Message);
    });

    [VerifyTest]
    public void Accepting_outside_CI_writes_the_verified_file_and_passes() => InFolder(folder =>
    {
        File.WriteAllText(Path.Combine(folder, "order.received.txt"), "an earlier run");

        var result = SnapshotFile.Compare(folder, "order", "txt", "total 30\r\n", Environment(("VERIFICATIONGLUE_ACCEPT_SNAPSHOTS", "1"), ("CI", "false")));

        Assert.True(result.Passed);
        Assert.True(result.Accepted);
        Assert.Equal("total 30\n", File.ReadAllText(Path.Combine(folder, "order.verified.txt")));
        Assert.False(File.Exists(Path.Combine(folder, "order.received.txt")));
    });

    [VerifyTest]
    [Row("CI", "true")]
    [Row("CI", "1")]
    [Row("TF_BUILD", "True")]
    [Row("GITHUB_ACTIONS", "true")]
    [Row("JENKINS_URL", "http://jenkins")]
    public void Accepting_while_a_CI_variable_is_set_writes_no_verified_file_and_fails(string variable, string value) => InFolder(folder =>
    {
        var result = SnapshotFile.Compare(folder, "order", "txt", "total 30", Environment(("VERIFICATIONGLUE_ACCEPT_SNAPSHOTS", "1"), (variable, value)));

        Assert.False(result.Passed);
        Assert.Equal("the verified file does not exist", result.Problem);
        Assert.Contains($"VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 has no effect while {variable} is set, so the verified file was not written.", result.Details);
        Assert.False(File.Exists(Path.Combine(folder, "order.verified.txt")));
        Assert.Equal("total 30\n", File.ReadAllText(Path.Combine(folder, "order.received.txt")));
    });

    [VerifyTest]
    public void Without_the_variable_no_call_writes_a_verified_file() => InFolder(folder =>
    {
        var verified = Path.Combine(folder, "order.verified.txt");
        File.WriteAllText(verified, "total 30\n");

        var missing = SnapshotFile.Compare(folder, "invoice", "txt", "total 30", Environment());
        var changed = SnapshotFile.Compare(folder, "order", "txt", "total 40", Environment(("VERIFICATIONGLUE_ACCEPT_SNAPSHOTS", "0")));

        Assert.False(missing.Passed);
        Assert.False(changed.Passed);
        Assert.False(File.Exists(Path.Combine(folder, "invoice.verified.txt")));
        Assert.Equal("total 30\n", File.ReadAllText(verified));
    });

    [VerifyTest]
    public void Accepting_does_not_overwrite_a_file_that_another_call_gave_different_text() => InFolder(folder =>
    {
        var accept = Environment(("VERIFICATIONGLUE_ACCEPT_SNAPSHOTS", "1"));

        var first = SnapshotFile.Compare(folder, "shared", "txt", "first call", accept);
        var second = SnapshotFile.Compare(folder, "shared", "txt", "second call", accept);

        Assert.True(first.Accepted);
        Assert.False(second.Passed);
        Assert.Contains("VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 did not write the verified file, because another call in this run gave it different text.", second.Details);
        Assert.Equal("first call\n", File.ReadAllText(Path.Combine(folder, "shared.verified.txt")));
    });

    [VerifyTest]
    public async Task Parallel_calls_write_and_compare_their_own_files() => await InFolderAsync(async folder =>
    {
        var accept = Environment(("VERIFICATIONGLUE_ACCEPT_SNAPSHOTS", "1"));
        var rows = Enumerable.Range(1, 64).ToArray();

        await Task.WhenAll(rows.Select(row => Task.Run(() => SnapshotFile.Compare(folder, $"Totals({row})", "txt", $"total {row * 10}", accept))));
        var compared = await Task.WhenAll(rows.Select(row => Task.Run(() => SnapshotFile.Compare(folder, $"Totals({row})", "txt", $"total {row * 10}", Environment()))));
        var shared = await Task.WhenAll(rows.Select(_ => Task.Run(() => SnapshotFile.Compare(folder, "Shared", "txt", "same text", Environment()))));

        Assert.All(compared, result => Assert.True(result.Passed));
        Assert.All(rows, row => Assert.Equal($"total {row * 10}\n", File.ReadAllText(Path.Combine(folder, $"Totals({row}).verified.txt"))));
        Assert.All(shared, result => Assert.Equal("the verified file does not exist", result.Problem));
        Assert.Equal("same text\n", File.ReadAllText(Path.Combine(folder, "Shared.received.txt")));
        Assert.Equal(rows.Length + 1, Directory.GetFiles(folder).Length);
    });

    [VerifyTest]
    public void A_file_stem_replaces_characters_that_a_platform_rejects() =>
        Assert.Equal("Bills(_ann_, 'x_y') _ a_b_c_d_e_f_", SnapshotFile.FileStem("Bills(\"ann\", 'x/y') : a\\b|c?d*e<f>"));

    [VerifyTest]
    public void A_long_file_stem_keeps_its_start_and_ends_with_a_hash_of_the_whole_name()
    {
        var first = SnapshotFile.FileStem("Totals(" + new string('a', 200) + "1)");
        var second = SnapshotFile.FileStem("Totals(" + new string('a', 200) + "2)");

        Assert.Equal(SnapshotFile.MaxStemLength, first.Length);
        Assert.StartsWith("Totals(aaaa", first);
        Assert.NotEqual(first, second);
        Assert.Equal(first, SnapshotFile.FileStem("Totals(" + new string('a', 200) + "1)"));
    }

    private static Func<string, string?> Environment(params (string Name, string Value)[] variables)
    {
        var values = variables.ToDictionary(variable => variable.Name, variable => variable.Value);
        return name => values.TryGetValue(name, out var value) ? value : null;
    }

    private static void InFolder(Action<string> test)
    {
        var folder = Directory.CreateTempSubdirectory("vg-snapshot-").FullName;
        try
        {
            test(folder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task InFolderAsync(Func<string, Task> test)
    {
        var folder = Directory.CreateTempSubdirectory("vg-snapshot-").FullName;
        try
        {
            await test(folder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
