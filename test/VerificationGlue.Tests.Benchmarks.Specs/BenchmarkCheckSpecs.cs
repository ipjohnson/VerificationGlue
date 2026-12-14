using System.Text;
using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Benchmarks.Specs;

/// <summary>
/// The benchmark checks, through the TRX results of the tests in test/VerificationGlue.Tests.Benchmarks.Fixture/CheckTests.cs.
/// The numbers BenchmarkDotNet measures change between runs, so each expected message writes <c>#</c> for a number and
/// <c>@</c> for a time with its unit.
/// </summary>
public partial class BenchmarkCheckSpecs
{
    private const string AcceptVariable = "VERIFICATIONGLUE_ACCEPT_MESSAGES";

    private const string Fast = "SpeedBenchmarks.Fast: @ ± @, Gen0 # per 1,000 operations, # iterations; report Fixture.SpeedBenchmarks-report-github.md";
    private const string Slow = "SpeedBenchmarks.Slow: @ ± @, Gen0 # per 1,000 operations, # iterations; report Fixture.SpeedBenchmarks-report-github.md";
    private const string Parse = "ParserBenchmarks.Parse: @ ± @, Gen0 # per 1,000 operations, # iterations; report Fixture.ParserBenchmarks-report-github.md";
    private const string ParseLegacy = "ParserBenchmarks.ParseLegacy: @ ± @, Gen0 # per 1,000 operations, # iterations; report Fixture.ParserBenchmarks-report-github.md";

    /// <summary>The fixture test whose message each <c>benchmark-message</c> block of a page shows.</summary>
    private static readonly Dictionary<string, string> s_pageMessages = new()
    {
        ["allocated"] = "Fails_a_value_check_with_the_measured_numbers",
        ["not-significant"] = "Fails_when_the_test_cannot_tell_the_two_apart",
        ["slower"] = "Fails_BeFasterThan_when_the_subject_is_slower",
        ["allocates-more"] = "Fails_NotAllocateMoreThan_when_the_subject_allocates_more",
    };

    private static readonly string[] s_pages = ["docs/guide/benchmark-tests.md", "docs/guide/messages.md"];

    [VerifyTest]
    [Row("Fast_passes_every_check_against_slow")]
    [Row("Converts_a_value_to_its_number")]
    [Row("Compares_one_case_with_another")]
    public void A_check_that_holds_passes(string test)
    {
        var result = Fixture.Release[test];
        Assert.True(result.Outcome == "Passed", $"{test}: {result}");
    }

    [VerifyTest]
    public void BeFasterThan_fails_on_a_slower_subject_with_both_means_and_errors()
    {
        AssertCheck(
            "Fails_BeFasterThan_when_the_subject_is_slower",
            "check     slow.Should().BeFasterThan(fast)",
            "at        CheckTests.cs:#",
            "actual    slow = slower than fast: @ ± @ against @ ± @",
            "expected  faster than fast by more than 10%, Mann-Whitney at 1E-05",
            "detail    " + Slow,
            "          " + Fast);
    }

    [VerifyTest]
    public void BeFasterThan_fails_when_the_test_cannot_tell_the_two_apart_and_says_the_difference_is_not_significant()
    {
        AssertCheck(
            "Fails_when_the_test_cannot_tell_the_two_apart",
            "check     fast.Should().BeFasterThan(run[\"Fast\"])",
            "at        CheckTests.cs:#",
            "actual    fast = not significantly different from run[\"Fast\"]: @ ± @ against @ ± @",
            "expected  faster than run[\"Fast\"] by more than 10%, Mann-Whitney at 1E-05",
            "detail    " + Fast,
            "          " + Fast);
    }

    [VerifyTest]
    public void BeSlowerThan_fails_on_a_faster_subject_with_its_reason()
    {
        AssertCheck(
            "Fails_BeSlowerThan_when_the_subject_is_faster",
            "check     fast.Should().BeSlowerThan(slow)",
            "at        CheckTests.cs:#",
            "actual    fast = faster than slow: @ ± @ against @ ± @",
            "expected  slower than slow by more than 10%, Mann-Whitney at 1E-05",
            "because   the check is the wrong way round",
            "detail    " + Fast,
            "          " + Slow);
    }

    [VerifyTest]
    public void NotBeSlowerThan_fails_on_a_slower_subject_and_shows_its_threshold()
    {
        AssertCheck(
            "Fails_NotBeSlowerThan_when_the_subject_is_slower",
            "check     slow.Should().NotBeSlowerThan(fast, threshold: \"50%\")",
            "at        CheckTests.cs:#",
            "actual    slow = slower than fast: @ ± @ against @ ± @",
            "expected  not slower than fast by more than 50%, Mann-Whitney at 1E-05",
            "detail    " + Slow,
            "          " + Fast);
    }

