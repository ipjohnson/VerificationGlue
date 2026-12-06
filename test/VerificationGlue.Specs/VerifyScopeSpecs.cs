using System.Runtime.CompilerServices;
using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

// The Check cases are the evidence of CHECK-001 to CHECK-003 and go with Check(bool). The other
// cases use fluent checks.
public class VerifyScopeSpecs
{
    [VerifyTest]
    public void Check_failures_are_reported_together_when_the_scope_ends()
    {
        var count = 2;
        var name = "a";

        var scope = VerifyScope.Begin();
        var line = NextLine();
        Check(count == 3);
        Check(name == "a");
        Check(name.Length > 1);
        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Equal("2 checks failed\n\nCheck failed: count == 3" + AtTier1(line) + "\n\nCheck failed: name.Length > 1" + AtTier1(line + 2), failure.Message);
    }

    [VerifyTest]
    public void Check_lets_the_code_after_it_run()
    {
        var reached = false;

        var scope = VerifyScope.Begin();
        Check(false);
        reached = true;

        Assert.Throws<VerifyException>(scope.Dispose);
        Assert.True(reached);
    }

    [VerifyTest]
    public Task Check_with_no_scope_throws_like_Verify() => OutsideTheRunnersScope(() =>
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Check(1 > 2));

        Assert.Equal("Check failed: 1 > 2" + AtTier1(line), failure.Message);
    });

    [VerifyTest]
    public Task A_scope_with_no_failures_ends_quietly() => OutsideTheRunnersScope(() =>
    {
        using (VerifyScope.Begin())
        {
            (1 + 1).Should().Be(2);
        }

        Assert.Null(VerifyScope.Current);
    });

    [VerifyTest]
    public void CheckEquivalent_records_its_failure_in_the_scope_and_continues()
    {
        var actual = new Point(1, 2);
        var reached = false;

        var scope = VerifyScope.Begin();
        var line = NextLine();
        CheckEquivalent(actual, new Point(1, 3));
        CheckEquivalent(actual, new Point(1, 2));
        reached = true;
        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.True(reached);
        Assert.Equal(
            "1 check failed\n\n" +
            "CheckEquivalent failed: actual is not equivalent to new Point(1, 3)\n" +
            "  expected Point { X = 1, Y = 3 }, found Point { X = 1, Y = 2 }\n" +
            "  compared with Equals, because the VerificationGlue generator did not run" + AtTier1(line),
            failure.Message);
    }

    [VerifyTest]
    public Task CheckEquivalent_with_no_scope_throws_like_VerifyEquivalent() => OutsideTheRunnersScope(() =>
    {
        var actual = new Point(1, 2);

        var failure = Assert.Throws<VerifyException>(() => CheckEquivalent(actual, new Point(1, 3), options => options));

        Assert.StartsWith("CheckEquivalent failed: actual is not equivalent to new Point(1, 3)\n", failure.Message);
    });

    [VerifyTest]
    public void An_inner_scope_reports_its_own_failures_and_restores_the_outer_scope()
    {
        var ready = false;
        var outer = VerifyScope.Begin();
        var inner = VerifyScope.Begin();
        var line = NextLine();
        ready.Should().BeTrue();

        var failure = Assert.Throws<VerifyException>(inner.Dispose);

        Assert.Same(outer, VerifyScope.Current);
        Assert.Equal("1 check failed\n\ncheck     ready.Should().BeTrue()" + At(line) + "\nactual    ready = false\nexpected  true", failure.Message);
        Assert.Empty(outer.Failures);
        outer.Dispose();
    }

    [VerifyTest]
    public async Task A_check_in_an_awaited_method_reports_to_the_scope()
    {
        var scope = VerifyScope.Begin();
        await CheckLater(0);

        Assert.Single(scope.Failures);
        Assert.Throws<VerifyException>(scope.Dispose);
    }

    [VerifyTest]
    public void Ending_a_scope_twice_reports_once()
    {
        var ready = false;
        var scope = VerifyScope.Begin();
        ready.Should().BeTrue();
        Assert.Throws<VerifyException>(scope.Dispose);

        scope.Dispose();
    }

    [VerifyTest]
    public void Verify_still_throws_inside_a_scope()
    {
        using var scope = VerifyScope.Begin();

        Assert.Throws<VerifyException>(() => Verify(false));
        Assert.Empty(scope.Failures);
    }

    [VerifyTest]
    public void Single_Is_IsExactly_and_NotNull_throw_inside_a_scope_and_record_nothing()
    {
        List<int> numbers = [];
        object value = "text";
        string? name = null;
        int? count = null;

        using var scope = VerifyScope.Begin();

        Assert.Throws<VerifyException>(() => Single(numbers));
        Assert.Throws<VerifyException>(() => Single(numbers, n => n > 0));
        Assert.Throws<VerifyException>(() => Is<int>(value));
        Assert.Throws<VerifyException>(() => IsExactly<object>(value));
        Assert.Throws<VerifyException>(() => NotNull(name));
        Assert.Throws<VerifyException>(() => NotNull(count));
        Assert.Empty(scope.Failures);
    }

    [VerifyTest]
    public Task A_test_that_throws_in_a_scope_keeps_its_exception_as_the_InnerException() => OutsideTheRunnersScope(() =>
    {
        var thrown = new InvalidOperationException("the order service is down");

        var failure = Assert.Throws<VerifyException>(Body);

        Assert.Equal("1 check failed\n\ncheck     count.Should().BeGreaterThan(2)" + At(_bodyCheckLine) + "\nactual    count = 1\nexpected  greater than 2", failure.Message);
        Assert.Same(thrown, failure.InnerException);

        void Body()
        {
            var count = 1;
            using (VerifyScope.Begin())
            {
                _bodyCheckLine = NextLine();
                count.Should().BeGreaterThan(2);
                throw thrown;
            }
        }
    });

    [VerifyTest]
    public Task An_async_test_that_throws_in_a_scope_keeps_its_exception_as_the_InnerException() => OutsideTheRunnersScope(async () =>
    {
        var failure = await Assert.ThrowsAsync<VerifyException>(async () =>
        {
            using (VerifyScope.Begin())
            {
                await CheckLater(0);
                await ThrowLater();
            }
        });

        Assert.Equal("the order service is down", Assert.IsType<InvalidOperationException>(failure.InnerException).Message);
    });

    [VerifyTest]
    public Task An_exception_caught_in_the_scope_is_not_the_InnerException() => OutsideTheRunnersScope(() =>
    {
        var count = 1;
        var scope = VerifyScope.Begin();
        Throws<InvalidOperationException>(() => throw new InvalidOperationException());
        count.Should().BeGreaterThan(2);

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Null(failure.InnerException);
    });

    [VerifyTest]
    public void Check_failures_from_parallel_children_are_all_kept()
    {
        const int Children = 16;
        const int Rounds = 100;
        using var start = new Barrier(Children);

        var scope = VerifyScope.Begin();
        var children = Enumerable.Range(0, Children).Select(index => new Thread(() =>
        {
            start.SignalAndWait();
            for (var round = 0; round < Rounds; round++)
            {
                index.Should().BeNegative();
            }
        })).ToList();
        children.ForEach(child => child.Start());
        children.ForEach(child => child.Join());
        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Equal(Children * Rounds, scope.Failures.Count);
        Assert.StartsWith($"{Children * Rounds} checks failed\n", failure.Message);
    }

    [VerifyTest]
    public async Task Check_failures_from_child_tasks_awaited_together_are_all_kept()
    {
        var scope = VerifyScope.Begin();
        await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => Task.Run(() => CheckLater(0))));

        Assert.Equal(200, scope.Failures.Count);
        Assert.Throws<VerifyException>(scope.Dispose);
    }

    private static int _bodyCheckLine;

    private static int NextLine([CallerLineNumber] int line = 0) => line + 1;

    private static string At(int line) => $"\nat        VerifyScopeSpecs.cs:{line}";

    // This project does not run the generator, so CheckEquivalent gives a tier 1 message.
    private static string AtTier1(int line) => $"\n  at VerifyScopeSpecs.cs:{line}";

    // VerificationGlue.Tests runs each test inside a VerifyScope. The body runs without the
    // execution context, so it starts with no scope.
    private static Task OutsideTheRunnersScope(Action body)
    {
        using (ExecutionContext.SuppressFlow())
        {
            return Task.Run(body);
        }
    }

    private static Task OutsideTheRunnersScope(Func<Task> body)
    {
        using (ExecutionContext.SuppressFlow())
        {
            return Task.Run(body);
        }
    }

    private static async Task CheckLater(int value)
    {
        await Task.Yield();
        value.Should().BePositive();
    }

    private static async Task ThrowLater()
    {
        await Task.Yield();
        throw new InvalidOperationException("the order service is down");
    }

    private sealed record Point(int X, int Y);
}
