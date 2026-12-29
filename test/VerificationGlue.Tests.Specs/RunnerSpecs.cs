namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The fixture's tests, run the ways a user runs them: the executable, <c>dotnet test</c> and
/// <c>dotnet run</c>, with <c>--filter-uid</c> and <c>--report-trx</c>.
/// </summary>
public class RunnerSpecs
{
    internal static readonly string[] Passing =
    [
        .. SkipWhenSpecs.Passing,
        .. UnusedSetupSpecs.Passing,
        .. FixtureSpecs.Passing,
        .. PoolSpecs.Passing,
        .. ValuesSpecs.Passing,
        .. ClassRowSpecs.Passing,
        .. InheritedSpecs.Passing,
        .. GenericSpecs.Passing,
        .. PartitionSpecs.Passing,
        "A_creates_an_instance",
        "B_sees_the_first_instance_disposed",
        "Gets_the_cancellation_token",
        "Passes",
        "Passes_async",
        "Sees_its_attributes",
        "Static_test",
        "Uses_a_mock",
        "Class_provider_supplies_the_parameter",
        "Constructor_gets_the_mock_and_the_service",
        "Is_cancelled_while_its_container_is_created",
        "Is_created_by_the_container",
        "Listener_override_reaches_the_service",
        "Mock_reaches_the_assembly_scoped_service",
        "Mock_reaches_the_class_scoped_service",
        "Mock_reaches_the_test_scoped_service",
        "Narrowest_provider_wins",
        "Next_test_shares_the_class_database",
        "Other_class_shares_the_assembly_database",
        "Passes_before_its_class_container_fails_to_dispose",
        "Passes_on_the_second_attempt",
        "Service_without_a_mock_gets_the_registered_clock",
        "Starts_with_no_failed_checks",
        "Writes_its_output_in_order",
        "Runs_inside_an_attribute_that_is_middleware",
        "Runs_after_its_async_setup",
        "Uses_the_accessible_constructor_with_the_most_parameters",
        "Waits_for_the_run_to_be_cancelled",
        "Override_is_left_to_its_owner",
        "Totals(qty: 2, price: 10)",
        "Totals(qty: 3, price: 5)",
        "WRAPS gift",
        "a small order",
        "Prices(quantity: 5, price: 10)",
        "ships to Europe",
        "Ships(region: \"us\")",
        "Ships(qty: 1, item: \"pen\")",
        "Ships(qty: 2, item: \"ink\")",
        "Ships(qty: 3, item: \"pad\")",
        "Bills(customer: Customer { Name = ann, Total = 5 })",
        "Bills(customer: Customer { Name = bob, Total = 7 })",
        "Bills(customer: Customer { Name = cy, Total = 9 })",
        "Pays(payment: Payment { Method = card, Amount = 10 })",
        "Pays(payment: Payment { Method = cash, Amount = 20 })",
        "Stocks(qty: 11, item: \"cup\")",
        "Stocks(qty: 12, item: \"jug\")",
        "Packs(label: \"gift\")",
        "Packs(label: \"box\")",
        "Database_first",
        "Database_second",
        "Database_third",
        "Database_fourth",
        "Report_first",
        "Report_second",
        "Maintenance_first",
        "Maintenance_second",
        "Maintenance_third",
        "Lockdown_first",
        "Lockdown_second",
        "Benchmark_runs_alone",
        "Allocation_first",
        "Allocation_second",
        "Runs_in_the_default_group",
        "Not_in_parallel_first",
        "Not_in_parallel_second",
        "Uses_the_database_first",
        "Uses_the_database_second",
        "Meets_a_test_without_the_key",
        "Meets_a_test_with_the_key",
        "Refunds_through_the_sandbox",
        "Charges_through_the_sandbox",
        "Meets_its_partner_first",
        "Meets_its_partner_second",
        "Formats_in_french",
        "Formats_in_the_process_culture",
        "Checkout_adds_tax",
        "Checkout_charges_the_card",
        "Refund_reverses_the_charge",
        "Runs_when_the_condition_is_false",
        "Runs_unless_the_condition_is_false",
        "Skips_one_literal_row(qty: 1)",
        "Skips_one_literal_row(qty: 3)",
        "Skips_one_source_row(region: \"us\")",
        "Skips_one_source_row(region: \"ap\")",
        "Writes_to_the_console_first",
        "Writes_to_the_console_second",
        "Writes_from_a_flow_without_the_test",
        "Attaches_a_file",
        "Adds_a_file_after_it_ended",
    ];

