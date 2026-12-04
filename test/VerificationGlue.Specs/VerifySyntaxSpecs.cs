using System.Runtime.CompilerServices;
using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

// This project does not run the generator, so every call here gives a tier 1 message.
public class VerifySyntaxSpecs
{
    [VerifyTest]
    public void Verify_passes_when_the_condition_holds()
    {
        var count = 3;

        Verify(count == 3);
    }

    [VerifyTest]
    public void Verify_reports_the_source_text_and_the_file_name_and_line()
    {
        #region tier-1-message
        var count = 2;

        var failure = Assert.Throws<VerifyException>(() => Verify(count == 3));

        Assert.Equal("Verify failed: count == 3\n  at VerifySyntaxSpecs.cs:24", failure.Message);
        #endregion
    }

    [VerifyTest]
    public void Verify_reports_a_file_and_line_passed_to_it()
    {
        var count = 2;

        var failure = Assert.Throws<VerifyException>(() => Verify(count == 3, file: "/src/Tests/OrderTests.cs", line: 12));

        Assert.Equal("Verify failed: count == 3\n  at OrderTests.cs:12", failure.Message);
    }

    [VerifyTest]
    public void Verify_without_a_file_gives_no_location()
    {
        var count = 2;

        var failure = Assert.Throws<VerifyException>(() => Verify(count == 3, file: "", line: 0));

        Assert.Equal("Verify failed: count == 3", failure.Message);
    }

    [VerifyTest]
    public void Verify_of_a_lambda_passes_when_it_returns_true()
    {
        var count = 3;

        Verify(() => count == 3);
    }

    [VerifyTest]
    public void Verify_of_a_lambda_reports_the_lambdas_body()
    {
        var count = 2;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Verify(() => count == 3));

