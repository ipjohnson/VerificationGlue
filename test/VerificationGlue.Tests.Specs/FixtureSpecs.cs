namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Fixtures and the values, settings and overrides of a scope from docs/design/fixtures-and-leases.md,
/// checked through the tests in test/VerificationGlue.Tests.Fixture/FixtureTests.cs.
/// </summary>
public class FixtureSpecs
{
    private static readonly string[] Classes =
    [
        "AssemblyFixtureTests", "OtherAssemblyFixtureTests", "ClassFixtureTests", "SharedSettingsTests", "UnreadSettingsTests",
        "LazyFixtureTests", "OtherLazyFixtureTests", "TestFixtureTests", "BrokenFixtureTests", "OtherBrokenFixtureTests",
        "SkippedFixtureTests", "ScopeValueTests", "RetriedFixtureTests",
    ];

    internal static readonly string[] Passing =
    [
        "First_reads_the_assembly_server",
        "Second_reads_the_assembly_server",
        "Other_class_reads_the_assembly_server",
        "Reads_the_class_database_setting",
        "A_test_setting_replaces_the_class_setting",
        "The_class_container_reads_the_class_setting",
        "First_class_gets_the_shared_clock",
        "Second_class_gets_the_same_clock",
        "First_gets_its_own_database",
        "Second_gets_its_own_database",
        "Gets_a_new_test_fixture_on_each_attempt",
        "A_test_scope_reads_the_class_value_and_its_own_wins",
        "Settings_are_closed_once_the_test_runs",
    ];

    internal static readonly string[] Failing =
    [
        "Fails_when_a_test_setting_meets_a_shared_container",
        "Fails_when_its_container_reads_no_settings",
        "Fails_when_its_fixture_fails",
        "Fails_with_the_kept_failure",
        "GetValue_names_the_type_it_did_not_find",
    ];

    internal static readonly string[] Skipped = ["Is_skipped_when_its_fixture_skips"];

