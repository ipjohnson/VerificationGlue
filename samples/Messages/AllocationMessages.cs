using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>A check on the bytes that <c>Allocated</c> measures. The bytes are those of a 64-bit process.</summary>
public static class AllocationMessages
{
    public static void NoAllocation()
    {
        #region message-allocated
        var input = "12345";
        Allocated(() => input.ToCharArray()).Should().Be(0);
        #endregion
    }
}