        Assert.Equal("Verify failed: count == 3" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Check_of_a_lambda_records_a_failure_in_the_scope()
    {
        var count = 2;
        var scope = VerifyScope.Begin();

        var line = NextLine();
        Check(() => count == 3);

        var failure = Assert.Throws<VerifyException>(scope.Dispose);
        Assert.Equal("1 check failed\n\nCheck failed: count == 3" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Check_records_its_file_and_line_in_the_scope()
    {
        var count = 2;
        var scope = VerifyScope.Begin();

        var line = NextLine();
        Check(count == 3);

        var failure = Assert.Throws<VerifyException>(scope.Dispose);
        Assert.Equal("1 check failed\n\nCheck failed: count == 3" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Message_holes_run_only_on_failure()
    {
        var runs = 0;
        string Hole()
        {
            runs++;
            return "hole";
        }

        Verify(true, $"{Hole()}");
        Assert.Equal(0, runs);

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Verify(runs == 1, $"runs is {runs}, {Hole()} {3.5:F2}"));

        Assert.Equal(1, runs);
        Assert.Equal("Verify failed: runs == 1\n  runs is 0, hole 3.50" + At(line), failure.Message);
    }

    private const string Reason = "the count is wrong";

    [VerifyTest]
    public void A_plain_string_message_keeps_the_condition_text()
    {
        var count = 2;
        var reason = "the count is wrong";

        var line = NextLine();
        var literal = Assert.Throws<VerifyException>(() => Verify(count == 3, "the count is wrong"));
        var constant = Assert.Throws<VerifyException>(() => Verify(count == 3, Reason));
        var local = Assert.Throws<VerifyException>(() => Verify(count == 3, reason));

        Assert.Equal("Verify failed: count == 3\n  the count is wrong" + At(line), literal.Message);
        Assert.Equal("Verify failed: count == 3\n  the count is wrong" + At(line + 1), constant.Message);
        Assert.Equal("Verify failed: count == 3\n  the count is wrong" + At(line + 2), local.Message);
    }

    [VerifyTest]
    public void Check_with_a_plain_string_message_keeps_the_condition_text()
    {
        var count = 2;
        var scope = VerifyScope.Begin();

        var line = NextLine();
        Check(count == 3, "the count is wrong");

        var failure = Assert.Throws<VerifyException>(scope.Dispose);
        Assert.Equal("1 check failed\n\nCheck failed: count == 3\n  the count is wrong" + At(line), failure.Message);
    }

    [VerifyTest]
    public void A_plain_string_message_on_a_lambda_keeps_the_lambdas_body()
    {
        var count = 2;
        var reason = "the count is wrong";

        var line = NextLine();
        var literal = Assert.Throws<VerifyException>(() => Verify(() => count == 3, "the count is wrong"));
        var constant = Assert.Throws<VerifyException>(() => Verify(() => count == 3, Reason));
        var local = Assert.Throws<VerifyException>(() => Verify(() => count == 3, reason));

        Assert.Equal("Verify failed: count == 3\n  the count is wrong" + At(line), literal.Message);
        Assert.Equal("Verify failed: count == 3\n  the count is wrong" + At(line + 1), constant.Message);
        Assert.Equal("Verify failed: count == 3\n  the count is wrong" + At(line + 2), local.Message);
    }

    [VerifyTest]
    public void Check_of_a_lambda_with_a_plain_string_message_keeps_the_lambdas_body()
    {
        var count = 2;
        var reason = "the count is wrong";
        var scope = VerifyScope.Begin();

        var line = NextLine();
        Check(() => count == 3, "the count is wrong");
        Check(() => count == 3, Reason);
        Check(() => count == 3, reason);

        var failure = Assert.Throws<VerifyException>(scope.Dispose);
        Assert.Equal(
            "3 checks failed\n\n" +
            "Check failed: count == 3\n  the count is wrong" + At(line) + "\n\n" +
            "Check failed: count == 3\n  the count is wrong" + At(line + 1) + "\n\n" +
            "Check failed: count == 3\n  the count is wrong" + At(line + 2),
            failure.Message);
    }

    [VerifyTest]
    public void A_named_expression_argument_on_a_lambda_still_replaces_the_condition_text()
    {
        var count = 2;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Verify(() => count == 3, expression: "() => the count"));

        Assert.Equal("Verify failed: the count" + At(line), failure.Message);
    }

    [VerifyTest]
    public void A_named_expression_argument_still_replaces_the_condition_text()
    {
        var count = 2;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Verify(count == 3, expression: "the count"));

        Assert.Equal("Verify failed: the count" + At(line), failure.Message);
    }

    [VerifyTest]
    public void A_message_hole_whose_formatting_throws_shows_a_placeholder()
    {
        var noisy = new Noisy();

        Verify(true, $"{noisy}");
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Verify(noisy.Ready, $"a {noisy} b {noisy,4} c {noisy:X} d {noisy,4:X} e"));

        Assert.Equal(
            "Verify failed: noisy.Ready\n  a <ToString threw FormatException> b <ToString threw FormatException> c <ToString threw FormatException> d <ToString threw FormatException> e" + At(line),
            failure.Message);
        Assert.Equal(4, noisy.Formats);
    }

    [VerifyTest]
    public void A_message_hole_whose_expression_throws_surfaces_its_own_exception()
    {
        static string Explode() => throw new InvalidOperationException("the hole ran");

        var thrown = Assert.Throws<InvalidOperationException>(() => Verify(false, $"{Explode()}"));

        Assert.Equal("the hole ran", thrown.Message);
    }

    [VerifyTest]
    public void Throws_returns_the_exception()
    {
        var thrown = Throws<InvalidOperationException>(() => throw new InvalidOperationException("closed"));

        Assert.Equal("closed", thrown.Message);
    }

    [VerifyTest]
    public void Throws_accepts_a_derived_exception()
    {
        Throws<ArgumentException>(() => throw new ArgumentNullException("name"));
    }

    [VerifyTest]
    public void Throws_reports_no_exception()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Throws<InvalidOperationException>(() => { }));

        Assert.Equal("Throws failed: () => { }\n  expected InvalidOperationException\n  no exception was thrown" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Throws_reports_a_different_exception()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Throws<InvalidOperationException>(() => throw new FormatException("bad digit")));

