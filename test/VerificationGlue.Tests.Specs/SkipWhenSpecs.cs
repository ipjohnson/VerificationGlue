namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[Skip]</c>, <c>[SkipWhen&lt;T&gt;]</c>, <c>[SkipWhen&lt;Not&lt;T&gt;&gt;]</c>, <c>[RunWhen&lt;T&gt;]</c>, the shipped conditions and the body forms
/// <c>Skip.When&lt;T&gt;</c> and <c>Skip.Unless&lt;T&gt;</c> in the fixture's SkipWhenTests.cs: the reason a skip shows,
/// the order conditions are asked in, and what the runner creates before it asks them.
/// </summary>
public class SkipWhenSpecs
{
    /// <summary>The shipped platform conditions, and whether each test skips on the platform that runs these specs.</summary>
    private static readonly (string Name, bool Skips, string Reason)[] Platform =
    [
        ("Skips_on_windows", OperatingSystem.IsWindows(), "Skipped on Windows."),
        ("Runs_only_on_windows", !OperatingSystem.IsWindows(), "Skipped because OnWindows is false."),
        ("Skips_on_linux", OperatingSystem.IsLinux(), "Skipped on Linux."),
        ("Runs_only_on_linux", !OperatingSystem.IsLinux(), "Skipped because OnLinux is false."),
        ("Skips_on_macos", OperatingSystem.IsMacOS(), "Skipped on macOS."),
        ("Runs_only_on_macos", !OperatingSystem.IsMacOS(), "Skipped because OnMacOS is false."),
        ("Runs_when_on_windows", !OperatingSystem.IsWindows(), "Runs only when OnWindows is true."),
        ("Runs_when_on_linux", !OperatingSystem.IsLinux(), "Runs only when OnLinux is true."),
        ("Runs_when_on_macos", !OperatingSystem.IsMacOS(), "Runs only when OnMacOS is true."),
    ];

    internal static readonly string[] Passing =
    [
        "Runs_when_a_negated_condition_is_true",
        "Runs_when_the_attribute_condition_is_false",
        "Runs_when_each_run_when_holds_and_no_skip_when_does",
        "Skips_when_the_variable_is_set",
        "Skips_when_the_variable_has_the_value",
        "Runs_past_skip_when_and_skip_unless_of_conditions_that_let_it_run",
        "Skip_when_of_a_condition_throws_outside_a_test",
        "Skips_under_native_aot",
        "Runs_when_the_service_condition_is_false",
        .. Platform.Where(test => !test.Skips).Select(test => test.Name),
    ];

    /// <summary>The tests that a condition that takes a service skips once their container is built.</summary>
    internal static readonly string[] SkippedByServices =
    [
        "Skips_with_a_service_in_the_constructor",
        "Skips_with_a_service_in_the_method",
        "Skips_with_an_async_service_condition",
        "Skips_when_a_negated_service_condition_is_false",
        "Skips_with_built_in_values_and_services",
        "Disposes_the_condition_after_asking_it",
        "Shared_condition_first",
        "Shared_condition_second",
    ];

    internal static readonly string[] Failing =
    [
        "Fails_when_the_condition_throws",
        "Fails_when_the_container_lacks_the_service",
        "Fails_when_the_condition_fails_to_dispose",
    ];

    /// <summary>The tests that a condition skips before the runner creates any scope.</summary>
    internal static readonly string[] SkippedBeforeAnyScope =
    [
        "Skips_with_the_attribute_reason",
        "Skips_with_the_condition_description",
        "Skips_with_a_sentence_that_names_the_condition",
        "Skips_when_a_negated_condition_is_false",
        "Skips_with_the_reason_of_a_negated_condition",
        "Skips_when_a_run_when_condition_is_false",
        "Skips_with_the_reason_of_a_run_when_condition",
        "Skips_with_the_skip_attribute",
        "Skips_with_a_derived_attribute",
        "Asks_the_cheapest_condition_first",
        "Skips_every_row(qty: 1)",
        "Skips_every_row(qty: 2)",
        "Skips_unless_the_variable_is_set",
        "Runs_only_under_native_aot",
        "Class_condition_skips_first",
        "Class_condition_skips_second",
        "Class_skip_attribute_skips",
        "Creates_no_scope_first",
        "Creates_no_scope_second",
        .. Platform.Where(test => test.Skips).Select(test => test.Name),
    ];

