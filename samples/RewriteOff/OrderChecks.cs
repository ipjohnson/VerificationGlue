using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace RewriteOff;

public sealed record Order(int Id, int Total);

/// <summary>
/// A <c>[Verify]</c> method that tier 3 would rewrite. The project sets <c>VerificationGlueRewrite</c>
/// to false, so the method has no <c>__Verified</c> copy.
/// </summary>
public static partial class OrderChecks
{
    [Verify]
    public static void VerifyTotal(Order order)
    {
        Verify(order.Total == 40);
    }
}
