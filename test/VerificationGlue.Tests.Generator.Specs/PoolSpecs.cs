using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[Pool&lt;T&gt;]</c> and <c>[Lease&lt;T&gt;]</c> from docs/design/fixtures-and-leases.md. Each spec compiles
/// tests with a probe that checks their leases as discovery does and runs them through
/// <see cref="DefaultTestScheduler"/> and the runner. Each pooled instance logs its start, each use, each
/// reset and its disposal, and logs <c>overlap</c> when two tests use it at once and <c>dirty</c> when a
/// test finds it not reset.
/// </summary>
public class PoolSpecs
{
    private const string Usings = """
        using System.Collections.Concurrent;
        using System.IO;
        using VerificationGlue.Tests;

        """;

    private const string Common = """

        public static class Log
        {
            private static readonly ConcurrentQueue<string> s_lines = new();

            public static CancellationTokenSource Run { get; } = new();

            public static void Write(string line) => s_lines.Enqueue(line);

            public static string[] Lines() => s_lines.ToArray();
        }

        public abstract class Instance
        {
            private int _users;

            public string Name { get; init; } = "";

            public bool Dirty { get; set; }

            public bool FailReset { get; set; }

            public async Task UseAsync(string test)
            {
                if (Interlocked.Increment(ref _users) != 1) Log.Write("overlap " + Name);
                if (Dirty) Log.Write("dirty " + Name + " in " + test);
                Dirty = true;
                Log.Write(test + " used " + Name);
                await Task.Delay(10);
                Interlocked.Decrement(ref _users);
            }

            public ValueTask ResetAsync(PoolResetContext context)
            {
                Log.Write("reset " + Name + (context.TestFailed ? " after a failure" : ""));
                if (FailReset) throw new InvalidOperationException("The reset of " + Name + " failed.");
                if (context.TestFailed) context.Replace();
                Dirty = false;
                return default;
            }

            public void Configure(TestScope scope) => scope.AddSetting(GetType().Name, Name);

            public ValueTask DisposeAsync()
            {
                Log.Write("dispose " + Name);
                return default;
            }
        }

        public sealed class Red : Instance, IPooledFixture<Red>
        {
            private static int s_started;

            public static ValueTask<Red> StartAsync(TestFixtureContext context)
            {
                var red = new Red { Name = "Red" + context.Slot + "#" + Interlocked.Increment(ref s_started) };
                Log.Write("start " + red.Name);
                return new(red);
            }
        }

        public sealed class Blue : Instance, IPooledFixture<Blue>
        {
            private static int s_started;

            public static ValueTask<Blue> StartAsync(TestFixtureContext context)
            {
                var blue = new Blue { Name = "Blue" + context.Slot + "#" + Interlocked.Increment(ref s_started) };
                Log.Write("start " + blue.Name);
                return new(blue);
            }
        }

        public static class Probe
        {
            public static Task<string[]> RunAsync() => RunAsync(false);

            public static async Task<string[]> RunAsync(bool ignoreLeases)
            {
                var tests = TestLeases.Check(TestRegistry.Tests.OrderBy(test => test.Uid, StringComparer.Ordinal).ToArray(), TestRegistry.CreateAssemblyAttributes);
                var runner = new TestRunner(tests, Path.GetTempPath(), new LeftRunningTasks(), Log.Run.Token);
                var scheduled = ScheduledTest.From(tests, 0, TestLeases.Sizes(TestRegistry.CreateAssemblyAttributes()));

                async ValueTask RunOne(ScheduledTest test)
                {
                    var outcome = await runner.RunAsync(test.Test);
                    Log.Write(test.Test.MethodName + (
                        outcome.Failures.Count > 0 ? " failed: " + string.Join(" | ", outcome.Failures.Select(failure => failure.Message))
                        : outcome.SkipReason is { } reason ? " skipped: " + reason
                        : " passed"));
                    await runner.CompleteAsync(test.Test);
                }

                var run = ignoreLeases
                    ? Task.WhenAll(scheduled.Select(test => RunOne(test).AsTask()))
                    : new DefaultTestScheduler().RunAsync(scheduled, RunOne, Log.Run.Token).AsTask();
                if (await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(60))) != run)
                {
                    Log.Write("deadlock");
                    return Log.Lines();
                }

                await run;
                foreach (var failure in await runner.DisposeAsync())
                {
                    Log.Write("scope failed: " + string.Join(" | ", failure.Failures.Select(exception => exception.Message)));
                }

                return Log.Lines();
            }
        }

        """;