    internal static readonly string[] Skipped =
    [
        .. SkippedBeforeAnyScope,
        "Skips_with_an_async_condition",
        "Skips_with_skip_when_of_a_condition",
        "Skips_with_skip_unless_of_a_condition",
        "Skips_with_skip_when_async_of_a_condition",
        "Skips_with_skip_unless_async_of_a_condition",
        "Skips_in_its_body_unless_under_native_aot",
        "Builds_no_container",
        "Asks_the_service_condition_last",
        .. SkippedByServices,
    ];

    private static readonly Lazy<Dictionary<string, TrxResult>> Results = new(TrxReport.Run);

    [Theory]
    [InlineData("Skips_with_the_attribute_reason", "Attribute: the sandbox is offline.")]
    [InlineData("Skips_with_the_condition_description", "Described: the sandbox is down.")]
    [InlineData("Skips_with_a_sentence_that_names_the_condition", "Skipped because AlwaysSkips is true.")]
    [InlineData("Skips_with_an_async_condition", "Skips_with_an_async_condition is skipped because AsyncCondition is true.")]
    [InlineData("Skips_with_the_skip_attribute", "Skip: the feature is turned off.")]
    [InlineData("Skips_with_a_derived_attribute", "Derived: skipped by SkipAlwaysAttribute.")]
    public void An_attribute_skips_the_test_with_its_reason_its_description_or_a_sentence_that_names_the_condition(string name, string reason)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", $"name:Fixture.SkipWhenTests.{name}");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("skipped: 1", result.Output);
        Assert.Contains("  " + reason + "\n", result.Output.Replace("\r\n", "\n"));
        Assert.DoesNotContain($"{name} ran", log);
        Assert.Equal("NotExecuted", Results.Value[name].Outcome);
        Assert.Equal(reason, Results.Value[name].Message);
    }

    [Theory]
    [InlineData("Skips_when_a_negated_condition_is_false", "Skipped because NeverSkips is false.")]
    [InlineData("Skips_with_the_reason_of_a_negated_condition", "Negated: the service is missing.")]
    public void A_negated_condition_skips_when_it_answers_false_without_its_description(string name, string reason)
    {
        Assert.Equal("NotExecuted", Results.Value[name].Outcome);
        Assert.Equal(reason, Results.Value[name].Message);
    }

    [Theory]
    [InlineData("Skips_when_a_run_when_condition_is_false", "Runs only when NeverSkips is true.")]
    [InlineData("Skips_with_the_reason_of_a_run_when_condition", "RunWhen: the service is missing.")]
    public void RunWhen_skips_when_its_condition_answers_false_with_a_sentence_that_says_when_the_test_runs(string name, string reason)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", $"name:Fixture.SkipWhenTests.{name}");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("skipped: 1", result.Output);
        Assert.Contains("  " + reason + "\n", result.Output.Replace("\r\n", "\n"));
        Assert.DoesNotContain($"{name} ran", log);
        Assert.Equal("NotExecuted", Results.Value[name].Outcome);
        Assert.Equal(reason, Results.Value[name].Message);
    }

    [Theory]
    [InlineData("Runs_when_a_negated_condition_is_true")]
    [InlineData("Runs_when_the_attribute_condition_is_false")]
    [InlineData("Runs_when_each_run_when_holds_and_no_skip_when_does")]
    public void A_condition_that_does_not_skip_lets_the_test_run(string name)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", $"name:Fixture.SkipWhenTests.{name}");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("succeeded: 1", result.Output);
        Assert.Equal([$"{name} ran"], log);
    }

    [Theory]
    [InlineData("Class_condition_skips_first", "Class: asked before the method.")]
    [InlineData("Class_condition_skips_second", "Class: asked before the method.")]
    [InlineData("Class_skip_attribute_skips", "Class: skipped by [Skip].")]
    public void An_attribute_on_the_class_skips_each_test_and_is_asked_before_the_methods(string name, string reason)
    {
        Assert.Equal("NotExecuted", Results.Value[name].Outcome);
        Assert.Equal(reason, Results.Value[name].Message);
    }

    [Fact]
    public void An_attribute_on_the_method_skips_every_row()
    {
        Assert.All(["Skips_every_row(qty: 1)", "Skips_every_row(qty: 2)"], name =>
        {
            Assert.Equal("NotExecuted", Results.Value[name].Outcome);
            Assert.Equal("Rows: every row skips.", Results.Value[name].Message);
        });
    }

    [Fact]
    public void The_conditions_that_take_nothing_are_asked_first_and_the_first_that_skips_stops_the_rest()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.SkipWhenTests.Asks_the_cheapest_condition_first");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal("None: asked first.", Results.Value["Asks_the_cheapest_condition_first"].Message);
        Assert.Equal(["LoggedFalse asked"], log);
    }

    [Fact]
    public void A_condition_that_throws_fails_the_test_with_its_exception()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.SkipWhenTests.Fails_when_the_condition_throws");

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(log);
        Assert.Equal("Failed", Results.Value["Fails_when_the_condition_throws"].Outcome);
        Assert.Equal("The condition failed.", Results.Value["Fails_when_the_condition_throws"].Thrown);
    }

    [Fact]
    public void A_condition_that_takes_nothing_creates_no_scope_no_class_container_and_no_test_class()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_LOG_ASSEMBLY_SCOPE"] = "1" },
            "--vg-filter", "name:Fixture.NothingConditionTests.*");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("skipped: 2", result.Output);
        Assert.Empty(log);
        Assert.All(["Creates_no_scope_first", "Creates_no_scope_second"], name => Assert.Equal("Nothing: no scope is created.", Results.Value[name].Message));
    }

    [Fact]
    public void A_condition_that_takes_the_test_context_is_asked_in_the_test_scope_before_the_container_and_the_class()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.ContextConditionTests.*");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal(
            [
                "Class scope created: Fixture.ContextConditionTests",
                "ContextCondition asked for Builds_no_container",
                "Class scope disposing: Fixture.ContextConditionTests",
            ],
            log);
        Assert.Equal("Context: no container is built.", Results.Value["Builds_no_container"].Message);
    }

    [Fact]
    public void Each_shipped_platform_condition_skips_on_its_platform_and_its_negation_and_RunWhen_everywhere_else()
    {
        Assert.All(Platform, test =>
        {
            var result = Results.Value[test.Name];
            Assert.Equal(test.Skips ? "NotExecuted" : "Passed", result.Outcome);
            if (test.Skips)
            {
                Assert.Equal(test.Reason, result.Message);
            }
        });
    }

    [Fact]
    public void NativeAot_is_false_on_the_jit_in_an_attribute_and_in_a_body()
    {
        Assert.Equal("Passed", Results.Value["Skips_under_native_aot"].Outcome);
        Assert.Equal("Skipped because NativeAot is false.", Results.Value["Runs_only_under_native_aot"].Message);
        Assert.Equal("Skipped because NativeAot is false.", Results.Value["Skips_in_its_body_unless_under_native_aot"].Message);
    }

    [Fact]
    public void An_environment_variable_condition_without_a_value_skips_when_the_variable_is_set()
    {
        var unset = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.SkipWhenTests.Skips_*_the_variable_is_set");
        var set = Fixture.RunLogged(new Dictionary<string, string> { ["VG_FIXTURE_SKIP"] = "1" }, "--vg-filter", "name:Fixture.SkipWhenTests.Skips_*_the_variable_is_set");
        var empty = Fixture.RunLogged(new Dictionary<string, string> { ["VG_FIXTURE_SKIP"] = "" }, "--vg-filter", "name:Fixture.SkipWhenTests.Skips_when_the_variable_is_set");

        Assert.Equal(["Skips_when_the_variable_is_set ran"], unset.Log);
        Assert.Contains("  Skipped because FixtureSkipSet is false.\n", unset.Result.Output.Replace("\r\n", "\n"));
        Assert.Equal(["Skips_unless_the_variable_is_set ran"], set.Log);
        Assert.Contains("  Skipped because VG_FIXTURE_SKIP is set.\n", set.Result.Output.Replace("\r\n", "\n"));
        Assert.Equal(["Skips_when_the_variable_is_set ran"], empty.Log);
    }

    [Theory]
    [InlineData("fast", true)]
    [InlineData("slow", false)]
    [InlineData("FAST", false)]
    public void An_environment_variable_condition_with_a_value_skips_when_the_variable_equals_it(string value, bool skips)
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_MODE"] = value },
            "--vg-filter", "name:Fixture.SkipWhenTests.Skips_when_the_variable_has_the_value");

        Assert.True(result.ExitCode == 0, result.Output);
        if (skips)
        {
            Assert.Empty(log);
            Assert.Contains("  Skipped because VG_FIXTURE_MODE is 'fast'.\n", result.Output.Replace("\r\n", "\n"));
        }
        else
        {
            Assert.Equal(["Skips_when_the_variable_has_the_value ran"], log);
        }
    }

    [Theory]
    [InlineData("Skips_with_skip_when_of_a_condition", "Body: Skips_with_skip_when_of_a_condition needs the sandbox.")]
    [InlineData("Skips_with_skip_unless_of_a_condition", "Skipped because SandboxNeverOffline is false.")]
    [InlineData("Skips_with_skip_when_async_of_a_condition", "Body: the async condition skipped the test.")]
    [InlineData("Skips_with_skip_unless_async_of_a_condition", "Skipped because AsyncNever is false.")]
    public void A_body_form_skips_the_rest_of_the_test(string name, string reason)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", $"name:Fixture.SkipWhenTests.{name}");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Empty(log);
        Assert.Equal("NotExecuted", Results.Value[name].Outcome);
        Assert.Equal(reason, Results.Value[name].Message);
    }

    [Fact]
    public void Body_forms_whose_conditions_let_the_test_run_return_and_outside_a_test_they_throw()
    {
        Assert.Equal("Passed", Results.Value["Runs_past_skip_when_and_skip_unless_of_conditions_that_let_it_run"].Outcome);
        Assert.Equal("Passed", Results.Value["Skip_when_of_a_condition_throws_outside_a_test"].Outcome);
    }

    [Theory]
    [InlineData("Skips_with_a_service_in_the_constructor", "Constructor: the clock is SystemClock.")]
    [InlineData("Skips_with_a_service_in_the_method", "Method: the order service has a SystemClock.")]
    [InlineData("Skips_with_an_async_service_condition", "Async: Skips_with_an_async_service_condition has its container.")]
    [InlineData("Skips_when_a_negated_service_condition_is_false", "Skipped because ClockIsFixed is false.")]
    [InlineData("Skips_with_built_in_values_and_services", "Mixed: Skips_with_built_in_values_and_services took built-in values and services.")]
    public void A_condition_that_takes_a_service_is_asked_after_the_container_is_built_and_before_the_class_is_created(string name, string reason)
    {
        var uid = $"Fixture.ServiceConditionTests.{name}()";
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", $"name:Fixture.ServiceConditionTests.{name}");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("skipped: 1", result.Output);
        LifecycleLog.AssertInOrder(log, "Test scope created: " + uid, "container built: " + uid, "Test scope disposing: " + uid, "container disposed: " + uid);
        Assert.DoesNotContain("ServiceConditionTests created", log);
        Assert.DoesNotContain($"{name} ran", log);
        Assert.Equal("NotExecuted", Results.Value[name].Outcome);
        Assert.Equal(reason, Results.Value[name].Message);
    }

    [Fact]
    public void A_test_whose_only_use_of_the_container_is_its_condition_gets_its_container()
    {
        const string Uid = "Fixture.ServiceConditionTests.Skips_with_a_service_in_the_constructor()";
        var (_, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.ServiceConditionTests.Skips_with_a_service_in_the_constructor");

        LifecycleLog.AssertInOrder(log, "container built: " + Uid, "ClockInConstructor asked with SystemClock", "container disposed: " + Uid);
    }

    [Fact]
    public void A_condition_that_takes_a_service_and_answers_false_lets_the_test_run()
    {
        const string Uid = "Fixture.ServiceConditionTests.Runs_when_the_service_condition_is_false(Fixture.OrderService)";
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.ServiceConditionTests.Runs_when_the_service_condition_is_false");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("succeeded: 1", result.Output);
        LifecycleLog.AssertInOrder(
            log, "container built: " + Uid, "ServiceConditionTests created", "Runs_when_the_service_condition_is_false ran with SystemClock", "container disposed: " + Uid);
    }

    [Fact]
    public void The_cheaper_conditions_are_asked_first_and_a_skip_there_builds_no_container()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.ServiceConditionTests.Asks_the_service_condition_last");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal(
            [
                "Class scope created: Fixture.ServiceConditionTests",
                "ContextCondition asked for Asks_the_service_condition_last",
                "Class scope disposing: Fixture.ServiceConditionTests",
            ],
            log);
        Assert.Equal("Context: asked before the services.", Results.Value["Asks_the_service_condition_last"].Message);
    }

    [Fact]
    public void A_class_condition_under_a_class_container_resolves_from_each_test_child_container()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.ClassServiceConditionTests.*");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("skipped: 2", result.Output);
        Assert.Single(log, "container built: Fixture.ClassServiceConditionTests");
        Assert.Single(log, "database 1 created");
        Assert.All(["Shared_condition_first", "Shared_condition_second"], name =>
        {
            var uid = $"Fixture.ClassServiceConditionTests.{name}()";
            LifecycleLog.AssertInOrder(
                log,
                "container built: Fixture.ClassServiceConditionTests",
                "container built: " + uid,
                $"SharedDatabaseCondition asked for {name} with database 1",
                "container disposed: " + uid);
            Assert.DoesNotContain($"{name} ran", log);
            Assert.Equal("Class: the class container's database is up.", Results.Value[name].Message);
        });
        LifecycleLog.AssertInOrder(log, "database 1 disposed", "container disposed: Fixture.ClassServiceConditionTests");
    }

    [Fact]
    public void A_service_the_container_does_not_resolve_fails_the_test_with_the_condition_and_the_parameter()
    {
        const string Uid = "Fixture.ServiceConditionTests.Fails_when_the_container_lacks_the_service()";
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.ServiceConditionTests.Fails_when_the_container_lacks_the_service");

        Assert.Equal(2, result.ExitCode);
        Assert.DoesNotContain("ServiceConditionTests created", log);
        LifecycleLog.AssertInOrder(log, "container built: " + Uid, "container disposed: " + Uid);
        Assert.Equal("Failed", Results.Value["Fails_when_the_container_lacks_the_service"].Outcome);
        Assert.Equal(
            "The skip condition 'NeedsUnregisteredService' takes the parameter 'unregistered' of type Fixture.IUnregistered, and the test's container (FixtureContainer) does not resolve it.",
            Results.Value["Fails_when_the_container_lacks_the_service"].Thrown);
    }

    [Fact]
    public void The_runner_disposes_a_condition_it_created_after_asking_it_and_a_failure_there_fails_the_test()
    {
        const string Uid = "Fixture.ServiceConditionTests.Disposes_the_condition_after_asking_it()";
        const string FailingUid = "Fixture.ServiceConditionTests.Fails_when_the_condition_fails_to_dispose()";
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string>(),
            "--vg-filter", "name:Fixture.ServiceConditionTests.Disposes_the_condition_after_asking_it | name:Fixture.ServiceConditionTests.Fails_when_the_condition_fails_to_dispose");

        Assert.Equal(2, result.ExitCode);
        LifecycleLog.AssertInOrder(log, "container built: " + Uid, "DisposableServiceCondition asked", "DisposableServiceCondition disposed", "container disposed: " + Uid);
        LifecycleLog.AssertInOrder(log, "container built: " + FailingUid, "container disposed: " + FailingUid);
        Assert.Equal("Disposal: the condition is disposed after it is asked.", Results.Value["Disposes_the_condition_after_asking_it"].Message);
        Assert.Equal("Failed", Results.Value["Fails_when_the_condition_fails_to_dispose"].Outcome);
        Assert.Equal("The condition failed to dispose.", Results.Value["Fails_when_the_condition_fails_to_dispose"].Thrown);
    }

    [Fact]
    public void A_skipped_test_is_listed_and_the_filters_select_it()
    {
        const string Uid = "Fixture.SkipWhenTests.Skips_with_the_attribute_reason()";
        var listed = Fixture.Run("--list-tests");
        var byUid = Fixture.Run("--filter-uid", Uid);
        var byFilter = Fixture.Run("--filter", "Name=Skips_with_the_attribute_reason");
        var byVgFilter = Fixture.Run("--vg-filter", "name:Fixture.SkipWhenTests.Skips_with_the_attribute_reason");

        Assert.Contains("  Skips_with_the_attribute_reason\n", listed.Output.Replace("\r\n", "\n"));
        Assert.All([byUid, byFilter, byVgFilter], run =>
        {
            Assert.True(run.ExitCode == 0, run.Output);
            Assert.Contains("total: 1", run.Output);
            Assert.Contains("skipped: 1", run.Output);
        });
    }
}
