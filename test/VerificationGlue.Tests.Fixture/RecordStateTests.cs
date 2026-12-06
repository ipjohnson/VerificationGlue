using FixtureLedger;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

// Some fields exist only for the record to show, so no code of the class reads or assigns them.
#pragma warning disable CS0169, CS0414, CS0649

namespace Fixture;

/// <summary>
/// Record tests of Track, CaptureValue and DiffValue, and the state of a <c>partial</c> class, which the generated
/// <c>ITestClassState</c> implementation writes. They fail on purpose and are explicit.
/// </summary>
[Explicit]
public partial class RecordStateTests
{
    private static readonly string s_currency = "EUR";
    private readonly Invoice _draft = new() { Id = 3, Total = 10 };
    private IRates? _rates;
    private string? _note;

    private int Attempts { get; set; } = 2;

    [VerifyTest]
    public void Track_shows_a_local()
    {
        var invoice = new Invoice { Id = 7, Total = 40 };
        invoice.Lines.Add(new BasketLine("A-1", 2));
        Track(invoice);
        invoice.Total.Should().Be(30);
    }

    [VerifyTest]
    public void DiffValue_shows_what_changed()
    {
        var invoice = new Invoice { Id = 7, Total = 30 };
        CaptureValue(invoice);
        invoice.Total.Should().Be(30);

        invoice.Discount = 0.1m;
        invoice.Total = 27;
        DiffValue(invoice);
        invoice.Total.Should().Be(30, "a refund restores the total");
    }

    [VerifyTest]
    public void A_mock_field_shows_its_calls()
    {
        _rates = Mock.Of<IRates>();
        _rates.RateOf("EUR").Returns(2m);
        _rates.RateOf("EUR").Should().Be(3m);
    }

    [VerifyTest]
    public async Task Track_with_no_test_running_throws()
    {
        var total = 3;
        Task<Exception?> outside;
        using (ExecutionContext.SuppressFlow())
        {
            outside = Task.Run(() =>
            {
                try
                {
                    Track(total);
                    return null;
                }
                catch (Exception thrown)
                {
                    return thrown;
                }
            });
        }

        throw (await outside)!;
    }
}

/// <summary>A record test of a class that is not <c>partial</c>, whose state the generated code reads through <c>[UnsafeAccessor]</c>.</summary>
[Explicit]
public class RecordPlainStateTests
{
    private static readonly string s_currency = "USD";
    private readonly Invoice _draft = new() { Id = 4, Total = 12 };
    private readonly List<string> _seen = ["a", "b"];
    private string? _note;

    private int Attempts { get; } = 2;

    [VerifyTest]
    public void A_plain_class_shows_its_fields() => _draft.Total.Should().Be(10);
}

/// <summary>A record test whose private state is a field of a closed generic base class.</summary>
[Explicit]
public class RecordBaseStateTests : RecordStateBase<int>
{
    [VerifyTest]
    public void A_base_field_is_read() => Value.Should().Be(6);
}

public abstract class RecordStateBase<T>
{
    private readonly int _seed = 5;

    protected int Value => _seed;
}

public sealed class Invoice
{
    public int Id { get; set; }

    public decimal Total { get; set; }

    public decimal Discount { get; set; }

    public List<BasketLine> Lines { get; } = [];
}