    internal static readonly string[] Skipped =
    [
        .. SkipWhenSpecs.Skipped,
        .. FixtureSpecs.Skipped,
        "Skips_when_the_condition_is_true",
        "Skips_unless_the_condition_is_true",
        "Skips_the_test",
        "Tells_the_disposing_listener_that_a_skipped_test_did_not_fail",
        "Keeps_its_output_and_timing_when_skipped",
        "Skips_one_literal_row(qty: 2)",
        "Skips_one_source_row(region: \"eu\")",
        .. RowMetadataSpecs.SkippedRows,
        "Skips_from_the_constructor",
        "Skips_from_its_async_setup",
        "Skips_from_middleware",
        "Skips_from_a_parameter_provider",
        "Skips_while_its_container_is_built",
        "Class_container_skips_first",
        "Class_container_skips_second",
    ];

    /// <summary>The node the runner publishes when the class container of FailingClassDisposalTests fails to dispose.</summary>
    internal const string ScopeNode = "Disposing the class scope Fixture.FailingClassDisposalTests";

    internal static readonly string[] Failing =
    [
        "Fails_a_check",
        "Has_an_attribute_that_throws",
        "Needs_a_service",
        "Throws",
        "Broken_class_first",
        "Broken_class_second",
        "Fails_before_the_test_runs",
        "Keeps_every_failure",
        "Fails_in_its_async_setup",
        "Reports_every_failed_check",
        "Throws_after_a_failure_in_its_own_scope",
        "Tells_the_disposing_listener_that_a_check_failed",
        "Provider_throws_while_resolving",
        "Container_throws_while_resolving",
        "Class_provider_throws_for_a_constructor_parameter",
        "Check_failed_before_the_skip",
        "Middleware_throws_after_the_skip",
        "Middleware_replaces_the_skip",
        "Container_fails_to_dispose_after_the_skip",
        "Scope_fails_to_dispose_after_the_skip",
        "Instance_fails_to_dispose_after_the_skip",
        .. SkipWhenSpecs.Failing,
        .. UnusedSetupSpecs.Failing,
        .. FixtureSpecs.Failing,
        "Adds_a_file_that_does_not_exist",
    ];

    /// <summary>The fixture's explicit tests. Discovery lists them, and a run with no filter leaves them out.</summary>
    internal static readonly string[] Explicit =
    [
        "Seeds_the_database",
        "Rebuilds_the_index",
        "Is_cancelled_at_its_limit",
        "Blocks_past_its_limit",
        "Never_stops",
        "Finishes_within_its_limit",
        "Runs_after_the_others_time_out",
        "Uses_the_class_limit",
        "Turns_off_the_class_limit",
        "Fails_at_its_limit_and_cleans_up",
        "Hangs_in_its_cleanup",
        "Times_out_in_its_setup",
        "Fails_once_then_passes",
        "Fails_each_attempt",
        "Fails_fluent_checks_on_each_attempt",
        "Skips_after_a_failed_attempt",
        "Passes_each_repeat",
        "Fails_on_the_second_repeat",
        "Times_out_once_then_passes",
        "Blocks_past_its_limit_once",
        "Uses_the_class_setting",
        "Repeats_in_place_of_the_class_setting",
        "Turns_off_the_class_setting",
        .. SnapshotSpecs.Explicit,
        .. RecordSpecs.Explicit,
        .. FailureFileSpecs.Explicit,
        .. OwnProcessSpecs.Explicit,
        .. RunParameterSpecs.Explicit,
        .. SeedSpecs.Explicit,
        .. GeneratedRecordSpecs.Explicit,
        .. CaptureValueSpecs.Explicit,
        .. NoCheckSpecs.Explicit,
        .. SoftChecksSpecs.Explicit,
        .. QuarantineSpecs.Explicit,
        .. OutputDirectorySpecs.Explicit,
        .. AllocationTestSpecs.Explicit,
        .. AllocationPolicySpecs.Explicit,
        .. AllocationModeSpecs.Explicit,
    ];

