using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>A check on the bytes that <c>Allocated</c> measures. The bytes are those of a 64-bit process.</summary>
public static class AllocationMessages
{
    public static void Lambda()
    {
        #region message-allocated-lambda
        var input = "12345";
        Verify(() => Allocated(() => input.ToCharArray()) == 0);
        #endregion
    }

    public static void Tier2()
    {
        #region message-allocated-tier2
        var input = "12345";
        Verify(Allocated(() => input.ToCharArray()) == 0);
        #endregion
    }
}