    [VerifyTest]
    public void A_speed_check_with_too_few_iterations_fails_and_names_the_job_that_has_enough()
    {
        AssertCheck(
            "Fails_with_too_few_iterations_to_decide",
            "check     fast.Should().BeFasterThan(slow)",
            "at        CheckTests.cs:#",
            "actual    fast = # iterations against # of slow: too few to decide",
            "expected  faster than slow by more than 10%, Mann-Whitney at 1E-05",
            "detail    The statistical test needs 10 iterations of each side to decide at 1E-05. Run with BenchmarkJob.Test, the default, or BenchmarkJob.Default.",
            "          " + Fast,
            "          " + Slow);
    }

    [VerifyTest]
    public void A_failed_value_check_adds_the_mean_the_error_Gen0_the_iterations_and_the_report()
    {
        AssertCheck(
            "Fails_a_value_check_with_the_measured_numbers",
            "check     parseLegacy.Allocated.Should().Be(0)",
            "at        CheckTests.cs:#",
            "actual    parseLegacy.Allocated = #",
            "expected  0",
            "detail    # more than expected",
            "          " + ParseLegacy);
    }

    [VerifyTest]
    public void NotAllocateMoreThan_fails_with_the_bytes_of_both()
    {
        AssertCheck(
            "Fails_NotAllocateMoreThan_when_the_subject_allocates_more",
            "check     parseLegacy.Should().NotAllocateMoreThan(parse)",
            "at        CheckTests.cs:#",
            "actual    parseLegacy = # bytes for each operation",
            "expected  at most the 0 bytes of parse",
            "detail    " + ParseLegacy,
            "          " + Parse);
    }

    [VerifyTest]
    public void A_failed_ratio_check_shows_the_ratio_and_the_measured_numbers()
    {
        AssertCheck(
            "Fails_a_ratio_check_with_the_measured_numbers",
            "check     parse.Ratio.Should().BeGreaterThan(100)",
            "at        CheckTests.cs:#",
            "actual    parse.Ratio = #",
            "expected  greater than 100",
            "detail    " + Parse);
    }

    [VerifyTest]
    public void A_failed_check_on_a_case_names_its_parameters()
    {
        AssertCheck(
            "Fails_a_case_value_with_its_parameters_in_the_detail_line",
            "check     allocate.Cases[0].Allocated.Should().Be(0)",
            "at        CheckTests.cs:#",
            "actual    allocate.Cases[0].Allocated = #",
            "expected  0",
            "detail    # more than expected",
            "          CaseBenchmarks.Allocate [Size=#]: @ ± @, Gen0 # per 1,000 operations, # iterations; report Fixture.CaseBenchmarks-report-github.md");
    }

    [VerifyTest]
    public void The_detail_line_says_when_the_build_is_not_optimized()
    {
        string[] lines =
        [
            "check     parse.Gen0.Should().Be(1)",
            "at        CheckTests.cs:#",
            "actual    parse.Gen0 = #",
            "expected  1",
            "detail    # less than expected",
        ];

        AssertCheck(Fixture.Release["Fails_with_the_build_in_the_detail_line"], [.. lines, "          " + Parse]);
        AssertCheck(Fixture.Debug["Fails_with_the_build_in_the_detail_line"], [.. lines, "          non-optimized build: " + Parse]);
    }

    [VerifyTest]
    public void Soft_checks_record_each_failed_benchmark_check()
    {
        var result = Fixture.Release["Records_each_failed_check_with_soft_checks"];

        Assert.True(result.Outcome == "Failed", result.ToString());
        Assert.Contains("  check 1 of 2  slow.Gen0.Should().Be(1)", result.Message);
        Assert.Contains("  check 2 of 2  slow.Should().BeFasterThan(fast)", result.Message);
    }

    [VerifyTest]
    public void Ratio_throws_when_the_baseline_did_not_run_and_says_how_to_add_it()
    {
        AssertThrown(
            "Fails_to_read_the_ratio_when_the_baseline_did_not_run",
            "ParserBenchmarks.Parse has no Ratio, because its baseline ParserBenchmarks.ParseLegacy did not run. " +
            "Add ParseLegacy to the filter of [BenchmarkTest<ParserBenchmarks>], or leave the filter empty.");
    }

    [VerifyTest]
    public void A_check_on_a_method_with_several_cases_throws_and_lists_them()
    {
        AssertThrown(
            "Fails_to_check_a_method_with_several_cases",
            "CaseBenchmarks.Allocate has 2 cases, so allocate.Should() has no single case to compare. Call Should() on each of Cases: [Size=16], [Size=32].");
        AssertThrown(
            "Fails_to_compare_with_a_method_with_several_cases",
            "CaseBenchmarks.Allocate has 2 cases, so NotAllocateMoreThan has no single case to compare with. Pass each of Cases: [Size=16], [Size=32].");
    }

