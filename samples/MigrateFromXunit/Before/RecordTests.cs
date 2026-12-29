using Checkout;
using Xunit;

namespace MigrateFromXunit;

public class CouponTests
{
    #region migrate-from-xunit-record-none-before
    [Fact]
    public void Accepts_a_code() =>
        Assert.Null(Record.Exception(() => Coupon.Check("SAVE10")));

    [Fact]
    public async Task Accepts_a_code_async() =>
        Assert.Null(await Record.ExceptionAsync(() => Coupon.CheckAsync("SAVE10")));
    #endregion

    #region migrate-from-xunit-record-expected-before
    [Fact]
    public void Rejects_a_space()
    {
        var error = Record.Exception(() => Coupon.Check("SAVE 10"));

        Assert.IsType<FormatException>(error);
        Assert.Equal("'SAVE 10' contains a space.", error.Message);
    }

    [Fact]
    public async Task Rejects_a_space_async()
    {
        var error = await Record.ExceptionAsync(() => Coupon.CheckAsync("SAVE 10"));

        Assert.IsType<FormatException>(error);
        Assert.Equal("'SAVE 10' contains a space.", error.Message);
    }
    #endregion

    #region migrate-from-xunit-record-rows-before
    [Theory]
    [InlineData("SAVE10", null)]
    [InlineData("SAVE 10", "'SAVE 10' contains a space.")]
    public void Checks_each_code(string code, string? message)
    {
        var error = Record.Exception(() => Coupon.Check(code));

        Assert.Equal(message, error?.Message);
    }
    #endregion

    [Theory]
    [InlineData("SAVE10", null)]
    [InlineData("SAVE 10", "'SAVE 10' contains a space.")]
    public async Task Checks_each_code_async(string code, string? message)
    {
        var error = await Record.ExceptionAsync(() => Coupon.CheckAsync(code));

        Assert.Equal(message, error?.Message);
    }
}
