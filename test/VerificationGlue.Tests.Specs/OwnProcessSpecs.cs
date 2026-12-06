using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[OwnProcess]</c> from docs/design/processes.md, run on the fixture's OwnProcessTests.cs. A test in a
/// child process changes the environment and a static field and a later test sees neither, a crash fails
/// only its own test, the deadline ends a child that does not end, and a cancelled or dead runner cancels
/// its child, which still cleans up. <c>[EnvironmentVariable]</c> and <c>IOwnProcessMiddleware</c> run in the
/// runner's process around each child.
/// </summary>
public class OwnProcessSpecs
{
    /// <summary>The fixture's tests with <c>[OwnProcess]</c> and the tests that run beside them. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Reads_a_variable_in_a_static_field",
        "Reads_the_narrowest_value",
        "Does_not_see_a_removed_variable",
        "Reads_a_value_from_its_middleware",
        "Crashes_inside_its_middleware",
        "Fails_its_first_attempt_inside_middleware",
        "Never_starts_its_child",
        "Passes_before_its_middleware_fails",
        "Has_middleware_that_does_not_call_next",
        "Sets_the_region",
        "Fails_fast",
        "Fails_a_check_in_its_own_process",
        "Fails_a_check_in_the_runner",
        "Fails_on_its_first_attempt",
        "Leaves_a_foreground_thread",
        "Is_skipped_in_the_runner",
        "Runs_each_row_in_its_own_process(region: \"us\")",
        "Runs_each_row_in_its_own_process(region: \"eu\")",
        "Gets_a_row_that_a_new_process_does_not_return(process: 0)",
        "Sees_neither_change",
        "Hangs_after_its_result",
        "Passes_before_its_class_scope_fails",
        "Waits_in_its_own_process_for_the_run_to_be_cancelled",
    ];

    private const string CancelTest = "Fixture.OwnProcessCancelTests.Waits_in_its_own_process_for_the_run_to_be_cancelled(System.Threading.CancellationToken)";

    /// <summary>Every test of <see cref="Explicit"/> but the one that waits for a cancellation, in one run.</summary>
    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged(
        new Dictionary<string, string> { ["VG_FIXTURE_PROCESS_ROWS"] = "1", ["VG_FIXTURE_ENV_UNSET"] = "runner" },
        "--filter",
        string.Join('|', Explicit.Where(name => name != "Waits_in_its_own_process_for_the_run_to_be_cancelled").Select(name => "Name=" + (name.IndexOf('(') is > 0 and var open ? name[..open] : name)).Distinct())));

    [Fact]
    public void A_test_in_its_own_process_changes_the_environment_and_a_static_field_and_a_later_test_sees_neither()
    {
        var run = Run.Value;

        Assert.Equal("Passed", run.Results["Sets_the_region"].Outcome);
        Assert.Equal("Passed", run.Results["Sees_neither_change"].Outcome);
        var child = ProcessOf(run.Log, "Sets_the_region ran in process ");
        var runner = ProcessOf(run.Log, "Sees_neither_change ran in process ");
        Assert.NotEqual(runner, child);
        Assert.Contains($"Sees_neither_change ran in process {runner}: variable unset, field unset", run.Log);
        LifecycleLog.AssertInOrder(run.Log, $"Sets_the_region ran in process {child}", $"Sees_neither_change ran in process {runner}: variable unset, field unset");
        Assert.False(Directory.Exists(Path.Combine(Path.GetTempPath(), "vg-children-" + runner)), "The runner left the folder of the record files.");
    }

    [Fact]
    public void The_output_of_a_child_is_what_its_test_wrote_and_no_line_of_the_terminal()
    {
        var result = Run.Value.Results["Sets_the_region"];

        Assert.Equal("region set to eu-west\nwritten through the test output\n", result.Output);
    }

    [Fact]
    public void A_child_that_crashes_fails_only_its_own_test_and_the_message_gives_the_exit_code()
    {
        var run = Run.Value;

        Assert.True(run.Result.ExitCode == 2, run.Result.Output);
        var result = run.Results["Fails_fast"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Matches(@"^The child process for this test exited with code (-?\d+|-?\d+ \(0x[0-9A-F]{8}\)) before the test ended\.\n\nStandard error of the child process:\n", result.Message.Replace("\r\n", "\n"));
        if (!OperatingSystem.IsWindows())
        {
            Assert.StartsWith("The child process for this test exited with code 134 before the test ended.", result.Message);
        }

        Assert.Contains("The fixture ended its own process.", result.Message);
        Assert.Equal("written before the crash\n", result.Output);
        Assert.Equal("Passed", run.Results["Sets_the_region"].Outcome);
        Assert.Equal("Passed", run.Results["Sees_neither_change"].Outcome);
    }

    [Fact]
    public void A_failed_check_reads_the_same_in_a_child_as_in_the_runner()
    {
        var run = Run.Value;

        var child = run.Results["Fails_a_check_in_its_own_process"];
        var runner = run.Results["Fails_a_check_in_the_runner"];
        Assert.Equal("Failed", child.Outcome);
        Assert.Contains("  actual    total = 2", child.Message);
        Assert.Equal(Normalize(runner.Message), Normalize(child.Message));

        static string Normalize(string message) =>
            Regex.Replace(message.Replace("Fails_a_check_in_its_own_process", "NAME").Replace("Fails_a_check_in_the_runner", "NAME"), @"OwnProcessTests\.cs:\d+", "OwnProcessTests.cs:LINE");
    }

    [Fact]
    public void Each_attempt_runs_in_a_new_child_process()
    {
        var run = Run.Value;

        var result = run.Results["Fails_on_its_first_attempt"];
        Assert.Equal("Passed", result.Outcome);
        Assert.StartsWith("Passed on attempt 2 of 2.\n\nAttempt 1 failed:\nVerifyException: 1 check failed\n\ncheck     context.Attempt.Should().Be(2)\n", result.Output);
        var first = ProcessOf(run.Log, "attempt 1 of 2 ran in process ");
        var second = ProcessOf(run.Log, "attempt 2 of 2 ran in process ");
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Each_row_runs_in_its_own_child_which_reads_only_its_own_method_s_source()
    {
        var run = Run.Value;

        Assert.Equal("Passed", run.Results["Runs_each_row_in_its_own_process(region: \"us\")"].Outcome);
        Assert.Equal("Passed", run.Results["Runs_each_row_in_its_own_process(region: \"eu\")"].Outcome);
        var us = ProcessOf(run.Log, "row us ran in process ");
        var eu = ProcessOf(run.Log, "row eu ran in process ");
        Assert.NotEqual(us, eu);
        Assert.Contains($"regions read in process {us}", run.Log);
        Assert.Contains($"regions read in process {eu}", run.Log);
        var child = ProcessOf(run.Log, "Sets_the_region ran in process ");
        Assert.DoesNotContain($"regions read in process {child}", run.Log);
    }

    [Fact]
    public void A_row_that_the_child_s_source_does_not_return_fails_with_its_id()
    {
        var result = Assert.Single(Run.Value.Results, entry => entry.Key.StartsWith("Gets_a_row_that_a_new_process_does_not_return(", StringComparison.Ordinal)).Value;

        Assert.Equal("Failed", result.Outcome);
        Assert.Matches(
            @"^The child process found no test with the ID Fixture\.OwnProcessTests\.Gets_a_row_that_a_new_process_does_not_return\(System\.Int32\)#row\(System\.Int32:\d+\)\. A runtime data source may return other rows in a new process\.$",
            result.Message);
        Assert.DoesNotContain(Run.Value.Log, line => line.StartsWith("row of process ", StringComparison.Ordinal));
    }

    [Fact]
    public void A_skipped_test_starts_no_child_process()
    {
        var run = Run.Value;

        Assert.Equal("NotExecuted", run.Results["Is_skipped_in_the_runner"].Outcome);
        Assert.Equal("Skipped before a child process starts.", run.Results["Is_skipped_in_the_runner"].Message);
        Assert.DoesNotContain("Is_skipped_in_the_runner ran", run.Log);
    }

    [Fact]
    public void A_class_scope_that_fails_to_dispose_in_the_child_fails_the_test()
    {
        var result = Run.Value.Results["Passes_before_its_class_scope_fails"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("Disposing the class scope Fixture.OwnProcessScopeTests in the child process failed: The class scope failed to dispose.", result.Message);
        Assert.Contains("Passes_before_its_class_scope_fails ran", Run.Value.Log);
    }

    [Fact]
    public void A_static_field_in_the_child_reads_the_variable_that_EnvironmentVariable_sets_with_no_reset()
    {
        var run = Run.Value;

        Assert.Equal("Passed", run.Results["Reads_a_variable_in_a_static_field"].Outcome);
        var child = ProcessOf(run.Log, "Reads_a_variable_in_a_static_field ran in process ");
        Assert.Contains($"Reads_a_variable_in_a_static_field ran in process {child}: eu-west", run.Log);
        Assert.Null(Environment.GetEnvironmentVariable("VG_FIXTURE_ENV_REGION"));
    }

    [Fact]
    public void A_method_value_replaces_a_class_value_and_a_class_value_replaces_an_assembly_value()
    {
        var run = Run.Value;

        Assert.Equal("Passed", run.Results["Reads_the_narrowest_value"].Outcome);
        Assert.Contains("Reads_the_narrowest_value read level method, class class, assembly assembly, runner runner", run.Log);
    }

    [Fact]
    public void A_null_value_removes_a_variable_that_the_runner_has()
    {
        var run = Run.Value;

        Assert.Equal("Passed", run.Results["Does_not_see_a_removed_variable"].Outcome);
        Assert.Contains("Does_not_see_a_removed_variable read unset", run.Log);
        Assert.Contains(run.Log, line => line.StartsWith("Reads_the_narrowest_value read ", StringComparison.Ordinal) && line.EndsWith(", runner runner", StringComparison.Ordinal));
    }

    [Fact]
    public void Middleware_runs_in_the_runner_before_the_child_starts_and_after_it_exits_and_hands_the_child_a_value()
    {
        var run = Run.Value;

        var result = run.Results["Reads_a_value_from_its_middleware"];
        Assert.Equal("Passed", result.Outcome);
        var runner = ProcessOf(run.Log, "middleware setup for Reads_a_value_from_its_middleware attempt 1 of 1 in process ");
        var child = ProcessOf(run.Log, "Reads_a_value_from_its_middleware ran in process ");
        Assert.NotEqual(runner, child);
        Assert.Equal(runner, ProcessOf(run.Log, "Sees_neither_change ran in process "));
        LifecycleLog.AssertInOrder(
            run.Log,
            $"middleware setup for Reads_a_value_from_its_middleware attempt 1 of 1 in process {runner}",
            $"Reads_a_value_from_its_middleware ran in process {child}: set by process {runner}",
            $"middleware teardown for Reads_a_value_from_its_middleware attempt 1 in process {runner}");
        Assert.Equal("middleware wrote this before the child\nwritten by the child\nmiddleware wrote this after the child\n", result.Output);
    }

    [Fact]
    public void Middleware_teardown_runs_after_a_child_that_crashes()
    {
        var run = Run.Value;

        var result = run.Results["Crashes_inside_its_middleware"];
        Assert.Equal("Failed", result.Outcome);
        Assert.StartsWith("The child process for this test exited with code ", result.Message);
        Assert.Contains("The fixture ended its own process inside middleware.", result.Message);
        var runner = ProcessOf(run.Log, "middleware setup for Crashes_inside_its_middleware attempt 1 of 1 in process ");
        var child = ProcessOf(run.Log, "Crashes_inside_its_middleware ran in process ");
        LifecycleLog.AssertInOrder(
            run.Log,
            $"middleware setup for Crashes_inside_its_middleware attempt 1 of 1 in process {runner}",
            $"Crashes_inside_its_middleware ran in process {child}",
            $"middleware teardown for Crashes_inside_its_middleware attempt 1 in process {runner}");
        Assert.Equal("middleware wrote this before the child\nmiddleware wrote this after the child\n", result.Output);
    }

    [Fact]
    public void Middleware_that_throws_before_next_fails_the_test_with_its_message_and_starts_no_child()
    {
        var run = Run.Value;

        var result = run.Results["Never_starts_its_child"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The middleware failed before the child started.", result.Message);
        Assert.DoesNotContain("Never_starts_its_child ran", run.Log);
        var runner = ProcessOf(run.Log, "middleware setup for Never_starts_its_child attempt 1 of 1 in process ");
        LifecycleLog.AssertInOrder(
            run.Log,
            $"middleware setup for Never_starts_its_child attempt 1 of 1 in process {runner}",
            $"ThrowBeforeChild ran in process {runner}",
            $"middleware teardown for Never_starts_its_child attempt 1 in process {runner}");
    }

    [Fact]
    public void Middleware_that_throws_after_next_fails_a_test_that_passed_in_its_child()
    {
        var run = Run.Value;

        var result = run.Results["Passes_before_its_middleware_fails"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The middleware failed after the child exited.", result.Message);
        Assert.Contains("Passes_before_its_middleware_fails ran", run.Log);
    }

    [Fact]
    public void Middleware_that_returns_without_calling_next_fails_the_test()
    {
        var run = Run.Value;

        var result = run.Results["Has_middleware_that_does_not_call_next"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("No child process started, because an IOwnProcessMiddleware returned without calling next.", result.Message);
        Assert.DoesNotContain("Has_middleware_that_does_not_call_next ran", run.Log);
    }

    [Fact]
    public void Each_attempt_runs_the_middleware_again_around_its_own_child()
    {
        var run = Run.Value;

        Assert.Equal("Passed", run.Results["Fails_its_first_attempt_inside_middleware"].Outcome);
        var runner = ProcessOf(run.Log, "middleware setup for Fails_its_first_attempt_inside_middleware attempt 1 of 2 in process ");
        var first = ProcessOf(run.Log, "Fails_its_first_attempt_inside_middleware attempt 1 ran in process ");
        var second = ProcessOf(run.Log, "Fails_its_first_attempt_inside_middleware attempt 2 ran in process ");
        Assert.NotEqual(first, second);
        LifecycleLog.AssertInOrder(
            run.Log,
            $"middleware setup for Fails_its_first_attempt_inside_middleware attempt 1 of 2 in process {runner}",
            $"Fails_its_first_attempt_inside_middleware attempt 1 ran in process {first}",
            $"middleware teardown for Fails_its_first_attempt_inside_middleware attempt 1 in process {runner}",
            $"middleware setup for Fails_its_first_attempt_inside_middleware attempt 2 of 2 in process {runner}",
            $"Fails_its_first_attempt_inside_middleware attempt 2 ran in process {second}",
            $"middleware teardown for Fails_its_first_attempt_inside_middleware attempt 2 in process {runner}");
    }

    [Fact]
    public void A_child_that_does_not_end_by_the_deadline_is_ended_and_its_test_times_out()
    {
        var run = Run.Value;

        var result = run.Results["Hangs_after_its_result"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The child process for this test did not end within 2 × 2000 ms + 15 s of the test's start, so the runner ended it.", result.Message);
        Assert.True(result.Duration >= TimeSpan.FromSeconds(19), result.Duration.ToString());
        Assert.Equal(1, run.Counters["timeout"]);
        var child = ProcessOf(run.Log, "Hangs_after_its_result ran in process ");
        Assert.False(IsRunning(child), $"The child process {child} still runs.");
        var runner = ProcessOf(run.Log, "middleware setup for Hangs_after_its_result attempt 1 of 1 in process ");
        LifecycleLog.AssertInOrder(run.Log, $"Hangs_after_its_result ran in process {child}", $"middleware teardown for Hangs_after_its_result attempt 1 in process {runner}");
    }

    [Fact]
    public void A_child_that_does_not_exit_after_its_test_ends_is_ended_and_its_test_passes()
    {
        var run = Run.Value;

        var result = run.Results["Leaves_a_foreground_thread"];
        Assert.Equal("Passed", result.Outcome);
        Assert.Equal("The child process did not exit within 5 s of the end of the test, so the runner ended it.\n", result.Output);
        var child = ProcessOf(run.Log, "Leaves_a_foreground_thread ran in process ");
        Assert.False(IsRunning(child), $"The child process {child} still runs.");
    }

    [Fact]
    public void A_cancelled_run_cancels_the_child_and_the_child_cleans_up()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", CancelTest, "--timeout", "10s");

        Assert.True(result.ExitCode == 3, result.Output);
        var child = ProcessOf(log, "child waits in process ");
        var runner = ProcessOf(log, "middleware setup for Waits_in_its_own_process_for_the_run_to_be_cancelled attempt 1 of 1 in process ");
        Assert.NotEqual(runner, child);
        LifecycleLog.AssertInOrder(
            log,
            "Class scope created: Fixture.OwnProcessCancelTests",
            $"child waits in process {child}",
            "child token cancelled: True",
            "Test scope disposing: " + CancelTest,
            "Class scope disposing: Fixture.OwnProcessCancelTests",
            $"middleware teardown for Waits_in_its_own_process_for_the_run_to_be_cancelled attempt 1 in process {runner}");
        Assert.Contains(
            CancelTest + " failed after the run was cancelled. The test run summary does not count this failure.\n  ChildProcessException: The child process was cancelled with the run.\n",
            result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public void A_child_cancels_and_cleans_up_when_its_runner_dies()
    {
        var logPath = Path.Combine(Path.GetTempPath(), "vg-fixture-" + Guid.NewGuid().ToString("N") + ".log");
        try
        {
            using var runner = StartFixture(logPath, "--filter-uid", CancelTest);
            var child = 0;
            Assert.True(
                Eventually(TimeSpan.FromMinutes(2), () => Lines(logPath).FirstOrDefault(line => line.StartsWith("child waits in process ", StringComparison.Ordinal)) is { } line && int.TryParse(line["child waits in process ".Length..], out child)),
                "The child did not start its test:\n" + string.Join('\n', Lines(logPath)));

            runner.Kill(entireProcessTree: false);

            Assert.True(
                Eventually(TimeSpan.FromSeconds(30), () => Lines(logPath).Contains("Class scope disposing: Fixture.OwnProcessCancelTests")),
                "The child did not clean up:\n" + string.Join('\n', Lines(logPath)));
            LifecycleLog.AssertInOrder(
                Lines(logPath),
                "child token cancelled: True",
                "Test scope disposing: " + CancelTest,
                "Class scope disposing: Fixture.OwnProcessCancelTests");
            Assert.True(Eventually(TimeSpan.FromSeconds(30), () => !IsRunning(child)), $"The child process {child} still runs.");
        }
        finally
        {
            File.Delete(logPath);
        }
    }

    [Fact]
    public void A_child_writes_a_missing_record_when_its_id_selects_no_test()
    {
        var records = Path.Combine(Path.GetTempPath(), "vg-records-" + Guid.NewGuid().ToString("N") + ".jsonl");
        try
        {
            var result = Fixture.Run("--vg-child", records, "--filter-uid", "Fixture.NoSuchTests.Missing()");

            Assert.True(result.ExitCode == 8, result.Output);
            var lines = File.ReadAllLines(records);
            Assert.Equal(2, lines.Length);
            using var missing = JsonDocument.Parse(lines[0]);
            Assert.Equal("missing", missing.RootElement.GetProperty("record").GetString());
            Assert.Equal(1, missing.RootElement.GetProperty("version").GetInt32());
            Assert.Equal("Fixture.NoSuchTests.Missing()", missing.RootElement.GetProperty("uid").GetString());
            Assert.Equal("""{"record":"end"}""", lines[1]);
        }
        finally
        {
            File.Delete(records);
        }
    }

    [Theory]
    [InlineData("--vg-child-attempt needs --vg-child.", "--vg-child-attempt", "1/2")]
    [InlineData("--vg-child needs --filter-uid with exactly one test ID.", "--vg-child", "records.jsonl")]
    [InlineData("--vg-child needs --filter-uid with exactly one test ID.", "--vg-child", "records.jsonl", "--filter-uid", "A()", "B()")]
    [InlineData("The --vg-child-attempt value '3/2' is not valid", "--vg-child", "records.jsonl", "--filter-uid", "A()", "--vg-child-attempt", "3/2")]
    public void The_child_options_are_checked_before_any_test_runs(string message, params string[] arguments)
    {
        var result = Fixture.Run(arguments);

        Assert.True(result.ExitCode == 5, result.Output);
        Assert.Contains(message, result.Output);
    }

    private static int ProcessOf(string[] log, string prefix)
    {
        var line = Assert.Single(log, line => line.StartsWith(prefix, StringComparison.Ordinal));
        return int.Parse(line[prefix.Length..].Split(':')[0], System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// The log's lines while the fixture may still write it. File.ReadAllLines shares the file for reading
    /// only, so on Windows an append from the child at that moment fails and the child's test fails.
    /// </summary>
    private static string[] Lines(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return [];
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        }
        catch (IOException)
        {
            return [];
        }
    }

    private static bool Eventually(TimeSpan limit, Func<bool> condition)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.Elapsed > limit)
            {
                return false;
            }

            Thread.Sleep(100);
        }

        return true;
    }

    /// <summary>Starts the fixture as <see cref="Fixture.Run(string[])"/> does, without waiting for it, and drops its output.</summary>
    private static System.Diagnostics.Process StartFixture(string logPath, params string[] arguments)
    {
        var start = new ProcessStartInfo(Fixture.Executable)
        {
            WorkingDirectory = Fixture.OutputDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var variable in start.Environment.Keys.Where(key => key.StartsWith("TESTINGPLATFORM_", StringComparison.Ordinal)).ToList())
        {
            start.Environment.Remove(variable);
        }

        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        start.Environment["NO_COLOR"] = "1";
        start.Environment["VERIFICATIONGLUE_AGENT"] = "0";
        start.Environment["VG_FIXTURE_LOG"] = logPath;
        var process = System.Diagnostics.Process.Start(start)!;
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }
}
