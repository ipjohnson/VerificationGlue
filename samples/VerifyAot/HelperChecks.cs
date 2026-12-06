using VerificationGlue;
using VerificationGlue.Fluent;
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

        (direct?.Message).Should().Be("""
            check     total.Should().Be(40)
            at        HelperChecks.cs:82
            actual    total = 35
            expected  40
            detail    5 less than expected
                      called from HelperChecks.cs:14
            """);

        var nested = Throws<VerifyException>(() => CheckOrder(35));
        nested.Message.Should().Be("""
            check     total.Should().Be(40)
            at        HelperChecks.cs:82
            actual    total = 35
            expected  40
            detail    5 less than expected
                      called from HelperChecks.cs:88
                      called from HelperChecks.cs:30
            """);

        var later = await ThrowsAsync<VerifyException>(() => CheckLaterAsync(35));
        later.Message.Should().Be("""
            check     total.Should().Be(40)
            at        HelperChecks.cs:95
            actual    total = 35
            expected  40
            detail    5 less than expected
                      called from HelperChecks.cs:41
            """);

        var each = Throws<VerifyException>(() => new List<int> { 40, 35 }.ForEach(total => CheckTotal(total)));
        each.Message.Should().Be("""
            check     total.Should().Be(40)
            at        HelperChecks.cs:82
            actual    total = 35
            expected  40
            detail    5 less than expected
                      called from HelperChecks.cs:51
            """);

        var own = Throws<VerifyException>(() => new HelperChecks().CheckOwnTotal(35));
        own.Message.Should().Be("""
            check     total.Should().Be(40)
            at        HelperChecks.cs:99
            actual    total = 35
            expected  40
            detail    5 less than expected
                      called from HelperChecks.cs:61
            """);

        // A helper call that ended adds no line to a later failure.
        var after = Throws<VerifyException>(() => Fail("after the helpers"));
        after.Message.Should().Be("""
            Fail: after the helpers
              at HelperChecks.cs:72
            """);
    }

    [VerifyHelper]
    private static void CheckTotal(int total)
    {
        total.Should().Be(40);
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
        total.Should().Be(40);
    }

    [VerifyHelper]
    private void CheckOwnTotal(int total) => total.Should().Be(40);
}
