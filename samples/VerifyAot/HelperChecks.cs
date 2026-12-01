using VerificationGlue;
using static VerificationGlue.VerifySyntax;

// A failure inside a [VerifyHelper] method names each line that called it. The helpers are private, so
// the interceptors reach them through [UnsafeAccessor], which Native AOT supports.
public sealed partial class HelperChecks
{
    public static async Task Run()
    {
        VerifyException? direct = null;
        try
        {
            CheckTotal(35);
        }
        catch (VerifyException failure)
        {
            direct = failure;
        }

        Verify(direct?.Message == """
            Verify failed: total == 40
              expected total to equal 40
              at HelperChecks.cs:86
              called from HelperChecks.cs:13
            """);

        var nested = Throws<VerifyException>(() => CheckOrder(35));
        Verify(nested.Message == """
            Verify failed: total == 40
              expected total to equal 40
              at HelperChecks.cs:86
              called from HelperChecks.cs:92
              called from HelperChecks.cs:27
            """);

        var later = await ThrowsAsync<VerifyException>(() => CheckLaterAsync(35));
        Verify(later.Message == """
            Verify failed: total == 40
              expected total to equal 40
              at HelperChecks.cs:99
              called from HelperChecks.cs:36
            """);

        var each = Throws<VerifyException>(() => new List<int> { 40, 35 }.ForEach(total => CheckTotal(total)));
        Verify(each.Message == """
            Verify failed: total == 40
              expected total to equal 40
              at HelperChecks.cs:86
              called from HelperChecks.cs:44
            """);

        var own = Throws<VerifyException>(() => new HelperChecks().CheckOwnTotal(35));
        Verify(own.Message == """
            Verify failed: total == 40
              expected total to equal 40
              at HelperChecks.cs:103
              called from HelperChecks.cs:52
            """);

        // Tier 3: the call runs the rewritten copy of CallFromCopy, which no interceptor reaches.
        var copied = Throws<VerifyException>(() => CallFromCopy());
        Verify(copied.Message == """
            Verify failed: total == 40
              expected total to equal 40
              at HelperChecks.cs:86
              called from HelperChecks.cs:80
            """);

        // A helper call that ended adds no line to a later failure.
        var after = Throws<VerifyException>(() => Fail("after the helpers"));
        Verify(after.Message == """
            Fail: after the helpers
              at HelperChecks.cs:70
            """);
    }

    [Verify]
    public static void CallFromCopy()
    {
        CheckTotal(35);
    }

    [VerifyHelper]
    private static void CheckTotal(int total)
    {
        Verify(total == 40);
    }

    [VerifyHelper]
    private static void CheckOrder(int total)
    {
        CheckTotal(total);
    }

    [VerifyHelper]
    private static async Task CheckLaterAsync(int total)
    {
        await Task.Yield();
        Verify(total == 40);
    }

    [VerifyHelper]
    private void CheckOwnTotal(int total) => Verify(total == 40);
}