    [Fact]
    public void Discovers_every_test()
    {
        var result = Fixture.Run("--list-tests");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains($"found {Passing.Length + Failing.Length + Skipped.Length + Explicit.Length} test(s)", result.Output);
        Assert.All(Passing.Concat(Failing).Concat(Skipped).Concat(Explicit), name => Assert.Contains("  " + TrxReport.Name(name) + "\n", result.Output.Replace("\r\n", "\n")));
    }

    [Fact]
    public void Runs_only_the_tests_the_uid_filter_selects()
    {
        var result = Fixture.Run("--filter-uid", "Fixture.PassingTests.Passes()", "--filter-uid", "Fixture.PassingTests.Gets_the_cancellation_token(System.Threading.CancellationToken)");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 2", result.Output);
        Assert.Contains("succeeded: 2", result.Output);
    }

    [Fact]
    public void Reports_each_outcome_in_the_trx_file()
    {
        var results = Trx();

        Assert.Equal(Passing.Concat(Failing).Concat(Skipped).Append(ScopeNode).Order(), results.Keys.Order());
        Assert.All(Passing, name => Assert.Equal("Passed", results[name].Outcome));
        Assert.All(Failing, name => Assert.Equal("Failed", results[name].Outcome));
        Assert.All(Skipped, name => Assert.Equal("NotExecuted", results[name].Outcome));
        Assert.Equal("Fixture.PassingTests", results["Passes"].ClassName);
        Assert.Contains("Test parameter 'clock' of type Fixture.IClock has no value.", results["Needs_a_service"].Message);
        Assert.Contains("The attribute constructor failed.", results["Has_an_attribute_that_throws"].Message);
    }

    [Fact]
    public void Calls_the_test_method_and_reports_its_check()
    {
        var results = Trx();

        var failed = results["Fails_a_check"];
        Assert.Contains("\n  check     Total(quantity).Should().Be(5)\n  at        test/VerificationGlue.Tests.Fixture/", failed.Message);
        Assert.Contains("\n  actual    Total(quantity) = 3\n", failed.Message);
    }

    [Fact]
    public void Exits_with_2_when_a_test_fails()
    {
        var result = Fixture.Run("--filter-uid", "Fixture.FailingTests.Throws()");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("The test threw.", result.Output);
    }

    [Fact]
    public void Dotnet_test_runs_the_tests_the_uid_filter_selects()
    {
        var result = Fixture.Dotnet(
            Fixture.RepositoryRoot,
            "test", "--project", Fixture.ProjectPath, "-c", Fixture.Configuration, "--no-build",
            "--filter-uid", "Fixture.PassingTests.Passes_async()");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 1", result.Output);
        Assert.Contains("succeeded: 1", result.Output);
    }

    [Fact]
    public void Dotnet_run_runs_the_tests_the_uid_filter_selects()
    {
        var result = Fixture.Dotnet(
            Fixture.RepositoryRoot,
            "run", "--project", Fixture.ProjectPath, "-c", Fixture.Configuration, "--no-build", "--",
            "--filter-uid", "Fixture.PassingTests.Static_test()");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 1", result.Output);
        Assert.Contains("succeeded: 1", result.Output);
    }

    [Fact]
    public void Dotnet_test_without_the_runner_setting_reports_VGT1001()
    {
        var directory = Directory.CreateTempSubdirectory("vgt1001-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "global.json"), SdkOnlyGlobalJson());

            var result = Fixture.Dotnet(directory.FullName, "test", Fixture.ProjectPath, "-c", Fixture.Configuration, "--no-build", "--no-restore");

            Assert.NotEqual(0, result.ExitCode);
            Assert.Contains("error VGT1001", result.Output);
            Assert.Contains("\"test\": { \"runner\": \"Microsoft.Testing.Platform\" }", result.Output);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static string SdkOnlyGlobalJson()
    {
        var json = File.ReadAllText(Path.Combine(Fixture.RepositoryRoot, "global.json"));
        var sdk = System.Text.Json.Nodes.JsonNode.Parse(json)!["sdk"]!.ToJsonString();
        return "{ \"sdk\": " + sdk + " }";
    }

    private static Dictionary<string, TrxResult> Trx() => TrxReport.Run();
}
