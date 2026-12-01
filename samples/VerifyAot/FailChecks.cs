using VerificationGlue;
using static VerificationGlue.VerifySyntax;

// Each method returns a value and ends in throw Fail, with no return after it.
public static partial class FailChecks
{
    public static int Discount(string code)
    {
        if (code == "gold")
        {
            return 1;
        }

        throw Fail($"no discount for {code}");
    }

    // Tier 3: a direct call runs the rewritten copy, where no interceptor reaches Fail.
    [Verify]
    public static int DiscountInCopy(string code)
    {
        if (code == "gold")
        {
            return 1;
        }

        throw Fail($"no copied discount for {code}");
    }
}
