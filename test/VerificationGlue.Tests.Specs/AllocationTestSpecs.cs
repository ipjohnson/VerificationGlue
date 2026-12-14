using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[AllocationTest]</c> through the fixture's AllocationTests.cs: the runner measures only the test method's body
/// through the flow of its execution context, retries a run that saw a gen2 collection, and fails with the bytes and
/// what it saw while it measured them.
/// </summary>
public partial class AllocationTestSpecs
{
    /// <summary>The fixture's tests in AllocationTests.cs. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Sync_body_allocates_an_array",
        "Task_body_allocates_an_array",
        "ValueTask_body_allocates_an_array",
        "Sync_body_fails_with_the_bytes",
        "Task_body_fails_with_the_bytes",
        "ValueTask_body_fails_with_the_bytes",
        "Empty_sync_body",
        "Empty_task_body",
        "Empty_async_body",
        "Empty_body_with_a_row(quantity: 1)",
        "Empty_body_with_a_row(quantity: 2)",
        "Fails_a_gen2_collection_on_every_try",
        "Measures_the_same_bytes_through_gen0_collections",
        "Measures_its_body_on_the_thread_pool_under_a_time_limit",
        "Stops_measuring_at_its_time_limit",
        "Empty_body_of_a_class_that_allocates_around_it",
        "Rents_and_returns_under_noise",
        "Rents_and_returns_across_an_await",
        "Allocates_once_in_1000_calls_over_1000_operations",
        "Allocates_once_in_1000_calls_in_one_operation",
        "Fails_with_UntilStable_and_Operations",
        "Settles_after_its_first_60_calls",
        "Fails_when_its_bytes_do_not_settle",
        "Refuses_0_operations",
        "Fails_with_the_batches_it_took_to_settle",
    ];

    private static readonly string Filter = string.Join('|', Explicit.Select(name => "Name=" + name.Split('(')[0]).Distinct());

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--filter", Filter));

    private static readonly string Build = Fixture.Configuration == "Debug"
        ? "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer disabled, so the body ran without optimization"
        : "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer enabled";

    /// <summary>The fixture test whose message each <c>allocation-message</c> block of the guide shows.</summary>
    private static readonly Dictionary<string, string> PageMessages = new()
    {
        ["exact"] = "Sync_body_fails_with_the_bytes",
        ["gen2"] = "Fails_a_gen2_collection_on_every_try",
    };

    [Theory]
    [InlineData("Sync_body_allocates_an_array")]
    [InlineData("Task_body_allocates_an_array")]
    [InlineData("ValueTask_body_allocates_an_array")]
    public void A_body_that_allocates_exactly_the_bytes_passes(string test)
    {
        var result = Run.Value.Results[test];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Theory]
    [InlineData("Empty_sync_body")]
    [InlineData("Empty_task_body")]
    [InlineData("Empty_async_body")]
    [InlineData("Empty_body_with_a_row(quantity: 1)")]
    [InlineData("Empty_body_with_a_row(quantity: 2)")]
    public void An_empty_body_measures_0_bytes(string test)
    {
        var result = Run.Value.Results[test];

        // The fixture's Empty_async_body expects the state machine class that a Debug build allocates, and 0 bytes in Release.
        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void The_class_its_setup_its_parameters_and_its_disposal_are_not_measured()
    {
        var result = Run.Value.Results["Empty_body_of_a_class_that_allocates_around_it"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void The_measurement_counts_as_a_check()
    {
        var result = Run.Value.Results["Empty_sync_body"];

        Assert.DoesNotContain("Ran no check.", result.Output);
    }

    [Fact]
    public void A_sync_body_fails_with_the_expected_and_measured_bytes_and_what_the_runner_saw()
    {
        var result = Run.Value.Results["Sync_body_fails_with_the_bytes"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0)]",
            "actual    1024 bytes",
            "expected  0 bytes",
            "detail    1024 more than expected",
            "runs: 1024, 1024, 1024 bytes",
            "tries: 3, 0 discarded because a gen2 collection ran, at most 5 a run",
            "collections during the tries: gen0 ",
            "warm-up: 1 call",
            "Operations: 1 call a run",
            Build);
        Assert.Matches(new Regex(@"collections during the tries: gen0 \d+, gen1 \d+, gen2 0"), result.Message);
    }

    [Fact]
    public void An_exact_failure_with_no_properties_gives_the_same_text_as_before_Mode_and_Tolerance()
    {
        var result = Run.Value.Results["Sync_body_fails_with_the_bytes"];
        var lines = result.Message.Replace("\r\n", "\n").Split('\n').Select(line => line.Trim()).ToList();
        var check = lines.FindIndex(line => line.StartsWith("check ", StringComparison.Ordinal));
        var text = lines.Skip(check).Take(11).Where(line => !line.StartsWith("at ", StringComparison.Ordinal))
            .Select(line => Regex.Replace(line, @"gen0 \d+, gen1 \d+", "gen0 N, gen1 N"));

        Assert.Equal(
            [
                "check     [AllocationTest(0)]",
                "actual    1024 bytes",
                "expected  0 bytes",
                "detail    1024 more than expected",
                "runs: 1024, 1024, 1024 bytes",
                "tries: 3, 0 discarded because a gen2 collection ran, at most 5 a run",
                "collections during the tries: gen0 N, gen1 N, gen2 0",
                "warm-up: 1 call",
                "Operations: 1 call a run",
                Build,
            ],
            text);
    }

    [Fact]
    public void A_Task_body_fails_with_its_warm_up()
    {
        var result = Run.Value.Results["Task_body_fails_with_the_bytes"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0, WarmUp = 3)]",
            "actual    1024 bytes",
            "expected  0 bytes",
            "detail    1024 more than expected",
            "runs: 1024, 1024, 1024 bytes",
            "warm-up: 3 calls",
            Build);
    }

    [Fact]
    public void A_ValueTask_body_that_allocates_less_fails_with_the_difference()
    {
        var result = Run.Value.Results["ValueTask_body_fails_with_the_bytes"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(2000)]",
            "actual    1024 bytes",
            "expected  2000 bytes",
            "detail    976 less than expected",
            "runs: 1024, 1024, 1024 bytes",
            "warm-up: 1 call",
            Build);
    }

    [Fact]
    public void A_run_that_sees_a_gen2_collection_on_every_try_fails_with_that_reason_and_no_count()
    {
        var result = Run.Value.Results["Fails_a_gen2_collection_on_every_try"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0)]",
            "actual    no count",
            "expected  0 bytes",
            "detail    each of the 5 tries of run 1 saw a gen2 collection, so the runner gives no count",
            "runs: none",
            "tries: 5, 5 discarded because a gen2 collection ran, at most 5 a run",
            "gen2 5",
            "warm-up: 1 call",
            Build);
    }

    [Fact]
    public void A_body_that_causes_gen0_collections_measures_the_same_bytes_as_without_them()
    {
        var run = Run.Value;
        var result = run.Results["Measures_the_same_bytes_through_gen0_collections"];
        var line = Assert.Single(run.Log, line => line.StartsWith("collections Measures_the_same_bytes_through_gen0_collections ", StringComparison.Ordinal));
        var gen0 = int.Parse(Regex.Match(line, @"gen0=(\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

        // The body allocates 8192 arrays that measure 8216 bytes each without a collection, 64 MiB in all.
        Assert.True(result.Outcome == "Passed", result.Message);
        Assert.True(gen0 >= 3, line);
    }

    [Fact]
    public void A_body_that_rents_from_the_shared_pool_measures_exactly_in_20_of_20_runs_under_gen2_and_background_collections()
    {
        var run = Run.Value;
        var result = run.Results["Rents_and_returns_under_noise"];
        var before = run.Log.Where(line => line.StartsWith("noise before the body ", StringComparison.Ordinal)).ToArray();
        var background = run.Log.Where(line => line.StartsWith("noise background=", StringComparison.Ordinal)).ToArray();

        Assert.True(result.Outcome == "Passed", result.Message);
        Assert.Equal(20, before.Length);
        Assert.All(before, line => Assert.DoesNotContain("gen2=0", line, StringComparison.Ordinal));
        Assert.Equal(20, background.Length);
        Assert.Contains("noise background=True", background);
    }

    [Fact]
    public void A_body_that_rents_and_returns_across_an_await_measures_exactly_in_20_of_20_runs()
    {
        var result = Run.Value.Results["Rents_and_returns_across_an_await"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void A_body_under_a_time_limit_is_measured_on_the_thread_pool()
    {
        var result = Run.Value.Results["Measures_its_body_on_the_thread_pool_under_a_time_limit"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void The_measurement_stops_at_the_time_limit()
    {
        var run = Run.Value;
        var result = run.Results["Stops_measuring_at_its_time_limit"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.AllocationTests.Stops_measuring_at_its_time_limit.", result.Thrown);
        Assert.InRange(run.Log.Count(line => line == "allocation call"), 1, 10);
        Assert.True(result.Duration < TimeSpan.FromSeconds(2), result.Duration.ToString());
    }

    [Fact]
    public void A_body_that_allocates_once_in_1000_calls_measures_8_bytes_with_1000_operations()
    {
        var result = Run.Value.Results["Allocates_once_in_1000_calls_over_1000_operations"];

        // The body allocates a byte[8192], 8216 bytes, once in 1000 calls, and 8.216 rounds to 8.
        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void The_fewest_of_the_single_call_runs_misses_an_allocation_made_once_in_1000_calls()
    {
        var result = Run.Value.Results["Allocates_once_in_1000_calls_in_one_operation"];

        // At most one of the three measured calls allocates, so the fewest bytes are 0.
        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void A_failure_names_UntilStable_the_batches_it_took_and_Operations()
    {
        var result = Run.Value.Results["Fails_with_UntilStable_and_Operations"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0, UntilStable = true, Operations = 1000)]",
            "actual    8 bytes",
            "expected  0 bytes",
            "detail    8 more than expected",
            "runs: 8, 8, 8 bytes",
            "tries: 3, 0 discarded because a gen2 collection ran, at most 5 a run",
            "warm-up: UntilStable, the bytes settled after 3 batches of 50 calls with a 200 ms pause after each",
            "batches: 8, 8, 8 bytes",
            "Operations: 1000 calls a run, so each run is its bytes divided by 1000 and rounded to even",
            Build);
    }

    [Fact]
    public void UntilStable_measures_the_bytes_after_they_settle()
    {
        var result = Run.Value.Results["Settles_after_its_first_60_calls"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void UntilStable_stops_after_two_equal_batches_from_the_second_on_and_reports_the_batches()
    {
        var run = Run.Value;
        var result = run.Results["Fails_with_the_batches_it_took_to_settle"];

        // The first batch measures call 51, which allocates. The second and third measure calls 102 and 153.
        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(1024, UntilStable = true)]",
            "actual    0 bytes",
            "runs: 0, 0, 0 bytes",
            "warm-up: UntilStable, the bytes settled after 3 batches of 50 calls with a 200 ms pause after each",
            "batches: 1024, 0, 0 bytes",
            "Operations: 1 call a run",
            Build);

        // 3 batches of 50 calls, a measured call after each, then 3 measured runs.
        Assert.Contains("until stable calls=156", run.Log);
    }

    [Fact]
    public void UntilStable_measures_after_10_batches_when_the_bytes_do_not_settle_and_says_so()
    {
        var result = Run.Value.Results["Fails_when_its_bytes_do_not_settle"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0, UntilStable = true)]",
            "warm-up: UntilStable, the bytes did not settle in 10 batches of 50 calls with a 200 ms pause after each",
            "batches: ",
            "Operations: 1 call a run",
            Build);
        var batches = Regex.Match(result.Message, "batches: ([0-9, ]+) bytes").Groups[1].Value.Split(", ");
        Assert.Equal(10, batches.Length);
        Assert.Equal(10, batches.Distinct().Count());
    }

    [Fact]
    public void Operations_0_is_refused()
    {
        var result = Run.Value.Results["Refuses_0_operations"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("Operations is the calls of the body in one measured run, 1 or more. (Parameter 'Operations')", result.Thrown, StringComparison.Ordinal);
    }

    /// <summary>
    /// Each <c>allocation-message</c> block of docs/guide/allocation-tests.md is the message of a fresh run of its
    /// fixture test, with the gen0 and gen1 counts left out and the build line of a Release build. Run with
    /// <c>VERIFICATIONGLUE_ACCEPT_MESSAGES=1</c> to write the fresh messages into the page.
    /// </summary>
    [Fact]
    public void The_guide_shows_the_message_of_a_fresh_run()
    {
        var path = Path.Combine(Fixture.RepositoryRoot, "docs", "guide", "allocation-tests.md");
        var page = File.ReadAllText(path).Replace("\r\n", "\n");
        var blocks = PageMessage().Matches(page);
        Assert.Equal(PageMessages.Keys.Order(), blocks.Select(block => block.Groups["name"].Value).Order());

        var fresh = PageMessage().Replace(page, block =>
        {
            var name = block.Groups["name"].Value;
            return $"<!-- allocation-message: {name} -->\n```text\n{PageText(Run.Value.Results[PageMessages[name]].Message)}\n```\n<!-- endAllocationMessage -->";
        });

        if (Environment.GetEnvironmentVariable("VERIFICATIONGLUE_ACCEPT_MESSAGES") == "1")
        {
            File.WriteAllText(path, fresh);
            return;
        }

        Assert.Equal(Collections().Replace(fresh, "gen0 #, gen1 #"), Collections().Replace(page, "gen0 #, gen1 #"));
    }

    /// <summary>The lines of <paramref name="message"/> from its check to its build line, as a Release build gives them.</summary>
    private static string PageText(string message)
    {
        var lines = message.Replace("\r\n", "\n").Split('\n').Select(line => line.TrimEnd()).ToList();
        var check = lines.FindIndex(line => line.TrimStart().StartsWith("check ", StringComparison.Ordinal));
        Assert.True(check >= 0, message);
        var build = lines.FindIndex(check, line => line.Contains("build: ", StringComparison.Ordinal));
        Assert.True(build > check, message);
        var indent = lines[check].Length - lines[check].TrimStart().Length;
        return string.Join('\n', lines.Skip(check).Take(build - check + 1).Select(line => line[Math.Min(indent, line.Length - line.TrimStart().Length)..])).Replace(
            "was built with the JIT optimizer disabled, so the body ran without optimization",
            "was built with the JIT optimizer enabled");
    }

    [GeneratedRegex("<!-- allocation-message: (?<name>[a-z0-9-]+) -->\n```text\n(?<body>.*?)\n```\n<!-- endAllocationMessage -->", RegexOptions.Singleline)]
    private static partial Regex PageMessage();

    [GeneratedRegex(@"gen0 \d+, gen1 \d+")]
    private static partial Regex Collections();

    private static void AssertLinesInOrder(string message, params string[] parts)
    {
        var positions = parts.Select(part => message.IndexOf(part, StringComparison.Ordinal)).ToArray();
        Assert.True(positions.All(position => position >= 0), message);
        Assert.True(positions.SequenceEqual(positions.Order()), message);
    }
}
