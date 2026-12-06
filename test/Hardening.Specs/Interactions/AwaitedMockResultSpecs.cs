using Hardening.Specs.Mocks;
using VerificationGlue;
using VerificationGlue.Mocks;
using static VerificationGlue.VerifySyntax;

namespace Hardening.Specs.Interactions;

/// <summary>
/// MIX-001 of docs/design/hardening.md: an awaited mock result inside a <c>Verify</c> condition with
/// <c>&amp;&amp;</c>, <c>||</c> and <c>?:</c>.
/// </summary>
[Trait("Step", "5")]
public class AwaitedMockResultSpecs
{
    [VerifyTest]
    public async Task A_passing_assertion_calls_the_awaited_member_once_and_skips_the_other_branch()
    {
        var service = Loads();

        Verify(await service.LoadAsync(1) == 5 || await service.LoadAsync(2) == 0);
        Verify(!(await service.LoadAsync(3) == 1 && await service.PeekAsync(1) == 0));
        Verify(await service.PeekAsync(2) == 0 ? await service.LoadAsync(4) == 0 : await service.LoadAsync(5) == 9);

        Verify(service.Calls().LoadAsync(1) == 1);
        Verify(service.Calls().LoadAsync(2) == 0);
        Verify(service.Calls().LoadAsync(3) == 1);
        Verify(service.Calls().PeekAsync(1) == 0);
        Verify(service.Calls().PeekAsync(2) == 1);
        Verify(service.Calls().LoadAsync(4) == 1);
        Verify(service.Calls().LoadAsync(5) == 0);
    }

    [VerifyTest]
    public async Task A_failing_assertion_names_the_condition_without_calling_the_member_again()
    {
        var service = Loads();

        var failure = await ThrowsAsync<VerifyException>(() => VerifyLoads(service));

        Verify(service.Calls().LoadAsync(1) == 1);
        Verify(service.Calls().LoadAsync(2) == 0);
        Verify(failure.Message.StartsWith("Verify failed: await service.LoadAsync(1) == 4 && await service.LoadAsync(2) == 4\n", StringComparison.Ordinal));
    }

    private static async Task VerifyLoads(IService service)
    {
        Verify(await service.LoadAsync(1) == 4 && await service.LoadAsync(2) == 4);
    }

    /// <summary>A mock whose <c>LoadAsync(1)</c> gives 5.</summary>
    private static IService Loads()
    {
        var service = Mock.Of<IService>();
        service.LoadAsync(1).Returns(_ => Task.FromResult(5));
        return service;
    }
}
