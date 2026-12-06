using Hardening.Specs.Mocks;
using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using static VerificationGlue.VerifySyntax;

namespace Hardening.Specs.Interactions;

/// <summary>
/// MIX-001 of docs/design/hardening.md: an awaited mock result inside a check of a condition with
/// <c>&amp;&amp;</c>, <c>||</c> and <c>?:</c>.
/// </summary>
[Trait("Step", "5")]
public partial class AwaitedMockResultSpecs
{
    [VerifyTest]
    public async Task A_passing_check_calls_the_awaited_member_once_and_skips_the_other_branch()
    {
        var service = Returning5();

        (await service.LoadAsync(1) == 5 || await service.LoadAsync(2) == 0).Should().BeTrue();
        (await service.LoadAsync(3) == 1 && await service.PeekAsync(1) == 0).Should().BeFalse();
        (await service.PeekAsync(2) == 0 ? await service.LoadAsync(4) == 0 : await service.LoadAsync(5) == 9).Should().BeTrue();

        service.Calls().LoadAsync(1).Count.Should().Be(1);
        service.Calls().LoadAsync(2).Count.Should().Be(0);
        service.Calls().LoadAsync(3).Count.Should().Be(1);
        service.Calls().PeekAsync(1).Count.Should().Be(0);
        service.Calls().PeekAsync(2).Count.Should().Be(1);
        service.Calls().LoadAsync(4).Count.Should().Be(1);
        service.Calls().LoadAsync(5).Count.Should().Be(0);
    }

    [VerifyTest]
    public async Task A_failing_check_reports_the_awaited_value_without_calling_the_member_again()
    {
        var service = Returning5();

        var failure = await ThrowsAsync<VerifyException>(async () =>
        {
            using var scope = VerifyScope.Begin();
            (await service.LoadAsync(1) == 4 && await service.LoadAsync(2) == 4).Should().BeTrue();
            (await service.LoadAsync(1)).Should().Be(4);
        });

        service.Calls().LoadAsync(1).Count.Should().Be(2);
        service.Calls().LoadAsync(2).Count.Should().Be(0);
        failure.Failures.Should().HaveCount(2);
        failure.Failures[0].Check!.Actual.Should().Be("false");
        failure.Failures[1].Check!.Actual.Should().Be("5");
    }

    /// <summary>A mock whose <c>LoadAsync(1)</c> gives 5.</summary>
    private static IService Returning5()
    {
        var service = Mock.Of<IService>();
        service.LoadAsync(1).Returns(_ => Task.FromResult(5));
        return service;
    }
}