        Assert.Equal(
            "Throws failed: () => throw new FormatException(\"bad digit\")\n  expected InvalidOperationException\n  it threw System.FormatException: bad digit" + At(line),
            failure.Message);
        Assert.IsType<FormatException>(failure.InnerException);
    }

    [VerifyTest]
    public async Task ThrowsAsync_returns_the_exception()
    {
        var thrown = await ThrowsAsync<TimeoutException>(async () =>
        {
            await Task.Yield();
            throw new TimeoutException("slow");
        });

        Assert.Equal("slow", thrown.Message);
    }

    [VerifyTest]
    public async Task ThrowsAsync_reports_no_exception()
    {
        var line = NextLine();
        var failure = await Assert.ThrowsAsync<VerifyException>(() => ThrowsAsync<TimeoutException>(() => Task.CompletedTask));

        Assert.Equal("ThrowsAsync failed: () => Task.CompletedTask\n  expected TimeoutException\n  no exception was thrown" + At(line), failure.Message);
    }

    [VerifyTest]
    public async Task ThrowsAsync_reports_a_different_exception()
    {
        var line = NextLine();
        var failure = await Assert.ThrowsAsync<VerifyException>(() => ThrowsAsync<TimeoutException>(async () =>
        {
            await Task.Yield();
            throw new FormatException("bad digit");
        }));

        Assert.EndsWith("\n  expected TimeoutException\n  it threw System.FormatException: bad digit" + At(line), failure.Message);
        Assert.IsType<FormatException>(failure.InnerException);
    }

    [VerifyTest]
    public async Task ThrowsAsync_handles_a_throw_before_the_action_returns_a_task()
    {
        var thrown = await ThrowsAsync<TimeoutException>(() => throw new TimeoutException("slow"));
        var line = NextLine();
        var failure = await Assert.ThrowsAsync<VerifyException>(() => ThrowsAsync<TimeoutException>(() => throw new FormatException("bad digit")));

        Assert.Equal("slow", thrown.Message);
        Assert.Equal(
            "ThrowsAsync failed: () => throw new FormatException(\"bad digit\")\n  expected TimeoutException\n  it threw System.FormatException: bad digit" + At(line),
            failure.Message);
        Assert.IsType<FormatException>(failure.InnerException);
    }

    [VerifyTest]
    public async Task ThrowsAsync_treats_a_cancelled_task_as_a_TaskCanceledException()
    {
        var cancelled = new CancellationToken(canceled: true);

        var thrown = await ThrowsAsync<OperationCanceledException>(() => Task.FromCanceled(cancelled));
        var line = NextLine();
        var failure = await Assert.ThrowsAsync<VerifyException>(() => ThrowsAsync<TimeoutException>(() => Task.FromCanceled(cancelled)));

        Assert.IsType<TaskCanceledException>(thrown);
        Assert.Equal(
            "ThrowsAsync failed: () => Task.FromCanceled(cancelled)\n  expected TimeoutException\n  it threw System.Threading.Tasks.TaskCanceledException: A task was canceled." + At(line),
            failure.Message);
        Assert.IsType<TaskCanceledException>(failure.InnerException);
    }

    [VerifyTest]
    public void ThrowsExactly_returns_the_exact_exception()
    {
        var thrown = ThrowsExactly<ArgumentException>(() => throw new ArgumentException("bad"));

        Assert.Equal("bad", thrown.Message);
    }

    [VerifyTest]
    public void ThrowsExactly_names_a_derived_exception()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("name")));

        Assert.Equal(
            "ThrowsExactly failed: () => throw new ArgumentNullException(\"name\")\n  expected exactly ArgumentException, but ArgumentNullException was thrown" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public void ThrowsExactly_reports_an_unrelated_exception()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => ThrowsExactly<InvalidOperationException>(() => throw new FormatException("bad digit")));

        Assert.Equal(
            "ThrowsExactly failed: () => throw new FormatException(\"bad digit\")\n  expected InvalidOperationException\n  it threw System.FormatException: bad digit" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public void ThrowsExactly_reports_no_exception()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => ThrowsExactly<InvalidOperationException>(() => { }));

        Assert.Equal("ThrowsExactly failed: () => { }\n  expected InvalidOperationException\n  no exception was thrown" + At(line), failure.Message);
    }

    [VerifyTest]
    public async Task ThrowsExactlyAsync_returns_the_exact_exception()
    {
        var thrown = await ThrowsExactlyAsync<TimeoutException>(() => Task.FromException(new TimeoutException("slow")));

        Assert.Equal("slow", thrown.Message);
    }

    [VerifyTest]
    public async Task ThrowsExactlyAsync_names_a_derived_exception()
    {
        var line = NextLine();
        var failure = await Assert.ThrowsAsync<VerifyException>(() => ThrowsExactlyAsync<ArgumentException>(() => Task.FromException(new ArgumentNullException("name"))));

        Assert.Equal(
            "ThrowsExactlyAsync failed: () => Task.FromException(new ArgumentNullException(\"name\"))\n  expected exactly ArgumentException, but ArgumentNullException was thrown" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public async Task ThrowsExactlyAsync_reports_an_unrelated_exception()
    {
        var line = NextLine();
        var failure = await Assert.ThrowsAsync<VerifyException>(() => ThrowsExactlyAsync<TimeoutException>(() => Task.FromException(new FormatException("bad digit"))));

        Assert.Equal(
            "ThrowsExactlyAsync failed: () => Task.FromException(new FormatException(\"bad digit\"))\n  expected TimeoutException\n  it threw System.FormatException: bad digit" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public async Task ThrowsExactlyAsync_reports_no_exception()
    {
        var line = NextLine();
        var failure = await Assert.ThrowsAsync<VerifyException>(() => ThrowsExactlyAsync<TimeoutException>(() => Task.CompletedTask));

        Assert.Equal("ThrowsExactlyAsync failed: () => Task.CompletedTask\n  expected TimeoutException\n  no exception was thrown" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Single_returns_the_only_item()
    {
        List<string> names = ["a"];

        Assert.Equal("a", Single(names));
    }

    [VerifyTest]
    public void Single_reports_no_items()
    {
        List<int> numbers = [];

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Single(numbers));

        Assert.Equal("Single failed: numbers\n  expected one item, but found 0" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Single_lists_several_items()
    {
        List<string> names = ["a", "b"];

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Single(names));

        Assert.Equal("Single failed: names\n  expected one item, but found 2: [\"a\", \"b\"]" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Single_lists_the_first_ten_items()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Single(Enumerable.Range(1, 12)));

        Assert.Equal("Single failed: Enumerable.Range(1, 12)\n  expected one item, but found 12: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, …]" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Single_reports_null_items()
    {
        List<int>? numbers = null;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Single(numbers));

        Assert.Equal("Single failed: numbers\n  expected one item, but the items were null" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Single_with_a_predicate_returns_the_only_match()
    {
        List<int> numbers = [1, 2, 3];

        Assert.Equal(2, Single(numbers, n => n % 2 == 0));
    }

    [VerifyTest]
    public void Single_with_a_predicate_reports_no_match()
    {
        List<int> numbers = [1, 3];

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Single(numbers, n => n % 2 == 0));

        Assert.Equal("Single failed: numbers, n => n % 2 == 0\n  expected one match, but found 0" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Single_with_a_predicate_lists_several_matches()
    {
        List<int> numbers = [1, 2, 3, 4];

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Single(numbers, n => n % 2 == 0));

        Assert.Equal("Single failed: numbers, n => n % 2 == 0\n  expected one match, but found 2: [2, 4]" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Single_with_a_predicate_lists_the_first_ten_matches()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Single(Enumerable.Range(1, 30), n => n % 2 == 0));

        Assert.Equal(
            "Single failed: Enumerable.Range(1, 30), n => n % 2 == 0\n  expected one match, but found 15: [2, 4, 6, 8, 10, 12, 14, 16, 18, 20, …]" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public void Single_with_a_predicate_reports_null_items()
    {
        List<int>? numbers = null;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Single(numbers, n => n > 0));

        Assert.Equal("Single failed: numbers, n => n > 0\n  expected one match, but the items were null" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Is_returns_the_value_as_the_type()
    {
        object error = new ArgumentNullException("name");

        Exception typed = Is<ArgumentException>(error);

        Assert.Same(error, typed);
    }

    [VerifyTest]
    public void Is_names_the_actual_type()
    {
        object value = new List<int>();

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Is<Dictionary<string, int>>(value));

        Assert.Equal("Is failed: value\n  expected Dictionary<String, Int32>, but it was List<Int32>" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Is_reports_null()
    {
        object? value = null;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Is<string>(value));

        Assert.Equal("Is failed: value\n  expected String, but it was null" + At(line), failure.Message);
    }

    [VerifyTest]
    public void IsExactly_returns_the_value_as_the_type()
    {
        object error = new ArgumentException("name");

        ArgumentException typed = IsExactly<ArgumentException>(error);

        Assert.Same(error, typed);
    }

    [VerifyTest]
    public void IsExactly_returns_a_boxed_value_type()
    {
        object boxed = 42;

        int number = IsExactly<int>(boxed);

        Assert.Equal(42, number);
    }

    [VerifyTest]
    public void IsExactly_fails_for_a_derived_type_and_names_both_types()
    {
        object error = new ArgumentNullException("name");

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => IsExactly<ArgumentException>(error));

        Assert.Equal("IsExactly failed: error\n  expected exactly ArgumentException, but it was ArgumentNullException" + At(line), failure.Message);
    }

    [VerifyTest]
    public void IsExactly_fails_for_a_boxed_value_of_another_type()
    {
        object boxed = 42L;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => IsExactly<int>(boxed));

        Assert.Equal("IsExactly failed: boxed\n  expected exactly Int32, but it was Int64" + At(line), failure.Message);
    }

    [VerifyTest]
    public void IsExactly_reports_null()
    {
        object? value = null;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => IsExactly<string>(value));

        Assert.Equal("IsExactly failed: value\n  expected exactly String, but it was null" + At(line), failure.Message);
    }

    [VerifyTest]
    public void NotNull_returns_a_reference_typed_non_null()
    {
        string? name = "a";

        var found = NotNull(name);

        // Both lines compile without a nullable warning, which is an error in this repository.
        Assert.Equal(1, found.Length);
        Assert.Equal(1, name.Length);
    }

    [VerifyTest]
    public void NotNull_reports_a_null_reference()
    {
        string? name = null;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => NotNull(name));

        Assert.Equal("NotNull failed: name" + At(line), failure.Message);
    }

    [VerifyTest]
    public void NotNull_returns_the_value_of_a_nullable_value_type()
    {
        int? count = 3;

        int found = NotNull(count);

        Assert.Equal(3, found);
        Assert.Equal(3, count.Value);
    }

    [VerifyTest]
    public void NotNull_reports_a_nullable_value_type_without_a_value()
    {
        int? count = null;

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => NotNull(count));

        Assert.Equal("NotNull failed: count" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Fail_reports_its_message_and_the_file_name_and_line()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => Fail("no order has id 7"));

        Assert.Equal("Fail: no order has id 7" + At(line), failure.Message);
    }

    [VerifyTest]
    public void Fail_throws_inside_a_scope()
    {
        using var scope = VerifyScope.Begin();

        var failure = Assert.Throws<VerifyException>(() => Fail("stop here"));

        Assert.StartsWith("Fail: stop here\n", failure.Message);
    }

    [VerifyTest]
    public void Fail_ends_a_method_that_returns_a_value()
    {
        var failure = Assert.Throws<VerifyException>(() => Discount("unknown"));

        Assert.Equal(1, Discount("gold"));
        Assert.Equal("Fail: no discount for unknown" + At(_discountFailLine), failure.Message);
    }

    [VerifyTest]
    public void Fail_in_a_switch_expression_arm_reports_its_line()
    {
        var failure = Assert.Throws<VerifyException>(() => Rate("unknown"));

        Assert.Equal(1, Rate("gold"));
        Assert.Equal("Fail: no rate for unknown" + At(RateFailLine), failure.Message);
    }

    [VerifyTest]
    public void Fail_reports_a_file_and_line_passed_to_it()
    {
        var failure = Assert.Throws<VerifyException>(() => Fail("from a helper", "/src/Tests/OrderTests.cs", 12));

        Assert.Equal("Fail: from a helper\n  at OrderTests.cs:12", failure.Message);
    }

    [VerifyTest]
    public void Fail_without_a_file_gives_no_location()
    {
        var failure = Assert.Throws<VerifyException>(() => Fail("nowhere", "", 0));

        Assert.Equal("Fail: nowhere", failure.Message);
    }

    private static int NextLine([CallerLineNumber] int line = 0) => line + 1;

    private static string At(int line) => $"\n  at VerifySyntaxSpecs.cs:{line}";

    private static int _discountFailLine;

    private static int Discount(string code)
    {
        if (code == "gold")
        {
            return 1;
        }

        _discountFailLine = NextLine();
        throw Fail($"no discount for {code}");
    }

    private static readonly int RateFailLine = NextLine();
    private static int Rate(string code) => code switch { "gold" => 1, _ => throw Fail("no rate for " + code) };

    [VerifyTest]
    public void VerifyEquivalent_without_the_generator_passes_for_equal_records()
    {
        VerifyEquivalent(new Point(1, 2), new Point(1, 2));
    }

    [VerifyTest]
    public void VerifyEquivalent_without_the_generator_compares_with_Equals()
    {
        var actual = new Point(1, 2);

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, new Point(1, 3)));

        Assert.Equal(
            "VerifyEquivalent failed: actual is not equivalent to new Point(1, 3)\n" +
            "  expected Point { X = 1, Y = 3 }, found Point { X = 1, Y = 2 }\n" +
            "  compared with Equals, because the VerificationGlue generator did not run" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public void VerifyEquivalent_with_options_without_the_generator_does_not_run_them_and_compares_with_Equals()
    {
        var actual = new Point(1, 2);

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, new Point(1, 3), options => throw new InvalidOperationException("ran")));

        Assert.Equal(
            "VerifyEquivalent failed: actual is not equivalent to new Point(1, 3)\n" +
            "  expected Point { X = 1, Y = 3 }, found Point { X = 1, Y = 2 }\n" +
            "  compared with Equals, because the VerificationGlue generator did not run" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public void VerifyEquivalent_of_two_types_without_the_generator_compares_with_Equals_and_does_not_run_the_options()
    {
        var actual = new Point(1, 2);

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, new { X = 1, Y = 2 }, options => throw new InvalidOperationException("ran")));
        var scope = VerifyScope.Begin();
        CheckEquivalent(actual, new { X = 1, Y = 2 });

        Assert.Equal(
            "VerifyEquivalent failed: actual is not equivalent to new { X = 1, Y = 2 }\n" +
            "  expected { X = 1, Y = 2 }, found Point { X = 1, Y = 2 }\n" +
            "  compared with Equals, because the VerificationGlue generator did not run" + At(line),
            failure.Message);
        Assert.Equal(
            "1 check failed\n\nCheckEquivalent failed: actual is not equivalent to new { X = 1, Y = 2 }\n" +
            "  expected { X = 1, Y = 2 }, found Point { X = 1, Y = 2 }\n" +
            "  compared with Equals, because the VerificationGlue generator did not run" + At(line + 2),
            Assert.Throws<VerifyException>(scope.Dispose).Message);
    }

    [VerifyTest]
    public void VerifyEquivalent_of_two_types_that_convert_without_the_generator_compares_with_object_Equals()
    {
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(1, 1L));

        Assert.Equal(
            "VerifyEquivalent failed: 1 is not equivalent to 1L\n" +
            "  expected 1, found 1\n" +
            "  compared with Equals, because the VerificationGlue generator did not run" + At(line),
            failure.Message);
        VerifyEquivalent(1L, 1L);
    }

    private sealed record Point(int X, int Y);

    private sealed class Noisy : IFormattable
    {
        public int Formats;

        public bool Ready => false;

        public override string ToString() => ToString(null, null);

        public string ToString(string? format, IFormatProvider? formatProvider)
        {
            Formats++;
            throw new FormatException("noisy");
        }
    }
}
