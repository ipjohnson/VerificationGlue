using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

/// <summary>
/// The <see cref="CheckFailure"/> each failed call puts on its <see cref="VerifyException"/>, which the
/// failure record of VerificationGlue.Tests reads. The message keeps the file name, and the check keeps
/// the path the compiler passed.
/// </summary>
public class CheckFailureSpecs
{
    [VerifyTest]
    public void A_Fail_holds_its_text_its_path_its_line_and_its_message()
    {
        var failure = Assert.Throws<VerifyException>(() => Fail("the count is three", file: "/src/Tests/OrderTests.cs", line: 12));

        Assert.Equal("Fail: the count is three\n  at OrderTests.cs:12", failure.Message);
        var check = Assert.IsType<CheckFailure>(failure.Check);
        Assert.Equal("Fail", check.Text);
        Assert.Equal("/src/Tests/OrderTests.cs", check.File);
        Assert.Equal(12, check.Line);
        Assert.Equal("the count is three", check.Because);
        Assert.Empty(check.Detail);
    }

    [VerifyTest]
    public void A_failed_Throws_holds_the_lines_that_explain_it()
    {
        var failure = Assert.Throws<VerifyException>(() => Throws<InvalidOperationException>(() => { }, file: "/src/Tests/OrderTests.cs", line: 7));

        Assert.Equal("Throws(() => { })", failure.Check!.Text);
        Assert.Equal(["expected InvalidOperationException", "no exception was thrown"], failure.Check.Detail);
        Assert.Null(failure.Check.Because);
    }

    [VerifyTest]
    public void A_scope_holds_each_failed_check_in_order_and_no_check_of_its_own()
    {
        var scope = VerifyScope.Begin();
        1.Should(file: "/src/Tests/A.cs", line: 1).Be(2);
        3.Should(file: "/src/Tests/A.cs", line: 2).Be(4);

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Null(failure.Check);
        Assert.Equal(["1.Should().Be(2)", "3.Should().Be(4)"], failure.Failures.Select(inner => inner.Check!.Text));
    }

    [VerifyTest]
    public void A_call_with_no_file_has_no_file_and_line_zero()
    {
        var failure = Assert.Throws<VerifyException>(() => Throws<InvalidOperationException>(() => { }, file: "", line: 5));

        Assert.Equal("Throws failed: () => { }\n  expected InvalidOperationException\n  no exception was thrown", failure.Message);
        Assert.Null(failure.Check!.File);
        Assert.Equal(0, failure.Check.Line);
    }

    [VerifyTest]
    public void An_exception_a_user_creates_has_no_check()
    {
        var failure = new VerifyException("made by hand");

        Assert.Null(failure.Check);
        Assert.Empty(failure.Failures);
    }
}
