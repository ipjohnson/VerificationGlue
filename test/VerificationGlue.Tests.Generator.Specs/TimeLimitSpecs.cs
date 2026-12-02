using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[TimeLimit]</c>: the generator writes the narrowest limit and where it is into each test's descriptor,
/// the runner fails a test past it with a message that names both, and a negative limit is VGT0014.
/// </summary>
public class TimeLimitSpecs
{
    private const string Source = """
        using System.Threading;
        using System.Threading.Tasks;
        using VerificationGlue.Tests;

        [assembly: TimeLimit(30_000)]

        namespace Shop;

        public partial class OrderTests
        {
            [VerifyTest]
            [TimeLimit(100)]
            public Task Waits(CancellationToken token) => Task.Delay(Timeout.Infinite, token);

            [VerifyTest]
            public void Totals() { }
        }

        [TimeLimit(2_000)]
        public partial class StockTests
        {
            [VerifyTest]
            public void Counts() { }

            [VerifyTest]
            [TimeLimit(0)]
            public void Restocks() { }
        }
        """;

    [VerifyTest]
    public void The_narrowest_time_limit_and_where_it_is_are_written_into_each_test()
    {
        var tests = Registrations.TimeLimits(Source).OrderBy(test => test.Uid, StringComparer.Ordinal).ToArray();

        Assert.Equal(
            [
                ("Shop.OrderTests.Totals()", 30_000),
                ("Shop.OrderTests.Waits(System.Threading.CancellationToken)", 100),
                ("Shop.StockTests.Counts()", 2_000),
                ("Shop.StockTests.Restocks()", 0),
            ],
            tests.Select(test => (test.Uid, test.TimeLimit)).ToArray());
        Assert.StartsWith("the assembly ", tests[0].Source, StringComparison.Ordinal);
        Assert.Equal("Shop.OrderTests.Waits", tests[1].Source);
        Assert.Equal("Shop.StockTests", tests[2].Source);
        Assert.Equal("", tests[3].Source);
    }

    [VerifyTest]
    public async Task A_test_past_its_limit_fails_with_a_message_that_names_the_limit_and_its_source()
    {
        var tests = Registrations.Load(Source, rewrite: false, new TestGenerator());

        var failure = Assert.Single(await tests["Shop.OrderTests.Waits(System.Threading.CancellationToken)"]());
        Assert.Equal("TestTimeLimitException", failure.GetType().Name);
        Assert.Equal("The test ran past its time limit of 100 ms, set by [TimeLimit] on Shop.OrderTests.Waits.", failure.Message);
        Assert.Empty(await tests["Shop.OrderTests.Totals()"]());
    }

    [VerifyTest]
    public async Task A_negative_time_limit_reports_VGT0014_at_each_attribute(CancellationToken cancellationToken)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", """
            using VerificationGlue.Tests;

            [assembly: TimeLimit(-3)]

            namespace Shop;

            [TimeLimit(-2)]
            public partial class OrderTests
            {
                [VerifyTest]
                [TimeLimit(-1)]
                public void A() { }

                [VerifyTest]
                public void B() { }
            }
            """)]);
        var diagnostics = await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);

        Assert.All(diagnostics, diagnostic => Assert.Equal(("VGT0014", DiagnosticSeverity.Error), (diagnostic.Id, diagnostic.Severity)));
        Assert.Equal(
            [
                "The [TimeLimit] on Shop.OrderTests is -2 ms. A time limit is 0 for no limit or a positive number of milliseconds.",
                "The [TimeLimit] on Shop.OrderTests.A is -1 ms. A time limit is 0 for no limit or a positive number of milliseconds.",
                $"The [TimeLimit] on the assembly {compilation.AssemblyName} is -3 ms. A time limit is 0 for no limit or a positive number of milliseconds.",
            ],
            diagnostics.Select(diagnostic => diagnostic.GetMessage()).Order(StringComparer.Ordinal).ToArray());
    }
}
