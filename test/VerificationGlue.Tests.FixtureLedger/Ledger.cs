namespace FixtureLedger;

public interface IRates
{
    decimal RateOf(string currency);

    Task<decimal> RateOfAsync(string currency);

    void Audit(string entry);
}

/// <summary>Converts amounts with the rates it is given.</summary>
public sealed class Ledger(IRates rates)
{
    public decimal Convert(decimal amount, string currency) => amount * rates.RateOf(currency);

    public async Task<decimal> ConvertAsync(decimal amount, string currency) => amount * await rates.RateOfAsync(currency);

    public void Post(decimal amount)
    {
        rates.Audit("post " + amount);
        if (amount < 0)
        {
            throw new InvalidOperationException("A posted amount cannot be negative.");
        }
    }
}