    [VerifyTest]
    public async Task Tests_that_lease_from_two_pools_never_deadlock_and_never_share_an_instance()
    {
        var log = await RunAsync($$"""
            [assembly: Pool<Red>(Size = 1)]
            [assembly: Pool<Blue>(Size = 1)]

            public partial class BothTests
            {
                {{Tests(6, i => $"public async Task Both{i}(Red red, Blue blue) {{ await red.UseAsync(\"Both{i}\"); await blue.UseAsync(\"Both{i}\"); }}")}}
            }

            public partial class OtherOrderTests
            {
                {{Tests(6, i => $"public async Task Other{i}(Blue blue, Red red) {{ await blue.UseAsync(\"Other{i}\"); await red.UseAsync(\"Other{i}\"); }}")}}
            }

            public partial class RedTests
            {
                {{Tests(6, i => $"public Task Red{i}(Red red) => red.UseAsync(\"Red{i}\");")}}
            }

            public partial class BlueTests
            {
                {{Tests(6, i => $"public Task Blue{i}(Blue blue) => blue.UseAsync(\"Blue{i}\");")}}
            }
            """);

        AssertClean(log, 24);
        Assert.Equal(["start Blue0#1", "start Red0#1"], log.Where(line => line.StartsWith("start ", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(18, log.Count(line => line == "reset Red0#1"));
        Assert.Equal(18, log.Count(line => line == "reset Blue0#1"));
    }

    [VerifyTest]
    public async Task Tests_that_lease_from_a_pool_and_hold_a_resource_key_never_deadlock()
    {
        var log = await RunAsync($$"""
            [assembly: Pool<Red>(Size = 2)]

            public static class Database
            {
                private static int s_users;

                public static async Task UseAsync(string test)
                {
                    if (Interlocked.Increment(ref s_users) != 1) Log.Write("overlap database");
                    await Task.Delay(10);
                    Interlocked.Decrement(ref s_users);
                }
            }

            public partial class KeyTests
            {
                {{Tests(4, i => $"[Resource(\"database\")] public async Task Key{i}(Red red) {{ await Database.UseAsync(\"Key{i}\"); await red.UseAsync(\"Key{i}\"); }}")}}
                {{Tests(4, i => $"[Resource(\"database\")] public Task Only{i}() => Database.UseAsync(\"Only{i}\");")}}
                {{Tests(4, i => $"[Lease<Red>(Count = 2)] public async Task Pair{i}(IReadOnlyList<Red> reds) {{ if (reds.Count != 2 || reds[0] == reds[1]) throw new InvalidOperationException(\"Not two instances.\"); foreach (var red in reds) await red.UseAsync(\"Pair{i}\"); }}")}}
                {{Tests(4, i => $"[Lease<Red>(Count = 2)][Resource(\"database\")] public async Task Both{i}(IReadOnlyList<Red> reds) {{ await Database.UseAsync(\"Both{i}\"); foreach (var red in reds) await red.UseAsync(\"Both{i}\"); }}")}}
            }
            """);

        AssertClean(log, 16);
        Assert.InRange(log.Count(line => line.StartsWith("start Red", StringComparison.Ordinal)), 1, 2);
    }

    [VerifyTest]
    public async Task Each_instance_is_reset_after_each_lease_and_disposed_once_after_the_last_test()
    {
        var log = await RunAsync($$"""
            [assembly: Pool<Red>(Size = 2)]

            public partial class ResetTests
            {
                {{Tests(6, i => $"public Task Uses{i}(Red red) => red.UseAsync(\"Uses{i}\");")}}

                [VerifyTest]
                public async Task Configures_the_test_scope(Red red, TestContext context)
                {
                    await red.UseAsync("Configures_the_test_scope");
                    if (!context.Scope.Settings.Contains(new KeyValuePair<string, string?>("Red", red.Name)) || context.Scope.GetValue<Red>() != red)
                    {
                        throw new InvalidOperationException("The instance did not configure the test scope.");
                    }
                }
            }
            """);

        AssertClean(log, 7);
        var started = log.Where(line => line.StartsWith("start ", StringComparison.Ordinal)).Select(line => line["start ".Length..]).ToArray();
        Assert.InRange(started.Length, 1, 2);
        Assert.Equal(7, log.Count(line => line.StartsWith("reset ", StringComparison.Ordinal)));
        Assert.Equal(started.Order(StringComparer.Ordinal), log.Where(line => line.StartsWith("dispose ", StringComparison.Ordinal)).Select(line => line["dispose ".Length..]).Order(StringComparer.Ordinal));
        var lastTest = Array.FindLastIndex(log, line => line.EndsWith(" passed", StringComparison.Ordinal));
        var firstDispose = Array.FindIndex(log, line => line.StartsWith("dispose ", StringComparison.Ordinal));
        Assert.True(firstDispose > lastTest, string.Join('\n', log));
    }

    [VerifyTest]
    public async Task A_failed_test_replaces_its_instance_and_each_attempt_of_a_retry_leases_again()
    {
        var log = await RunAsync("""
            [assembly: Pool<Red>(Size = 1)]

            public partial class RetryTests
            {
                [VerifyTest]
                [Retry(1)]
                public async Task Fails_once(Red red, TestContext context)
                {
                    await red.UseAsync("Fails_once");
                    if (context.Attempt == 1) throw new InvalidOperationException("The first attempt failed.");
                }
            }
            """);

        Assert.Equal(
            [
                "start Red0#1", "Fails_once used Red0#1", "reset Red0#1 after a failure", "dispose Red0#1",
                "start Red0#2", "Fails_once used Red0#2", "reset Red0#2", "Fails_once passed", "dispose Red0#2",
            ],
            log);
    }

    [VerifyTest]
    public async Task A_failed_reset_fails_the_test_after_its_own_failure_and_replaces_the_instance()
    {
        var log = await RunAsync("""
            [assembly: Pool<Red>(Size = 1)]

            public partial class ResetFailureTests
            {
                [VerifyTest]
                public async Task A_fails_and_fails_its_reset(Red red)
                {
                    await red.UseAsync("A");
                    red.FailReset = true;
                    throw new InvalidOperationException("The test failed.");
                }

                [VerifyTest]
                public Task B_gets_a_new_instance(Red red) => red.UseAsync("B");
            }
            """);

        Assert.Equal(
            [
                "start Red0#1", "A used Red0#1", "reset Red0#1 after a failure", "dispose Red0#1",
                "A_fails_and_fails_its_reset failed: The test failed. | The reset of Red0#1 failed.",
                "start Red0#2", "B used Red0#2", "reset Red0#2", "B_gets_a_new_instance passed", "dispose Red0#2",
            ],
            log);
    }

    [VerifyTest]
    public async Task An_instance_that_fails_to_start_fails_each_test_that_leases_from_its_pool_and_starts_once()
    {
        var log = await RunAsync("""
            [assembly: Pool<Broken>(Size = 1)]

            public sealed class Broken : IPooledFixture<Broken>
            {
                public static ValueTask<Broken> StartAsync(TestFixtureContext context)
                {
                    Log.Write("start Broken");
                    throw new InvalidOperationException("The database did not start.");
                }

                public ValueTask ResetAsync(PoolResetContext context) => default;

                public ValueTask DisposeAsync() => default;
            }

            public partial class BrokenTests
            {
                [VerifyTest]
                public void A(Broken broken) => Log.Write("A ran");

                [VerifyTest]
                public void B(Broken broken) => Log.Write("B ran");
            }
            """);

        Assert.Equal(
            [
                "start Broken",
                "A failed: The [Pool<Broken>] could not start an instance: The database did not start.",
                "B failed: The [Pool<Broken>] could not start an instance: The database did not start.",
            ],
            log);
    }

    [VerifyTest]
    public async Task A_cancelled_run_returns_the_instance_without_a_reset_and_still_disposes_it()
    {
        var log = await RunAsync("""
            [assembly: Pool<Red>(Size = 1)]

            public partial class CancelTests
            {
                [VerifyTest]
                public async Task A_cancels_the_run(Red red)
                {
                    await red.UseAsync("A");
                    Log.Run.Cancel();
                }

                [VerifyTest]
                public Task B_does_not_start(Red red) => red.UseAsync("B");
            }
            """);

        Assert.DoesNotContain(log, line => line.StartsWith("reset ", StringComparison.Ordinal));
        Assert.DoesNotContain(log, line => line.StartsWith("B", StringComparison.Ordinal));
        Assert.Equal(["start Red0#1", "A used Red0#1"], log[..2]);
        Assert.Single(log, "dispose Red0#1");
        Assert.Equal("dispose Red0#1", log[^1]);
    }

    [VerifyTest]
    public async Task A_test_whose_code_is_left_running_past_its_time_limit_keeps_its_instance_out_of_the_pool()
    {
        var log = await RunAsync("""
            [assembly: Pool<Red>(Size = 1)]

            public static class Gate
            {
                public static TaskCompletionSource Open { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            public partial class TimeLimitTests
            {
                [VerifyTest]
                [TimeLimit(1_000)]
                public async Task A_ignores_its_time_limit(Red red)
                {
                    await red.UseAsync("A");
                    await Gate.Open.Task;
                }

                [VerifyTest]
                public async Task B_gets_a_new_instance(Red red)
                {
                    await red.UseAsync("B");
                    Gate.Open.SetResult();
                }
            }
            """);

        Assert.Contains("A used Red0#1", log);
        Assert.DoesNotContain(log, line => line.StartsWith("reset Red0#1", StringComparison.Ordinal));
        Assert.Contains("B used Red0#2", log);
        Assert.Contains("B_gets_a_new_instance passed", log);
        Assert.Single(log, "dispose Red0#1");
        Assert.Single(log, "dispose Red0#2");
        Assert.DoesNotContain(log, line => line.StartsWith("dirty ", StringComparison.Ordinal) || line.StartsWith("overlap ", StringComparison.Ordinal));
    }

    [VerifyTest]
    public async Task A_scheduler_that_ignores_leases_fails_the_tests_that_find_no_free_instance_instead_of_waiting()
    {
        var log = await RunAsync(
            """
            [assembly: Pool<Red>(Size = 1)]

            public partial class CrowdTests
            {
                [VerifyTest] public async Task A(Red red) { await red.UseAsync("A"); await Task.Delay(300); }
                [VerifyTest] public async Task B(Red red) { await red.UseAsync("B"); await Task.Delay(300); }
                [VerifyTest] public async Task C(Red red) { await red.UseAsync("C"); await Task.Delay(300); }
            }
            """,
            ignoreLeases: true);

        Assert.DoesNotContain("deadlock", log);
        Assert.DoesNotContain(log, line => line.StartsWith("overlap ", StringComparison.Ordinal));
        Assert.Contains(log, line => line.EndsWith(" passed", StringComparison.Ordinal));
        var failed = log.Where(line => line.Contains(" failed: ", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(failed);
        Assert.All(failed, line => Assert.EndsWith(
            " failed: The test scheduler started the test while 1 of the 1 instances of the [Pool<Red>] were leased, so the test could not take 1. " +
            "A custom ITestScheduler must start a test only when the instances of its ScheduledTest.Leases are free.",
            line));
        Assert.Single(log, "dispose Red0#1");
    }

    [VerifyTest]
    public async Task A_test_that_leases_more_than_its_pool_holds_or_names_no_pool_fails_before_the_scheduler_and_does_not_hold_it_up()
    {
        var log = await RunAsync("""
            [assembly: Pool<Red>(Size = 2)]

            public sealed class Green : Instance, IPooledFixture<Green>
            {
                public static ValueTask<Green> StartAsync(TestFixtureContext context) => new(new Green());
            }

            public partial class RejectedTests
            {
                [VerifyTest]
                [Lease<Red>(Count = 3)]
                public void Leases_three(IReadOnlyList<Red> reds) => Log.Write("Leases_three ran");

                [VerifyTest]
                [Lease<Green>]
                public void Leases_from_no_pool() => Log.Write("Leases_from_no_pool ran");

                [VerifyTest]
                public Task Fits(Red red) => red.UseAsync("Fits");
            }
            """);

        Assert.Contains(
            "Leases_three failed: VGT0018: The test leases 3 instances of Red, but its [Pool<Red>] holds 2, so the test could never start. Lower the lease's Count or raise the pool's Size.",
            log);
        Assert.Contains(
            "Leases_from_no_pool failed: VGT0017: The test leases Green, but the assembly declares no [assembly: Pool<Green>], so no instance can be leased. Add [assembly: Pool<Green>(Size = n)].",
            log);
        Assert.Contains("Fits passed", log);
        Assert.DoesNotContain(log, line => line.EndsWith(" ran", StringComparison.Ordinal) || line == "deadlock");
    }

    [VerifyTest]
    public void The_generator_writes_the_method_lease_over_the_class_lease_then_a_lease_for_each_pooled_parameter()
    {
        var assembly = Compile("""
            [assembly: Pool<Red>(Size = 2)]
            [assembly: Pool<Blue>(Size = 1)]
            [assembly: Pool<Green>(Size = 3)]

            public sealed class Green : Instance, IPooledFixture<Green>
            {
                public static ValueTask<Green> StartAsync(TestFixtureContext context) => new(new Green());
            }

            [Lease<Red>]
            [Lease<Blue>]
            public partial class LeaseTests
            {
                public LeaseTests(Green green) { }

                [VerifyTest]
                [Lease<Red>(Count = 2)]
                public void Method_lease(IReadOnlyList<Red> reds) { }

                [VerifyTest]
                public void Class_leases(Red red, Blue blue) { }
            }

            public partial class ParameterTests
            {
                [VerifyTest]
                public static void Parameter_lease(Blue blue) { }
            }
            """);

        var tests = ((System.Collections.IEnumerable)assembly.GetType("VerificationGlue.Tests.TestRegistry", throwOnError: true)!.GetProperty("Tests")!.GetValue(null)!)
            .Cast<object>()
            .ToDictionary(
                test => (string)test.GetType().GetProperty("MethodName")!.GetValue(test)!,
                test => string.Join(", ", ((System.Collections.IEnumerable)test.GetType().GetProperty("Leases")!.GetValue(test)!).Cast<object>()
                    .Select(lease => ((Type)lease.GetType().GetProperty("Type")!.GetValue(lease)!).Name + " " + lease.GetType().GetProperty("Count")!.GetValue(lease))));

        Assert.Equal("Red 2, Blue 1, Green 1", tests["Method_lease"]);
        Assert.Equal("Red 1, Blue 1, Green 1", tests["Class_leases"]);
        Assert.Equal("Blue 1", tests["Parameter_lease"]);
    }

    [VerifyTest]
    public async Task Leases_and_pools_that_no_pool_can_grant_report_VGT0017_and_VGT0018_at_build(CancellationToken cancellationToken)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using VerificationGlue.Tests;

            [assembly: Pool<Shop.Red>(Size = 2)]
            [assembly: Pool<Shop.Blue>(Size = 0)]
            [assembly: Pool<Shop.Red>(Size = 3)]

            namespace Shop;

            public sealed class Red : IPooledFixture<Red>
            {
                public static ValueTask<Red> StartAsync(TestFixtureContext context) => new(new Red());
                public ValueTask ResetAsync(PoolResetContext context) => default;
                public ValueTask DisposeAsync() => default;
            }

            public sealed class Blue : IPooledFixture<Blue>
            {
                public static ValueTask<Blue> StartAsync(TestFixtureContext context) => new(new Blue());
                public ValueTask ResetAsync(PoolResetContext context) => default;
                public ValueTask DisposeAsync() => default;
            }

            public sealed class Green : IPooledFixture<Green>
            {
                public static ValueTask<Green> StartAsync(TestFixtureContext context) => new(new Green());
                public ValueTask ResetAsync(PoolResetContext context) => default;
                public ValueTask DisposeAsync() => default;
            }

            [Lease<Green>]
            public partial class OrderTests
            {
                [VerifyTest]
                [Lease<Red>(Count = 3)]
                public void A(IReadOnlyList<Red> reds) { }

                [VerifyTest]
                [Lease<Red>(Count = 0)]
                public void B() { }

                [VerifyTest]
                [Lease<Red>(Count = 2)]
                public void C(IReadOnlyList<Red> reds, Blue blue) { }

                [VerifyTest]
                [Lease<Red>]
                [Lease<Red>(Count = 2)]
                public void D(Red red) { }
            }
            """)]);
        Assert.Empty(compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        var diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);

        Assert.All(diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity));
        Assert.Equal(
            [
                "VGT0017 The [Lease<Green>] on Shop.OrderTests names no pool, because the assembly declares no [assembly: Pool<Green>]. Add [assembly: Pool<Green>(Size = n)].",
                "VGT0018 Shop.OrderTests.D has more than one [Lease<Red>]. Keep one, with the Count of instances that each test holds.",
                "VGT0018 The [Lease<Red>] on Shop.OrderTests.A has Count = 3, but the [Pool<Red>] of the assembly holds 2, so the test could never start. Lower the Count or raise the pool's Size.",
                "VGT0018 The [Lease<Red>] on Shop.OrderTests.B has Count = 0. A lease takes at least 1 instance.",
                "VGT0018 The [Pool<Blue>] of the assembly has Size = 0. A pool holds at least 1 instance.",
                "VGT0018 The assembly declares more than one [Pool<Red>]. Declare one pool for each type.",
            ],
            diagnostics.Select(diagnostic => diagnostic.Id + " " + diagnostic.GetMessage()).Order(StringComparer.Ordinal).ToArray());
    }

    [VerifyTest]
    public async Task A_test_that_leases_from_a_type_with_two_pools_fails_before_the_scheduler()
    {
        var log = await RunAsync("""
            [assembly: Pool<Red>(Size = 1)]
            [assembly: Pool<Red>(Size = 2)]
            [assembly: Pool<Blue>(Size = 1)]

            public partial class TwoPoolTests
            {
                [VerifyTest]
                public void Leases_red(Red red) => Log.Write("Leases_red ran");

                [VerifyTest]
                public Task Leases_blue(Blue blue) => blue.UseAsync("Leases_blue");
            }
            """);

        Assert.Contains("Leases_red failed: VGT0018: The test leases Red, but the assembly declares [Pool<Red>] 2 times. Declare one pool for each type.", log);
        Assert.Contains("Leases_blue passed", log);
        Assert.DoesNotContain("Leases_red ran", log);
    }

    /// <summary>Asserts that <paramref name="count"/> tests passed, with no overlap, no dirty instance, no failure and no deadlock.</summary>
    private static void AssertClean(string[] log, int count)
    {
        var text = string.Join('\n', log);
        Assert.False(log.Any(line => line == "deadlock"), text);
        Assert.False(log.Any(line => line.StartsWith("overlap ", StringComparison.Ordinal) || line.StartsWith("dirty ", StringComparison.Ordinal)), text);
        Assert.False(log.Any(line => line.Contains(" failed: ", StringComparison.Ordinal)), text);
        Assert.Equal(count, log.Count(line => line.EndsWith(" passed", StringComparison.Ordinal)));
    }

    /// <summary><paramref name="count"/> <c>[VerifyTest]</c> methods, numbered from 1.</summary>
    private static string Tests(int count, Func<int, string> method) =>
        string.Join("\n    ", Enumerable.Range(1, count).Select(i => "[VerifyTest] " + method(i)));

    private static async Task<string[]> RunAsync(string source, bool ignoreLeases = false)
    {
        var probe = Compile(source).GetType("Probe", throwOnError: true)!;
        return await (Task<string[]>)probe.GetMethod("RunAsync", [typeof(bool)])!.Invoke(null, [ignoreLeases])!;
    }

    /// <summary><paramref name="source"/> with the shared types after it, because its assembly attributes must come first.</summary>
    private static System.Reflection.Assembly Compile(string source) => Registrations.Assembly(Usings + source + Common);
}
