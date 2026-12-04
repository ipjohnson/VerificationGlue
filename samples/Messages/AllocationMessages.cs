using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>A check on the bytes that <c>Allocated</c> measures. The bytes are those of a 64-bit process.</summary>
public static partial class AllocationMessages
{
    public static void Tier3() => VerifyNoAllocation("12345");

    #region message-allocated-tier3
    [Verify]
    public static void VerifyNoAllocation(string input)
    {
        Verify(Allocated(() => input.ToCharArray()) == 0);
    }
    #endregion

    public static void Tier1()
    {
        #region message-allocated-tier1
        var input = "12345";
        Verify(Allocated(() => input.ToCharArray()) == 0);
        #endregion
    }
}
