using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace Shop.Tests;

public interface IOrderStore { }
public interface IClock { DateTime Now { get; } }

[AttributeUsage(AttributeTargets.Method)]
public sealed class AuditedAttribute(string area) : Attribute { public string Area => area; }

public sealed class OrderTests(IOrderStore store)
{
    public IOrderStore Store => store;

    public static IEnumerable<(int, string)> Cases => [(1, "a"), (2, "b")];

    [VerifyTest]
    public void Totals_the_lines() { }

    [VerifyTest]
    public async Task Saves_the_order(CancellationToken cancellationToken) => await Task.Delay(1, cancellationToken);

    [VerifyTest]
    [Row(1, 2, 3)]
    [Row(2, 3, 5)]
    public void Adds(int a, int b, int sum) { }

    [VerifyTest]
    public void Stamps_the_time([Mock] IClock clock) { }

    [VerifyTest]
    [Trait("Category", "Slow")]
    [TimeLimit(2_000)]
    [Audited("billing")]
    public void Bills() { }

    [VerifyTest]
    [RowSource(nameof(Cases))]
    public void Reads(int number, string text) { }
}
