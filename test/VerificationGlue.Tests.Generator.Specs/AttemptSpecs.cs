using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[Retry]</c> and <c>[Repeat]</c>: the generator writes the narrowest attempt setting into each test's
/// descriptor, the runner runs each attempt through its own test scope, and a setting that is not valid is VGT0015.
/// </summary>
public class AttemptSpecs
{
    private const string Source = """
        using System.Threading;
        using VerificationGlue.Tests;

        [assembly: Retry(1)]

        namespace Shop;

        public partial class OrderTests
        {
            private static int s_totals;

            [VerifyTest]
            public void Totals(TestContext context)
            {
                context.Output.WriteLine($"attempt {context.Attempt} of {context.MaxAttempts}");
                if (Interlocked.Increment(ref s_totals) == 1)
                {
                    throw new System.InvalidOperationException("The first attempt failed.");
                }
            }

            [VerifyTest]
            [Retry(3, Delay = 10)]
            public void Ships() { }

            [VerifyTest]
            [Retry(0)]
            public void Cancels() { }
        }

        [Repeat(3)]
        public partial class StockTests
        {
            [VerifyTest]
            public void Counts(TestContext context) => context.Output.WriteLine($"repeat {context.Attempt} of {context.MaxAttempts}");

            [VerifyTest]
            [Retry(2)]
            public void Restocks() { }

            [VerifyTest]
            [Repeat(1)]
            public void Audits() { }
        }
        """;

    [VerifyTest]
    public void The_narrowest_attempt_setting_is_written_into_each_test()
    {
        var tests = Registrations.Attempts(Source).OrderBy(test => test.Uid, StringComparer.Ordinal).ToArray();

        Assert.Equal(
            [
                ("Shop.OrderTests.Cancels()", 0, 0, 0),
                ("Shop.OrderTests.Ships()", 3, 10, 0),
                ("Shop.OrderTests.Totals(VerificationGlue.Tests.TestContext)", 1, 0, 0),
                ("Shop.StockTests.Audits()", 0, 0, 0),
                ("Shop.StockTests.Counts(VerificationGlue.Tests.TestContext)", 0, 0, 3),
                ("Shop.StockTests.Restocks()", 2, 0, 0),
            ],
            tests);
    }

    [VerifyTest]
    public async Task A_retry_on_the_assembly_runs_a_failed_test_again_and_it_passes()
    {
        var tests = Registrations.LoadOutcomes([("/repo/Tests/OrderTests.cs", Source)], [], [], new TestGenerator());

        var (failures, output) = await tests["Shop.OrderTests.Totals(VerificationGlue.Tests.TestContext)"]();

        Assert.Empty(failures);
        Assert.Equal(
            "Passed on attempt 2 of 2.\n\nAttempt 1 failed:\nInvalidOperationException: The first attempt failed.\n\n" +
            "Output of attempt 1:\nattempt 1 of 2\n\nOutput of attempt 2:\nattempt 2 of 2\n",
            output);
    }

    [VerifyTest]
    public async Task A_repeat_on_a_class_runs_each_test_of_the_class_that_many_times()
    {
        var tests = Registrations.LoadOutcomes([("/repo/Tests/OrderTests.cs", Source)], [], [], new TestGenerator());

        var (failures, output) = await tests["Shop.StockTests.Counts(VerificationGlue.Tests.TestContext)"]();

        Assert.Empty(failures);
        Assert.Equal(
            "Passed each of 3 attempts.\n\nOutput of attempt 1:\nrepeat 1 of 3\n\nOutput of attempt 2:\nrepeat 2 of 3\n\nOutput of attempt 3:\nrepeat 3 of 3\n",
            output);
    }

    [VerifyTest]
    public async Task A_method_setting_beats_the_class_and_assembly_settings_and_reports_nothing(CancellationToken cancellationToken)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", Source)]);

        var diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "VGT0015");
    }

    [VerifyTest]
    public async Task A_setting_that_is_not_valid_reports_VGT0015_at_the_attribute(CancellationToken cancellationToken)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", """
            using VerificationGlue.Tests;

            [assembly: Repeat(0)]

            namespace Shop;

            [Retry(-1)]
            public partial class OrderTests
            {
                [VerifyTest]
                [Retry(1, Delay = -5)]
                public void A() { }

                [VerifyTest]
                [Retry(1)]
                [Repeat(3)]
                public void B() { }
            }
            """)]);
        var diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);

        Assert.All(diagnostics, diagnostic => Assert.Equal(("VGT0015", DiagnosticSeverity.Error), (diagnostic.Id, diagnostic.Severity)));
        Assert.Equal(
            [
                "Shop.OrderTests.B has both [Retry] and [Repeat]. Keep one of them, because the runner reads one attempt setting for each method, class and assembly.",
                "The Delay of the [Retry] on Shop.OrderTests.A is -5 ms. A delay is 0 or more milliseconds.",
                $"The [Repeat] on the assembly {compilation.AssemblyName} is 0. A repeat count is 1 or more.",
                "The [Retry] on Shop.OrderTests is -1. A retry count is 0 or more.",
            ],
            diagnostics.Select(diagnostic => diagnostic.GetMessage()).Order(StringComparer.Ordinal).ToArray());
        var both = diagnostics.Single(diagnostic => diagnostic.GetMessage().Contains("both", StringComparison.Ordinal)).Location;
        Assert.Equal("Repeat(3)", both.SourceTree!.GetText().ToString(both.SourceSpan));
    }
}
