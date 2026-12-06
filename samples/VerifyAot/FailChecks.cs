using VerificationGlue;
using static VerificationGlue.VerifySyntax;

// The method returns a value and ends in throw Fail, with no return after it.
public static class FailChecks
{
    public static int Discount(string code)
    {
        if (code == "gold")
        {
            return 1;
        }

        throw Fail($"no discount for {code}");
    }
}
