using Checkout;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace MigrateFromXunit;

public partial class CouponTests
{
    #region migrate-from-xunit-record-none-after
    [VerifyTest]
    public void Accepts_a_code()
    {
        Action check = () => Coupon.Check("SAVE10");
        check.Should().NotThrow();
    }

    [VerifyTest]
    public async Task Accepts_a_code_async()
    {
        Func<Task> check = () => Coupon.CheckAsync("SAVE10");
        await check.Should().NotThrowAsync();
    }
    #endregion

    #region migrate-from-xunit-record-expected-after
    [VerifyTest]
    public void Rejects_a_space()
    {
        var error = ThrowsExactly<FormatException>(() => Coupon.Check("SAVE 10"));

        error.Message.Should().Be("'SAVE 10' contains a space.");
    }

    [VerifyTest]
    public async Task Rejects_a_space_async()
    {
        var error = await ThrowsExactlyAsync<FormatException>(() => Coupon.CheckAsync("SAVE 10"));

        error.Message.Should().Be("'SAVE 10' contains a space.");
    }
    #endregion

    #region migrate-from-xunit-record-rows-after
    [VerifyTest]
    [Row("SAVE10", null)]
    [Row("SAVE 10", "'SAVE 10' contains a space.")]
    public void Checks_each_code(string code, string? message)
    {
        Exception? error = null;
        try
        {
            Coupon.Check(code);
        }
        catch (Exception thrown)
        {
            error = thrown;
        }

        (error?.Message).Should().Be(message);
    }
    #endregion

    [VerifyTest]
    [Row("SAVE10", null)]
    [Row("SAVE 10", "'SAVE 10' contains a space.")]
    public async Task Checks_each_code_async(string code, string? message)
    {
        Exception? error = null;
        try
        {
            await Coupon.CheckAsync(code);
        }
        catch (Exception thrown)
        {
            error = thrown;
        }

        (error?.Message).Should().Be(message);
    }
}