    private static readonly Dictionary<string, string> LogFixtures = new() { ["VG_FIXTURE_FIXTURES"] = "1" };

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged(
        LogFixtures,
        "--vg-filter", string.Join(" | ", Classes.Select(name => $"name:Fixture.{name}.*"))));

    [Fact]
    public void An_assembly_fixture_starts_once_and_each_bootstrap_reads_it_from_its_scope()
    {
        var run = Run.Value;

        Assert.Single(run.Log, "assembly server started");
        Assert.Equal("assembly server started", run.Log[0]);
        var read = run.Log.Where(line => line.Contains(" read server_", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, read.Count);
        Assert.Single(read.Select(line => line[(line.IndexOf(" read ", StringComparison.Ordinal) + 6)..]).Distinct());
        AssertPassed(run, "First_reads_the_assembly_server", "Second_reads_the_assembly_server", "Other_class_reads_the_assembly_server");
    }

    [Fact]
    public void An_assembly_fixture_is_disposed_once_after_the_last_test()
    {
        var log = Run.Value.Log;

        Assert.Single(log, "assembly server disposed");
        Assert.Equal("assembly server disposed", log[^1]);
    }

    [Fact]
    public void A_class_fixture_starts_before_the_class_listeners_after_it_and_is_disposed_after_them()
    {
        var run = Run.Value;

        Assert.Single(run.Log, "class database started on Fixture.ClassFixtureTests");
        Assert.Single(run.Log, "class database disposed: Fixture.ClassFixtureTests");
        LifecycleLog.AssertInOrder(
            run.Log,
            "class database started on Fixture.ClassFixtureTests",
            "Class scope created: Fixture.ClassFixtureTests",
            "Class scope disposing: Fixture.ClassFixtureTests",
            "class database disposed: Fixture.ClassFixtureTests",
            "assembly server disposed");
        var disposing = Array.IndexOf(run.Log, "Class scope disposing: Fixture.ClassFixtureTests");
        var read = run.Log.Select((line, index) => (line, index)).Where(entry => entry.line.Contains("_setting read Server=server_", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, read.Count);
        Assert.All(read, entry => Assert.True(entry.index < disposing, entry.line));
        Assert.Single(read.Select(entry => entry.line[(entry.line.IndexOf(" read ", StringComparison.Ordinal) + 6)..]).Distinct());
    }

    [Fact]
    public void A_scope_setting_reaches_the_container_and_a_narrower_setting_wins()
    {
        AssertPassed(Run.Value, "Reads_the_class_database_setting", "A_test_setting_replaces_the_class_setting", "The_class_container_reads_the_class_setting");
    }

    [Fact]
    public void A_test_setting_fails_a_test_whose_container_is_shared()
    {
        var run = Run.Value;
        var result = run.Results["Fails_when_a_test_setting_meets_a_shared_container"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("The test adds the settings ConnectionStrings:Shop, but its container SettingsBootstrap is shared with Scope = Class, and a child container takes no settings.", result.Message);
        Assert.DoesNotContain("Fails_when_a_test_setting_meets_a_shared_container ran", run.Log);
    }

    [Fact]
    public void A_setting_fails_a_test_whose_bootstrap_does_not_read_settings()
    {
        var run = Run.Value;
        var result = run.Results["Fails_when_its_container_reads_no_settings"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains(
            "The scopes of the test add the settings ConnectionStrings:Shop, but its container FixtureBootstrap does not read settings, because its bootstrap does not implement IReadsTestSettings.",
            result.Message);
        Assert.DoesNotContain("Fails_when_its_container_reads_no_settings ran", run.Log);
    }

    [Fact]
    public void An_assembly_fixture_named_on_classes_starts_once_and_each_class_adds_its_override()
    {
        var run = Run.Value;

        Assert.Single(run.Log, "shared clock started");
        Assert.Single(run.Log, "shared clock disposed");
        LifecycleLog.AssertInOrder(run.Log, "assembly server started", "shared clock started", "shared clock disposed", "assembly server disposed");
        AssertPassed(run, "First_class_gets_the_shared_clock", "Second_class_gets_the_same_clock");
    }

    [Fact]
    public void An_assembly_fixture_named_on_classes_does_not_start_when_none_of_them_is_selected()
    {
        var (result, log) = Fixture.RunLogged(LogFixtures, "--vg-filter", "name:Fixture.ScopeValueTests.A_test_scope_reads_the_class_value_and_its_own_wins");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.DoesNotContain("shared clock started", log);
        Assert.Equal(["assembly server started", "assembly server disposed"], log.Where(line => line.StartsWith("assembly server", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_test_fixture_starts_for_each_test_and_is_disposed_after_the_test_container()
    {
        var log = Run.Value.Log;
        var first = DatabaseOf(log, "First_gets_its_own_database");
        var second = DatabaseOf(log, "Second_gets_its_own_database");

        Assert.NotEqual(first, second);
        foreach (var (name, test) in new[] { (first, "First_gets_its_own_database"), (second, "Second_gets_its_own_database") })
        {
            var uid = $"Fixture.TestFixtureTests.{test}(Fixture.OrderService,Fixture.TestDatabase)";
            Assert.Single(log, $"test database {name} started for {uid}");
            Assert.Single(log, $"test database {name} disposed");
            LifecycleLog.AssertInOrder(log, $"test database {name} started for {uid}", $"container built: {uid}", $"container disposed: {uid}", $"test database {name} disposed");
        }
    }

    [Fact]
    public void A_retried_test_gets_a_new_test_fixture_on_each_attempt_and_the_assembly_fixture_once()
    {
        var run = Run.Value;
        var prefix = "Gets_a_new_test_fixture_on_each_attempt attempt ";
        var attempts = run.Log.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToList();

        Assert.Equal(2, attempts.Count);
        var first = attempts[0][(attempts[0].IndexOf(" used ", StringComparison.Ordinal) + 6)..];
        var second = attempts[1][(attempts[1].IndexOf(" used ", StringComparison.Ordinal) + 6)..];
        Assert.NotEqual(first, second);
        LifecycleLog.AssertInOrder(run.Log, $"test database {first} disposed", prefix + "2 used " + second, $"test database {second} disposed");
        Assert.Single(run.Log, "assembly server started");
        AssertPassed(run, "Gets_a_new_test_fixture_on_each_attempt");
    }

    [Fact]
    public void A_fixture_that_fails_to_start_fails_each_test_that_needs_it_and_does_not_start_again()
    {
        var run = Run.Value;

        Assert.Single(run.Log, "broken server start");
        foreach (var test in new[] { "Fails_when_its_fixture_fails", "Fails_with_the_kept_failure" })
        {
            var result = run.Results[test];
            Assert.Equal("Failed", result.Outcome);
            Assert.Contains("The assembly scope VerificationGlue.Tests.Fixture could not start its BrokenServer: The server failed to start.", result.Message);
            Assert.DoesNotContain(test + " ran", run.Log);
        }
    }

    [Fact]
    public void A_fixture_that_skips_skips_each_test_that_needs_it()
    {
        var run = Run.Value;
        var result = run.Results["Is_skipped_when_its_fixture_skips"];

        Assert.Equal("NotExecuted", result.Outcome);
        Assert.Equal("The server is not installed.", result.Message);
        Assert.DoesNotContain("Is_skipped_when_its_fixture_skips ran", run.Log);
    }

    [Fact]
    public void A_scope_holds_one_value_per_type_and_key_and_the_narrowest_value_wins()
    {
        var run = Run.Value;

        AssertPassed(run, "A_test_scope_reads_the_class_value_and_its_own_wins", "Settings_are_closed_once_the_test_runs");
        Assert.Contains("second SetValue: The class scope Fixture.ScopeValueTests already holds a value of Color.", run.Log);
        var missing = run.Results["GetValue_names_the_type_it_did_not_find"];
        Assert.Equal("Failed", missing.Outcome);
        Assert.Contains("and the scopes around it hold no value of Uri.", missing.Message);
    }

    private static string DatabaseOf(string[] log, string test)
    {
        var prefix = test + " used ";
        return Assert.Single(log, line => line.StartsWith(prefix, StringComparison.Ordinal))[prefix.Length..];
    }

    private static void AssertPassed(TrxRun run, params string[] tests)
    {
        foreach (var test in tests)
        {
            var result = run.Results[test];
            Assert.True(result.Outcome == "Passed", $"{test}: {result.Outcome}\n{result.Message}\n{string.Join('\n', run.Log)}");
        }
    }
}
