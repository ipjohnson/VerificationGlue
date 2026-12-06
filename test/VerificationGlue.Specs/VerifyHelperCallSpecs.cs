using System.Runtime.CompilerServices;
using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

// This project does not run the generator, so each call enters VerifyHelperCall the way generated code does.
public class VerifyHelperCallSpecs
{
    [VerifyTest]
    public void A_failure_inside_calls_lists_each_line_the_innermost_first()
    {
        VerifyException failure;
        int line;
        using (VerifyHelperCall.Enter("Tests/OrderTests.cs", 12))
        using (VerifyHelperCall.Enter("Tests/OrderChecks.cs", 30))
        {
            line = NextLine();
            failure = Assert.Throws<VerifyException>(() => Fail("the total is not 40"));
        }

        Assert.Equal("Fail: the total is not 40" + At(line) + "\n  called from Tests/OrderChecks.cs:30\n  called from Tests/OrderTests.cs:12", failure.Message);
    }

    [VerifyTest]
    public void A_failure_after_the_call_ends_lists_no_line()
    {
        using (VerifyHelperCall.Enter("Tests/OrderTests.cs", 12))
        {
        }

        Assert.Equal(7, VerifyHelperCall.Run(VerifyHelperCall.Enter("Tests/OrderTests.cs", 14), () => 7));
        Assert.Throws<VerifyException>(() => VerifyHelperCall.Run(VerifyHelperCall.Enter("Tests/OrderTests.cs", 16), Checked));

        var line = NextLine();
        Assert.Equal("Fail: the total is not 40" + At(line), Assert.Throws<VerifyException>(() => Fail("the total is not 40")).Message);
    }

    [VerifyTest]
    public async Task An_async_helper_names_the_line_after_an_await()
    {
        Task pending;
        using (VerifyHelperCall.Enter("Tests/OrderTests.cs", 12))
        {
            pending = CheckLaterAsync();
        }

        var failure = await Assert.ThrowsAsync<VerifyException>(() => pending);

        Assert.Equal("Fail: the total is not 40" + At(CheckLaterLine) + "\n  called from Tests/OrderTests.cs:12", failure.Message);
    }

    [VerifyTest]
    public void Fail_and_a_scope_list_the_lines_too()
    {
        var total = 35;

        var stopped = Assert.Throws<VerifyException>(() =>
        {
            using (VerifyHelperCall.Enter("Tests/OrderTests.cs", 12))
            {
                Fail("stop");
            }
        });
        Assert.EndsWith("\n  called from Tests/OrderTests.cs:12", stopped.Message);

        var scope = VerifyScope.Begin();
        using (VerifyHelperCall.Enter("Tests/OrderTests.cs", 20))
        {
            total.Should().Be(40);
        }

        var failure = Assert.Single(Assert.Throws<VerifyException>(scope.Dispose).Failures);
        Assert.Equal("called from Tests/OrderTests.cs:20", failure.Check!.Detail[^1]);
    }

    private static int NextLine([CallerLineNumber] int line = 0) => line + 1;

    private static string At(int line) => $"\n  at VerifyHelperCallSpecs.cs:{line}";

    private static int Checked() => throw Fail("the total is not 40");

    private static readonly int CheckLaterLine = NextLine() + 4;

    private static async Task CheckLaterAsync()
    {
        await Task.Yield();
        Fail("the total is not 40");
    }
}