    /// <summary>
    /// Each <c>benchmark-message</c> block of the guide and of the messages page has the shape of a fresh run's
    /// message, with each number and time in place of the run's. Run with <c>VERIFICATIONGLUE_ACCEPT_MESSAGES=1</c>
    /// to write the fresh messages into the pages.
    /// </summary>
    [VerifyTest]
    public void Each_benchmark_message_on_a_page_matches_a_fresh_run()
    {
        var stale = new List<string>();
        var shown = new HashSet<string>();
        foreach (var page in s_pages)
        {
            var path = Path.Combine(Fixture.Root, page);
            var text = File.ReadAllText(path).Replace("\r\n", "\n");
            var fresh = Block().Replace(text, match =>
            {
                var name = match.Groups["name"].Value;
                shown.Add(name);
                Assert.True(s_pageMessages.ContainsKey(name), $"{page} has a block '{name}' that names no fixture test.");
                return $"<!-- benchmark-message: {name} -->\n```text\n{Message(Fixture.Release[s_pageMessages[name]])}\n```\n<!-- endBenchmarkMessage -->";
            });

            if (Environment.GetEnvironmentVariable(AcceptVariable) == "1")
            {
                File.WriteAllText(path, fresh);
                continue;
            }

            stale.AddRange(Block().Matches(text)
                .Where(match => Shape(match.Groups["body"].Value) != Shape(Message(Fixture.Release[s_pageMessages[match.Groups["name"].Value]])))
                .Select(match => $"{page}, '{match.Groups["name"].Value}' shows:\n{match.Groups["body"].Value}\n" +
                    $"A fresh run gives:\n{Message(Fixture.Release[s_pageMessages[match.Groups["name"].Value]])}"));
        }

        Assert.Equal(s_pageMessages.Keys.Order(), shown.Order());
        Assert.True(stale.Count == 0, $"A benchmark message differs from a fresh run. Rerun with {AcceptVariable}=1 to update it.\n\n{string.Join("\n\n", stale)}");
    }

    /// <summary>
    /// The <c>check</c> section of a failed test's record as the exception's message gives it: each line without the
    /// record's indent, and the file name in place of the path on the <c>at</c> line.
    /// </summary>
    private static string Message(TrxResult result)
    {
        var lines = result.Message.Split('\n');
        var start = Array.FindIndex(lines, line => line.StartsWith("  check     ", StringComparison.Ordinal));
        Assert.True(start >= 0, $"The record has no check section:\n{result}");
        string[] labels = ["check", "at", "actual", "expected", "because", "detail"];
        var section = new List<string>();
        for (var i = start; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.StartsWith("            ", StringComparison.Ordinal))
            {
                section.Add(line[2..]);
                continue;
            }

            var label = line.Length > 2 ? line[2..].Split(' ')[0] : "";
            if (!line.StartsWith("  ", StringComparison.Ordinal) || !labels.Contains(label) || (label == "check" && i != start))
            {
                break;
            }

            section.Add(label == "at" ? "at        " + Path.GetFileName(line[12..]) : line[2..]);
        }

        return string.Join("\n", section);
    }

    /// <summary>The text with each number, and each time with its unit, written as <c>#</c>.</summary>
    private static string Shape(string text) => Number().Replace(text, "#");

    private static void AssertCheck(string test, params string[] lines) => AssertCheck(Fixture.Release[test], lines);

    private static void AssertCheck(TrxResult result, string[] lines)
    {
        Assert.True(result.Outcome == "Failed", result.ToString());
        var pattern = new StringBuilder("^");
        foreach (var character in string.Join("\n", lines))
        {
            pattern.Append(character switch
            {
                '#' => "[0-9][0-9.,]*",
                '@' => "[0-9][0-9.]* (ns|μs|ms|s)",
                _ => Regex.Escape(character.ToString()),
            });
        }

        var message = Message(result);
        Assert.True(Regex.IsMatch(message, pattern.Append('$').ToString()), $"The message does not have the expected shape.\nExpected:\n{string.Join("\n", lines)}\nActual:\n{message}");
    }

    private static void AssertThrown(string test, string message)
    {
        var result = Fixture.Release[test];
        Assert.True(result.Outcome == "Failed", $"{test}: {result}");
        Assert.Equal(message, result.Thrown);
    }

    [GeneratedRegex("<!-- benchmark-message: (?<name>[a-z0-9-]+) -->\n```text\n(?<body>.*?)\n```\n<!-- endBenchmarkMessage -->", RegexOptions.Singleline)]
    private static partial Regex Block();

    [GeneratedRegex("[0-9][0-9.,]*( (ns|μs|ms|s)\\b)?")]
    private static partial Regex Number();
}
