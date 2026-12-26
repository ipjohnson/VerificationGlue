using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

/// <summary>
/// The first set of fluent checks of docs/design/fluent-checks.md. This project does not run the
/// generator, so each failure here has its values, file and line from the check alone.
/// <see cref="Fails"/> checks that every failure names this file and the line of its call.
/// </summary>
public class FluentCheckSpecs
{
    [VerifyTest]
    public void A_failed_check_gives_the_check_section_as_its_message()
    {
        var total = 27m;

        var (failure, line) = FailsWithLine(() => total.Should().Be(30, "a refund restores the {0}", "total"));

        Assert.Equal(
            "check     total.Should().Be(30)\n" +
            $"at        FluentCheckSpecs.cs:{line}\n" +
            "actual    total = 27\n" +
            "expected  30\n" +
            "because   a refund restores the total\n" +
            "detail    3 less than expected",
            failure.Message);
        Assert.IsAssignableFrom<IAssertionException>(failure);
        var check = failure.Check!;
        Assert.Equal("total.Should().Be(30)", check.Text);
        Assert.Equal("total", check.SubjectText);
        Assert.Equal("27", check.Actual);
        Assert.Equal("30", check.Expected);
        Assert.Equal("a refund restores the total", check.Because);
        Assert.Equal(["3 less than expected"], check.Detail);
    }

    [VerifyTest]
    public void A_reason_whose_arguments_do_not_fit_is_shown_as_written()
    {
        var count = 2;

        var check = Fails(() => count.Should().Be(3, "the {0} {1} lines", "two"));

        Assert.Equal("the {0} {1} lines", check.Because);
    }

    [VerifyTest]
    public void A_check_with_no_reason_has_no_because_line()
    {
        var count = 2;

        var failure = FailureOf(() => count.Should().Be(3));

        Assert.Null(failure.Check!.Because);
        Assert.DoesNotContain("because", failure.Message);
    }

    [VerifyTest]
    public void A_check_inside_a_helper_call_names_the_line_that_called_the_helper()
    {
        var count = 2;

        using (VerifyHelperCall.Enter("/src/Tests/Steps.cs", 41))
        {
            var check = Fails(() => count.Should().Be(3));

            Assert.Equal(["1 less than expected", "called from /src/Tests/Steps.cs:41"], check.Detail);
        }
    }

    [VerifyTest]
    public void Failed_checks_inside_a_scope_are_recorded_and_reported_together_when_it_ends()
    {
        var total = 27m;
        var name = "order-7";
        var reached = false;

        var scope = VerifyScope.Begin();
        var line = NextLine();
        total.Should().Be(30);
        name.Should().StartWith("invoice");
        reached = true;
        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.True(reached);
        Assert.Equal(2, failure.Failures.Count);
        AssertBothValues(failure.Failures[0], line);
        AssertBothValues(failure.Failures[1], line + 1);
        Assert.Equal(
            "2 checks failed\n\n" +
            "check     total.Should().Be(30)\n" +
            $"at        FluentCheckSpecs.cs:{line}\n" +
            "actual    total = 27\n" +
            "expected  30\n" +
            "detail    3 less than expected\n\n" +
            "check     name.Should().StartWith(\"invoice\")\n" +
            $"at        FluentCheckSpecs.cs:{line + 1}\n" +
            "actual    name = \"order-7\"\n" +
            "expected  starts with \"invoice\"",
            failure.Message);
    }

    [VerifyTest]
    public Task A_check_with_no_scope_throws() => OutsideTheRunnersScope(() =>
    {
        var count = 2;
        var reached = false;

        var failure = Assert.Throws<VerifyException>(() =>
        {
            count.Should().Be(3);
            reached = true;
        });

        Assert.False(reached);
        Assert.Equal("count.Should().Be(3)", failure.Check!.Text);
        Assert.Null(VerifyScope.Current);
    });

    [VerifyTest]
    public void An_inner_scope_reports_its_own_checks_and_restores_the_outer_scope()
    {
        var count = 2;
        var outer = VerifyScope.Begin();
        var inner = VerifyScope.Begin();
        count.Should().Be(3);

        var failure = Assert.Throws<VerifyException>(inner.Dispose);

        Assert.Equal("count.Should().Be(3)", Assert.Single(failure.Failures).Check!.Text);
        Assert.Same(outer, VerifyScope.Current);
        Assert.Empty(outer.Failures);
        count.Should().Be(4);
        Assert.Equal("count.Should().Be(4)", Assert.Single(outer.Failures).Check!.Text);
        Assert.Throws<VerifyException>(outer.Dispose);
    }

    [VerifyTest]
    public void A_failed_check_inside_a_scope_continues_the_chain_on_the_same_subject()
    {
        object shape = new List<int> { 1, 2 };
        int[] lines = [10, 25];

        var failures = Recorded(() =>
        {
            var typed = shape.Should().BeOfType<string>();
            Assert.Null(typed.Which);
            typed.And.NotBeNull();
            var single = lines.Should().ContainSingle();
            Assert.Equal(0, single.Which);
            single.And.HaveCount(3);
        });

        Assert.Equal(["shape.Should().BeOfType<String>()", "lines.Should().ContainSingle()", "lines.Should().HaveCount(3)"], failures.Select(failure => failure.Check!.Text));
    }

    [VerifyTest]
    public async Task A_failed_Throw_inside_a_scope_records_one_failure_and_skips_the_checks_of_its_exception()
    {
        Action nothing = () => { };
        Action none = null!;
        Func<Task> quiet = () => Task.CompletedTask;

        var failures = Recorded(() =>
        {
            var thrown = nothing.Should().Throw<FormatException>().WithMessage("bad*").WithInnerException<ArgumentException>().WithMessage("*");
            Assert.Null(thrown.Which);
            none.Should().Throw<FormatException>().WithMessage("bad*");
            none.Should().NotThrow();
        });
        var awaited = await RecordedAsync(() => quiet.Should().ThrowAsync<FormatException>().WithMessage("bad*"));

        Assert.Equal(["nothing.Should().Throw<FormatException>()", "none.Should().Throw<FormatException>()", "none.Should().NotThrow()"], failures.Select(failure => failure.Check!.Text));
        Assert.Equal(("null", "FormatException"), Values(failures[1].Check!));
        Assert.Equal("quiet.Should().ThrowAsync<FormatException>()", Assert.Single(awaited).Check!.Text);
    }

    [VerifyTest]
    public void A_passed_check_continues_the_chain_with_And()
    {
        var name = "order-7";

        name.Should().StartWith("order").And.HaveLength(7).And.EndWith("7");
        7.Should().BePositive().And.BeLessThan(10);
    }

    // Any type.

    [VerifyTest]
    public void The_checks_of_any_type_pass()
    {
        var point = new Point(1, 2);
        var same = point;
        Point? none = null;
        object shape = new List<int>();

        point.Should().Be(new Point(1, 2)).And.NotBe(new Point(2, 2)).And.NotBeNull().And.BeSameAs(same).And.NotBeSameAs(new Point(1, 2));
        none.Should().BeNull();
        shape.Should().BeOfType<List<int>>().Which.Should().BeEmpty();
        shape.Should().BeAssignableTo<IEnumerable<int>>().Which.Should().HaveCount(0);
    }

    [VerifyTest]
    public void Be_gives_the_value_and_the_argument()
    {
        var point = new Point(1, 2);

        var check = Fails(() => point.Should().Be(new Point(1, 3)));

        Assert.Equal("point.Should().Be(Point { X = 1, Y = 3 })", check.Text);
        Assert.Equal("point", check.SubjectText);
        Assert.Equal("Point { X = 1, Y = 2 }", check.Actual);
        Assert.Equal("Point { X = 1, Y = 3 }", check.Expected);
    }

    [VerifyTest]
    public void NotBe_gives_the_value_it_must_not_equal()
    {
        var point = new Point(1, 2);

        var check = Fails(() => point.Should().NotBe(new Point(1, 2)));

        Assert.Equal("Point { X = 1, Y = 2 }", check.Actual);
        Assert.Equal("not Point { X = 1, Y = 2 }", check.Expected);
    }

    [VerifyTest]
    public void BeNull_and_NotBeNull_give_null_and_not_null()
    {
        Point? none = null;
        var point = new Point(1, 2);

        var notNull = Fails(() => point.Should().BeNull());
        var isNull = Fails(() => none.Should().NotBeNull());

        Assert.Equal(("Point { X = 1, Y = 2 }", "null"), (notNull.Actual, notNull.Expected));
        Assert.Equal(("null", "not null"), (isNull.Actual, isNull.Expected));
    }

    [VerifyTest]
    public void BeSameAs_and_NotBeSameAs_give_both_instances()
    {
        var point = new Point(1, 2);
        var same = point;

        var other = Fails(() => point.Should().BeSameAs(new Point(1, 2)));
        var sameOne = Fails(() => point.Should().NotBeSameAs(same));

        Assert.Equal("the same instance as Point { X = 1, Y = 2 }", other.Expected);
        Assert.Equal("another instance than Point { X = 1, Y = 2 }", sameOne.Expected);
        Assert.Equal("Point { X = 1, Y = 2 }", sameOne.Actual);
    }

    [VerifyTest]
    public void NotBeSameAs_fails_when_both_are_null()
    {
        Point? none = null;

        var check = Fails(() => none.Should().NotBeSameAs(null));

        Assert.Equal(("null", "another instance than null"), Values(check));
    }

    [VerifyTest]
    public void BeOfType_gives_the_run_time_type_and_the_expected_type()
    {
        object shape = new List<int>();
        object error = new ArgumentNullException("name");

        var check = Fails(() => shape.Should().BeOfType<Dictionary<string, int>>());
        var derived = Fails(() => error.Should().BeOfType<ArgumentException>());

        Assert.Equal("shape.Should().BeOfType<Dictionary<String, Int32>>()", check.Text);
        Assert.Null(check.SubjectText);
        Assert.Equal("List<Int32>", check.Actual);
        Assert.Equal("Dictionary<String, Int32>", check.Expected);
        Assert.Equal("ArgumentNullException", derived.Actual);
    }

    [VerifyTest]
    public void BeAssignableTo_gives_the_run_time_type_and_the_expected_type()
    {
        object? shape = null;

        var check = Fails(() => shape.Should().BeAssignableTo<IDisposable>());

        Assert.Equal("null", check.Actual);
        Assert.Equal("IDisposable", check.Expected);
    }

    // bool.

    [VerifyTest]
    public void The_checks_of_a_bool_pass()
    {
        var ready = true;
        bool? done = false;

        ready.Should().BeTrue().And.Be(true);
        done.Should().BeFalse().And.Be(false);
    }

    [VerifyTest]
    public void The_checks_of_a_bool_give_the_value_and_the_expected_value()
    {
        var ready = false;
        bool? done = null;

        var isFalse = Fails(() => ready.Should().BeTrue());
        var isNull = Fails(() => done.Should().BeFalse());
        var be = Fails(() => ready.Should().Be(true));

        Assert.Equal(("ready", "false", "true"), (isFalse.SubjectText, isFalse.Actual, isFalse.Expected));
        Assert.Equal(("null", "false"), (isNull.Actual, isNull.Expected));
        Assert.Equal("ready.Should().Be(true)", be.Text);
    }

    [VerifyTest]
    public void The_null_checks_of_a_nullable_bool_pass()
    {
        bool? flag = null;
        bool? done = true;

        flag.Should().BeNull().And.NotHaveValue().And.Be(null);
        done.Should().NotBeNull().And.HaveValue().And.BeTrue();
    }

    [VerifyTest]
    public void The_null_checks_of_a_nullable_bool_give_null_or_the_value()
    {
        bool? flag = null;
        bool? done = false;

        var beNull = Fails(() => done.Should().BeNull());
        var notBeNull = Fails(() => flag.Should().NotBeNull());
        var haveValue = Fails(() => flag.Should().HaveValue());
        var notHaveValue = Fails(() => done.Should().NotHaveValue());
        var beTrue = Fails(() => flag.Should().BeTrue());

        Assert.Equal(("done.Should().BeNull()", "false", "null"), (beNull.Text, beNull.Actual, beNull.Expected));
        Assert.Equal(("flag.Should().NotBeNull()", "null", "not null"), (notBeNull.Text, notBeNull.Actual, notBeNull.Expected));
        Assert.Equal(("flag.Should().HaveValue()", "null", "a value"), (haveValue.Text, haveValue.Actual, haveValue.Expected));
        Assert.Equal(("done.Should().NotHaveValue()", "false", "null"), (notHaveValue.Text, notHaveValue.Actual, notHaveValue.Expected));
        Assert.Equal(("null", "true"), Values(beTrue));
    }

    // Numbers.

    [VerifyTest]
    public void The_checks_of_each_number_type_pass()
    {
        3.Should().Be(3).And.NotBe(4).And.BeGreaterThan(2).And.BeGreaterThanOrEqualTo(3).And.BeLessThan(4).And.BeLessThanOrEqualTo(3).And.BeInRange(1, 5).And.BePositive();
        (-3L).Should().BeNegative();
        ((short)3).Should().Be(3);
        ((byte)3).Should().Be(3);
        ((sbyte)-3).Should().BeNegative();
        ((ushort)3).Should().Be(3);
        3u.Should().Be(3u);
        3ul.Should().Be(3ul);
        3.5f.Should().Be(3.5f);
        3.5d.Should().Be(3.5d);
        3.5m.Should().Be(3.5m);
    }

    [VerifyTest]
    public void Be_on_a_number_gives_the_difference()
    {
        var count = 7;
        var price = 2.5m;
        var small = (byte)3;

        var more = Fails(() => count.Should().Be(5));
        var less = Fails(() => price.Should().Be(3m));
        var unsigned = Fails(() => small.Should().Be(5));

        Assert.Equal(("7", "5", "2 more than expected"), (more.Actual, more.Expected, more.Detail.Single()));
        Assert.Equal(("2.5", "3", "0.5 less than expected"), (less.Actual, less.Expected, less.Detail.Single()));
        Assert.Equal("2 less than expected", unsigned.Detail.Single());
    }

    [VerifyTest]
    public void Be_on_a_number_gives_no_difference_that_does_not_fit_the_type()
    {
        var low = int.MinValue;

        var check = Fails(() => low.Should().Be(int.MaxValue));

        Assert.Empty(check.Detail);
    }

    [VerifyTest]
    public void The_comparisons_give_the_relation()
    {
        var count = 3;

        Assert.Equal("greater than 3", Fails(() => count.Should().BeGreaterThan(3)).Expected);
        Assert.Equal("greater than or equal to 4", Fails(() => count.Should().BeGreaterThanOrEqualTo(4)).Expected);
        Assert.Equal("less than 3", Fails(() => count.Should().BeLessThan(3)).Expected);
        Assert.Equal("less than or equal to 2", Fails(() => count.Should().BeLessThanOrEqualTo(2)).Expected);
        Assert.Equal("between 4 and 9", Fails(() => count.Should().BeInRange(4, 9)).Expected);
        Assert.Equal("less than 0", Fails(() => count.Should().BeNegative()).Expected);
        Assert.Equal("not 3", Fails(() => count.Should().NotBe(3)).Expected);
        var debt = -count;
        var positive = Fails(() => debt.Should().BePositive());
        Assert.Equal(("debt", "-3", "greater than 0"), (positive.SubjectText, positive.Actual, positive.Expected));
        Assert.Equal("count.Should().BeInRange(4, 9)", Fails(() => count.Should().BeInRange(4, 9)).Text);
    }

    [VerifyTest]
    public void A_comparison_of_not_a_number_fails()
    {
        var ratio = double.NaN;

        var check = Fails(() => ratio.Should().BeGreaterThan(0));

        Assert.Equal("NaN", check.Actual);
    }

    [VerifyTest]
    public void BeApproximately_passes_within_the_precision()
    {
        0.1d.Should().BeApproximately(0.10001d, 0.001d);
        0.1f.Should().BeApproximately(0.10001f, 0.001f);
        29.995m.Should().BeApproximately(30m, 0.01m);
        double? measured = 1.0;
        measured.Should().BeApproximately(1.001, 0.01);
    }

    [VerifyTest]
    public void BeApproximately_gives_the_value_the_precision_and_the_difference()
    {
        var total = 29.5m;
        double? missing = null;

        var check = Fails(() => total.Should().BeApproximately(30m, 0.01m));
        var none = Fails(() => missing.Should().BeApproximately(1.0, 0.5));

        Assert.Equal("total.Should().BeApproximately(30, 0.01)", check.Text);
        Assert.Equal(("29.5", "30 within 0.01", "differs by 0.5"), (check.Actual, check.Expected, check.Detail.Single()));
        Assert.Equal("null", none.Actual);
        Assert.Throws<ArgumentOutOfRangeException>(() => total.Should().BeApproximately(30m, -1m));
    }

    [VerifyTest]
    public void BeApproximately_passes_for_an_equal_infinity_and_rejects_an_expected_NaN()
    {
        var infinity = double.PositiveInfinity;
        var rate = 0.2f;

        infinity.Should().BeApproximately(double.PositiveInfinity, 0.1);
        var other = Fails(() => infinity.Should().BeApproximately(double.NegativeInfinity, 0.1));

        Assert.Equal("-Infinity within 0.1", other.Expected);
        Assert.Throws<ArgumentException>("expected", () => infinity.Should().BeApproximately(double.NaN, 0.1));
        Assert.Throws<ArgumentException>("expected", () => rate.Should().BeApproximately(float.NaN, 0.1f));
    }

    [VerifyTest]
    public void The_difference_of_two_doubles_leaves_out_the_error_of_the_subtraction()
    {
        var rate = 0.205;
        var ratio = 0.3f;

        var approximately = Fails(() => rate.Should().BeApproximately(0.2, 0.001));
        var be = Fails(() => ratio.Should().Be(0.1f));

        Assert.Equal("differs by 0.005", approximately.Detail.Single());
        Assert.Equal("0.2 more than expected", be.Detail.Single());
    }

    [VerifyTest]
    public void The_checks_of_a_nullable_number_pass()
    {
        int? count = 3;
        decimal? none = null;

        count.Should().HaveValue().And.Be(3).And.NotBe(null).And.BeGreaterThan(2).And.BeGreaterThanOrEqualTo(3).And.BeLessThan(4).And.BeLessThanOrEqualTo(3).And.BeInRange(1, 3).And.BePositive();
        none.Should().NotHaveValue().And.Be(null);
        ((long?)-1).Should().BeNegative();
    }

    [VerifyTest]
    public void The_checks_of_a_nullable_number_give_null_when_it_has_no_value()
    {
        int? count = null;
        int? three = 3;

        var noValue = Fails(() => count.Should().HaveValue());
        var hasValue = Fails(() => three.Should().NotHaveValue());
        var compared = Fails(() => count.Should().BeGreaterThan(0));
        var be = Fails(() => count.Should().Be(3));

        Assert.Equal(("null", "a value"), (noValue.Actual, noValue.Expected));
        Assert.Equal(("3", "null"), (hasValue.Actual, hasValue.Expected));
        Assert.Equal(("null", "greater than 0"), (compared.Actual, compared.Expected));
        Assert.Equal(("null", "3"), (be.Actual, be.Expected));
        Assert.Empty(be.Detail);
    }

    [VerifyTest]
    public void BeNull_and_NotBeNull_on_a_nullable_number_pass()
    {
        int? count = null;
        long? total = null;
        long? three = 3;

        count.Should().BeNull().And.NotHaveValue();
        total.Should().BeNull();
        three.Should().NotBeNull().And.HaveValue().And.Be(3);
    }

    [VerifyTest]
    public void BeNull_and_NotBeNull_on_a_nullable_number_give_their_own_names()
    {
        int? count = null;
        long? three = 3;

        var notBeNull = Fails(() => count.Should().NotBeNull());
        var beNull = Fails(() => three.Should().BeNull());

        Assert.Equal(("count.Should().NotBeNull()", "null", "not null"), (notBeNull.Text, notBeNull.Actual, notBeNull.Expected));
        Assert.Equal(("three.Should().BeNull()", "3", "null"), (beNull.Text, beNull.Actual, beNull.Expected));
    }

    [VerifyTest]
    public void A_passing_null_check_of_a_nullable_number_or_bool_allocates_nothing()
    {
        Assert.Equal(0, Allocated(static () =>
        {
            int? count = null;
            long? three = 3;
            bool? flag = null;
            bool? done = true;

            count.Should().BeNull().And.NotHaveValue();
            three.Should().NotBeNull().And.HaveValue().And.Be(3);
            flag.Should().BeNull().And.NotHaveValue().And.Be(null);
            done.Should().NotBeNull().And.HaveValue().And.BeTrue().And.Be(true);
            true.Should().BeTrue().And.Be(true);
        }));
    }

    // Comparable values.

    [VerifyTest]
    public void The_ordering_checks_of_a_comparable_type_pass()
    {
        var day = new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);

        DateTimeOffset.UtcNow.Should().BeGreaterThan(DateTimeOffset.MinValue);
        TimeSpan.FromSeconds(2).Should().BeLessThan(TimeSpan.FromSeconds(3));
        day.Should().BeGreaterThan(day.AddDays(-1)).And.BeGreaterThanOrEqualTo(day).And.BeLessThan(day.AddDays(1)).And.BeLessThanOrEqualTo(day).And.BeInRange(day, day).And.Be(day);
        new DateOnly(2026, 12, 4).Should().BeInRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        new TimeOnly(9, 30).Should().BeLessThanOrEqualTo(new TimeOnly(17, 0));
        new Guid("00000000-0000-0000-0000-000000000002").Should().BeGreaterThan(new Guid("00000000-0000-0000-0000-000000000001"));
        new Version(1, 2).Should().BeGreaterThanOrEqualTo(new Version(1, 0)).And.NotBeNull();
        'b'.Should().BeInRange('a', 'c');
    }

    [VerifyTest]
    public void The_ordering_checks_of_a_nullable_comparable_type_pass()
    {
        DateTimeOffset? placed = new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);
        TimeSpan? wait = TimeSpan.FromSeconds(2);

        placed.Should().BeGreaterThan(DateTimeOffset.MinValue).And.BeGreaterThanOrEqualTo(placed.Value).And.BeLessThan(DateTimeOffset.MaxValue).And.BeLessThanOrEqualTo(placed.Value).And.BeInRange(placed.Value, placed.Value).And.NotBeNull();
        wait.Should().BeGreaterThan(TimeSpan.Zero).And.BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(2)).And.BeLessThan(TimeSpan.FromSeconds(3)).And.BeLessThanOrEqualTo(TimeSpan.FromSeconds(2)).And.BeInRange(TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }

    [VerifyTest]
    public void The_ordering_checks_of_a_comparable_type_give_the_value_and_the_relation()
    {
        var wait = TimeSpan.FromSeconds(2);
        var day = new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);
        var low = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var high = new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);

        var greater = Fails(() => wait.Should().BeGreaterThan(TimeSpan.FromSeconds(2), "the queue is slow"));
        var range = Fails(() => day.Should().BeInRange(low, high));

        Assert.Equal(("wait.Should().BeGreaterThan(00:00:02)", "00:00:02", "greater than 00:00:02", "the queue is slow"), (greater.Text, greater.Actual, greater.Expected, greater.Because));
        Assert.Equal("greater than or equal to 00:00:03", Fails(() => wait.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(3))).Expected);
        Assert.Equal("less than 00:00:02", Fails(() => wait.Should().BeLessThan(TimeSpan.FromSeconds(2))).Expected);
        Assert.Equal("less than or equal to 00:00:01", Fails(() => wait.Should().BeLessThanOrEqualTo(TimeSpan.FromSeconds(1))).Expected);
        Assert.Equal("day.Should().BeInRange(12/01/2026 00:00:00, 12/02/2026 00:00:00)", range.Text);
        Assert.Equal(("12/04/2026 00:00:00", "between 12/01/2026 00:00:00 and 12/02/2026 00:00:00"), Values(range));
        Assert.Empty(range.Detail);
        Assert.Equal(("1.0", "greater than 1.2"), Values(Fails(() => new Version(1, 0).Should().BeGreaterThan(new Version(1, 2)))));
    }

    [VerifyTest]
    public void The_ordering_checks_of_a_null_comparable_subject_fail()
    {
        DateTimeOffset? placed = null;
        TimeSpan? wait = null;
        Version? version = null;
        var bound = new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);

        var checks = new (Action Check, string Expected)[]
        {
            (() => placed.Should().BeGreaterThan(DateTimeOffset.MinValue), "greater than " + DateTimeOffset.MinValue.ToString(null, CultureInfo.InvariantCulture)),
            (() => placed.Should().BeGreaterThanOrEqualTo(bound), "greater than or equal to 12/04/2026 00:00:00 +00:00"),
            (() => placed.Should().BeLessThan(bound), "less than 12/04/2026 00:00:00 +00:00"),
            (() => placed.Should().BeLessThanOrEqualTo(bound), "less than or equal to 12/04/2026 00:00:00 +00:00"),
            (() => placed.Should().BeInRange(bound, bound), "between 12/04/2026 00:00:00 +00:00 and 12/04/2026 00:00:00 +00:00"),
            (() => wait.Should().BeGreaterThan(TimeSpan.Zero), "greater than 00:00:00"),
            (() => wait.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero), "greater than or equal to 00:00:00"),
            (() => wait.Should().BeLessThan(TimeSpan.MaxValue), "less than " + TimeSpan.MaxValue.ToString(null, CultureInfo.InvariantCulture)),
            (() => wait.Should().BeLessThanOrEqualTo(TimeSpan.Zero), "less than or equal to 00:00:00"),
            (() => wait.Should().BeInRange(TimeSpan.MinValue, TimeSpan.MaxValue), "between " + TimeSpan.MinValue.ToString(null, CultureInfo.InvariantCulture) + " and " + TimeSpan.MaxValue.ToString(null, CultureInfo.InvariantCulture)),
            (() => version.Should().BeLessThan(new Version(1, 0)), "less than 1.0"),
            (() => version.Should().BeInRange(new Version(1, 0), new Version(2, 0)), "between 1.0 and 2.0"),
        };

        foreach (var (check, expected) in checks)
        {
            var failure = Assert.Single(Recorded(check)).Check!;
            Assert.Equal(("null", expected), Values(failure));
        }
    }

    [VerifyTest]
    public void A_passing_ordering_check_allocates_nothing()
    {
        Assert.Equal(0, Allocated(static () =>
        {
            var day = new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);
            DateTimeOffset? placed = new DateTimeOffset(day);
            TimeSpan? wait = TimeSpan.FromSeconds(2);

            day.Should().BeGreaterThan(DateTime.MinValue).And.BeGreaterThanOrEqualTo(day).And.BeLessThan(DateTime.MaxValue).And.BeLessThanOrEqualTo(day).And.BeInRange(day, day);
            TimeSpan.FromSeconds(2).Should().BeLessThan(TimeSpan.FromSeconds(3));
            placed.Should().BeGreaterThan(DateTimeOffset.MinValue).And.BeInRange(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
            wait.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero).And.BeLessThanOrEqualTo(TimeSpan.MaxValue).And.BeLessThan(TimeSpan.MaxValue);
        }));
    }

    // Strings.

    [VerifyTest]
    public void The_checks_of_a_string_pass()
    {
        var name = "order-7";
        string? none = null;
        var empty = "";

        name.Should().Be("order-7").And.NotBe("order-8").And.NotBeNull().And.NotBeEmpty().And.NotBeNullOrEmpty().And.NotBeNullOrWhiteSpace()
            .And.StartWith("order").And.EndWith("-7").And.Contain("der").And.NotContain("x").And.HaveLength(7);
        none.Should().BeNull().And.BeNullOrEmpty().And.BeNullOrWhiteSpace().And.NotContain("x");
        empty.Should().BeEmpty().And.BeNullOrEmpty();
        " ".Should().BeNullOrWhiteSpace();
    }

    [VerifyTest]
    public void Be_on_a_string_gives_the_first_index_that_differs()
    {
        var name = "order-7";

        var differs = Fails(() => name.Should().Be("order-8"));
        var shorter = Fails(() => name.Should().Be("order-71"));
        var longer = Fails(() => name.Should().Be("order"));

        Assert.Equal("name.Should().Be(\"order-8\")", differs.Text);
        Assert.Equal(("\"order-7\"", "\"order-8\""), (differs.Actual, differs.Expected));
        Assert.Equal("first difference at index 6: '7' in actual, '8' in expected", differs.Detail.Single());
        Assert.Equal("actual ends at index 7, where expected has '1'", shorter.Detail.Single());
        Assert.Equal("expected ends at index 5, where actual has '-'", longer.Detail.Single());
    }

    [VerifyTest]
    public void The_checks_of_a_string_give_the_quoted_value_and_the_argument()
    {
        var name = "order-7";
        string? none = null;
        var blank = " ";

        Assert.Equal("not \"order-7\"", Fails(() => name.Should().NotBe("order-7")).Expected);
        Assert.Equal(("\"order-7\"", "null"), Values(Fails(() => name.Should().BeNull())));
        Assert.Equal(("null", "not null"), Values(Fails(() => none.Should().NotBeNull())));
        Assert.Equal(("\"order-7\"", "\"\""), Values(Fails(() => name.Should().BeEmpty())));
        Assert.Equal(("null", "not empty"), Values(Fails(() => none.Should().NotBeEmpty())));
        Assert.Equal("null or empty", Fails(() => name.Should().BeNullOrEmpty()).Expected);
        Assert.Equal("not null or empty", Fails(() => none.Should().NotBeNullOrEmpty()).Expected);
        Assert.Equal("null or white space", Fails(() => name.Should().BeNullOrWhiteSpace()).Expected);
        Assert.Equal(("\" \"", "not null or white space"), Values(Fails(() => blank.Should().NotBeNullOrWhiteSpace())));
        Assert.Equal("starts with \"item\"", Fails(() => name.Should().StartWith("item")).Expected);
        Assert.Equal("ends with \"-8\"", Fails(() => name.Should().EndWith("-8")).Expected);
        Assert.Equal(("null", "contains \"x\""), Values(Fails(() => none.Should().Contain("x"))));
        var notContain = Fails(() => name.Should().NotContain("-"));
        Assert.Equal(("does not contain \"-\"", "found at index 5"), (notContain.Expected, notContain.Detail.Single()));
        var length = Fails(() => name.Should().HaveLength(5));
        Assert.Equal(("\"order-7\"", "length 5", "length 7"), (length.Actual, length.Expected, length.Detail.Single()));
        Assert.Throws<ArgumentNullException>(() => name.Should().Contain(null!));
    }

    [VerifyTest]
    public void Contain_and_NotContain_reject_the_empty_string()
    {
        var name = "order-7";

        Assert.Throws<ArgumentException>("expected", () => name.Should().Contain(""));
        Assert.Throws<ArgumentException>("unexpected", () => name.Should().NotContain(""));
    }

    // Collections.

    [VerifyTest]
    public void The_checks_of_each_collection_type_pass()
    {
        int[] array = [1, 2, 3];
        List<int> list = [1, 2, 3];
        IList<int> ilist = list;
        IReadOnlyList<int> readOnlyList = list;
        ICollection<int> collection = list;
        IReadOnlyCollection<int> readOnlyCollection = list;
        var lazy = Enumerable.Range(1, 3).Select(number => number);
        int[]? none = null;

        array.Should().HaveCount(3).And.NotBeEmpty().And.Contain(2).And.NotContain(4).And.Equal([1, 2, 3]).And.NotBeNull();
        list.Should().HaveCount(3);
        ilist.Should().Contain(3);
        readOnlyList.Should().Equal(new[] { 1, 2, 3 });
        collection.Should().NotContain(5);
        readOnlyCollection.Should().NotBeEmpty();
        lazy.Should().Equal([1, 2, 3]);
        none.Should().BeNull();
        Array.Empty<string>().Should().BeEmpty();
        new[] { "only" }.Should().ContainSingle().Which.Should().Be("only");
    }

    [VerifyTest]
    public void A_sequence_type_with_no_overload_of_its_own_gets_the_collection_checks()
    {
        string[] names = ["b", "a"];

        names.Order(StringComparer.Ordinal).Should().Equal(["a", "b"]);
        new HashSet<string> { "a" }.Should().Contain("a");
        new ConcurrentQueue<int>([1]).Should().Contain(1);
        new Shelf().Should().Equal(["tea", "jam"]);

        var check = Fails(() => names.OrderBy(name => name, StringComparer.Ordinal).Should().Equal(["b", "a"]));
        Assert.Equal(("[\"a\", \"b\"]", "[\"b\", \"a\"]"), Values(check));
    }

    [VerifyTest]
    public void A_lazy_sequence_runs_once_for_a_check_and_its_failure()
    {
        var runs = 0;
        IEnumerable<int> Numbers()
        {
            for (var number = 1; number <= 3; number++)
            {
                runs++;
                yield return number;
            }
        }

        var lazy = Numbers();

        var check = Fails(() => lazy.Should().HaveCount(2));

        Assert.Equal(3, runs);
        Assert.Equal("[1, 2, 3]", check.Actual);
    }

    [VerifyTest]
    public void The_checks_of_a_collection_give_the_items_and_the_argument()
    {
        List<int> lines = [10, 20];
        List<int>? none = null;
        List<int> empty = [];

        var count = Fails(() => lines.Should().HaveCount(3));
        Assert.Equal("lines.Should().HaveCount(3)", count.Text);
        Assert.Equal(("lines", "[10, 20]", "count 3", "count 2"), (count.SubjectText, count.Actual, count.Expected, count.Detail.Single()));
        Assert.Equal(("[10, 20]", "empty"), Values(Fails(() => lines.Should().BeEmpty())));
        Assert.Equal(("[]", "not empty"), Values(Fails(() => empty.Should().NotBeEmpty())));
        Assert.Equal(("null", "not empty"), Values(Fails(() => none.Should().NotBeEmpty())));
        Assert.Equal(("[10, 20]", "contains 30"), Values(Fails(() => lines.Should().Contain(30))));
        var notContain = Fails(() => lines.Should().NotContain(20));
        Assert.Equal(("does not contain 20", "found at index 1"), (notContain.Expected, notContain.Detail.Single()));
        var single = Fails(() => lines.Should().ContainSingle());
        Assert.Equal(("one item", "count 2"), (single.Expected, single.Detail.Single()));
        Assert.Equal(("[10, 20]", "null"), Values(Fails(() => lines.Should().BeNull())));
        Assert.Equal(("null", "not null"), Values(Fails(() => none.Should().NotBeNull())));
    }

    [VerifyTest]
    public void BeSameAs_and_NotBeSameAs_on_a_collection_pass_and_keep_the_collection_checks()
    {
        var collection = new ShelfList { "tea" };
        IShelfList returned = collection;
        List<int> lines = [10, 20];
        List<int>? none = null;

        returned.Should().BeSameAs(collection).And.NotBeSameAs(new ShelfList { "tea" }).And.ContainSingle();
        lines.Should().BeSameAs(lines).And.NotBeSameAs([10, 20]).And.HaveCount(2);
        none.Should().BeSameAs(null).And.NotBeSameAs(lines);
    }

    [VerifyTest]
    public void BeSameAs_and_NotBeSameAs_on_a_collection_fail_as_on_any_type()
    {
        List<int> lines = [10, 20];
        var other = new List<int> { 10, 20 };
        List<int>? none = null;

        var different = Fails(() => lines.Should().BeSameAs(other));
        var same = Fails(() => lines.Should().NotBeSameAs(lines, "the copy is {0}", "new"));
        var bothNull = Fails(() => none.Should().NotBeSameAs(null));

        Assert.Equal("lines.Should().BeSameAs([10, 20])", different.Text);
        Assert.Equal(("lines", "[10, 20]", "the same instance as [10, 20]"), (different.SubjectText, different.Actual, different.Expected));
        Assert.Equal(Values(Fails(() => ((object)lines).Should().BeSameAs(other))), Values(different));
        Assert.Equal("lines.Should().NotBeSameAs([10, 20])", same.Text);
        Assert.Equal(("[10, 20]", "another instance than [10, 20]", "the copy is new"), (same.Actual, same.Expected, same.Because));
        Assert.Equal(Values(Fails(() => ((object)lines).Should().NotBeSameAs(lines))), Values(same));
        Assert.Equal(("null", "another instance than null"), Values(bothNull));
    }

    [VerifyTest]
    public void Equal_gives_the_first_index_that_differs_or_the_difference_in_length()
    {
        List<int> lines = [10, 20];
        List<int>? none = null;

        var differs = Fails(() => lines.Should().Equal([10, 30]));
        var longer = Fails(() => lines.Should().Equal([10, 20, 30]));
        var missing = Fails(() => none.Should().Equal([10]));

        Assert.Equal("lines.Should().Equal([10, 30])", differs.Text);
        Assert.Equal(("[10, 20]", "[10, 30]"), Values(differs));
        Assert.Equal("first difference at index 1: 20 in actual, 30 in expected", differs.Detail.Single());
        Assert.Equal("actual has 2 items, expected has 3 items", longer.Detail.Single());
        Assert.Equal("null", missing.Actual);
        Assert.Empty(missing.Detail);
    }

    [VerifyTest]
    public void NotContain_and_NotContainKey_fail_on_null()
    {
        List<int>? none = null;
        Dictionary<string, int>? noPrices = null;

        var items = Fails(() => none.Should().NotContain(20));
        var keys = Fails(() => noPrices.Should().NotContainKey("a"));

        Assert.Equal(("null", "does not contain 20"), Values(items));
        Assert.Empty(items.Detail);
        Assert.Equal(("null", "does not contain key \"a\""), Values(keys));
    }

    [VerifyTest]
    public void A_long_collection_shows_the_first_ten_items()
    {
        var numbers = Enumerable.Range(1, 12).ToList();

        var check = Fails(() => numbers.Should().HaveCount(3));

        Assert.Equal("[1, 2, 3, 4, 5, 6, 7, 8, 9, 10, …]", check.Actual);
        Assert.Equal("count 12", check.Detail.Single());
    }

    [VerifyTest]
    public void OnlyContain_and_Contain_with_a_predicate_pass()
    {
        string[] names = ["a", "b"];
        var lazy = Enumerable.Range(1, 3).Select(number => number);

        names.Should().OnlyContain(name => name.Length == 1).And.Contain(name => name == "b").And.HaveCount(2);
        lazy.Should().OnlyContain(number => number > 0).And.Contain(number => number == 3);
    }

    [VerifyTest]
    public void OnlyContain_gives_the_predicate_and_the_first_item_that_does_not_match()
    {
        string[] names = ["a", "bob", "c", "dave"];

        var (failure, line) = FailsWithLine(() => names.Should().OnlyContain(name => name.Length == 1));

        var check = failure.Check!;
        Assert.Equal("names.Should().OnlyContain(name => name.Length == 1)", check.Text);
        Assert.Equal(("[\"a\", \"bob\", \"c\", \"dave\"]", "only items matching name => name.Length == 1"), Values(check));
        Assert.Equal("item at index 1 does not match: \"bob\"", check.Detail.Single());
        Assert.Equal(
            "check     names.Should().OnlyContain(name => name.Length == 1)\n" +
            $"at        FluentCheckSpecs.cs:{line}\n" +
            "actual    names = [\"a\", \"bob\", \"c\", \"dave\"]\n" +
            "expected  only items matching name => name.Length == 1\n" +
            "detail    item at index 1 does not match: \"bob\"",
            failure.Message);
    }

    [VerifyTest]
    public void Contain_with_a_predicate_gives_the_predicate_and_the_items()
    {
        string[] names = ["a", "b"];

        var check = Fails(() => names.Should().Contain(name => name.StartsWith("z")));

        Assert.Equal("names.Should().Contain(name => name.StartsWith(\"z\"))", check.Text);
        Assert.Equal(("[\"a\", \"b\"]", "an item matching name => name.StartsWith(\"z\")"), Values(check));
        Assert.Empty(check.Detail);
    }

    [VerifyTest]
    public void Contain_null_checks_for_a_null_item()
    {
        List<int?> lengths = [1, null];
        List<string?> names = ["a", null];
        List<Func<int, bool>?> rules = [null];

        lengths.Should().Contain(1).And.Contain(null).And.Contain(null, "a line has no length");
        names.Should().Contain(null).And.Contain(null, "a name is missing");
        rules.Should().Contain(null);
    }

    [VerifyTest]
    public void Contain_null_fails_on_a_collection_without_a_null_item()
    {
        List<int?> lengths = [1, 2];
        List<string?> names = ["a"];

        var length = Fails(() => lengths.Should().Contain(null));
        var name = Fails(() => names.Should().Contain(null, "a name is missing"));

        Assert.Equal("lengths.Should().Contain(null)", length.Text);
        Assert.Equal(("[1, 2]", "contains null"), Values(length));
        Assert.Equal(("[\"a\"]", "contains null"), Values(name));
        Assert.Equal("a name is missing", name.Because);
    }

    [VerifyTest]
    public void Contain_with_a_lambda_binds_to_the_predicate_on_a_collection_of_a_nullable_type()
    {
        List<int?> lengths = [1, 2];
        List<object?> items = [1, "a"];

        lengths.Should().Contain(length => length > 1).And.Contain(length => length != null);
        var greater = Fails(() => lengths.Should().Contain(length => length > 2));
        var nullLength = Fails(() => lengths.Should().Contain(length => length == null));
        var nullItem = Fails(() => items.Should().Contain(item => item == null));
        var typed = Fails(() => items.Should().Contain((object? item) => item == null));

        Assert.Equal(("[1, 2]", "an item matching length => length > 2"), Values(greater));
        Assert.Equal(("[1, 2]", "an item matching length => length == null"), Values(nullLength));
        Assert.Equal(("[1, \"a\"]", "an item matching item => item == null"), Values(nullItem));
        Assert.Equal(("[1, \"a\"]", "an item matching (object? item) => item == null"), Values(typed));
    }

    [VerifyTest]
    public void OnlyContain_and_Contain_with_a_predicate_fail_on_null_and_empty()
    {
        List<string>? none = null;
        List<string> empty = [];

        var only = Fails(() => none.Should().OnlyContain(name => name.Length == 1));
        var any = Fails(() => none.Should().Contain(name => name.Length == 1));
        var onlyEmpty = Fails(() => empty.Should().OnlyContain(name => name.Length == 1));
        var anyEmpty = Fails(() => empty.Should().Contain(name => name.Length == 1));

        Assert.Equal(("null", "only items matching name => name.Length == 1"), Values(only));
        Assert.Equal(("null", "an item matching name => name.Length == 1"), Values(any));
        Assert.Equal(("[]", "only items matching name => name.Length == 1"), Values(onlyEmpty));
        Assert.Equal(("[]", "an item matching name => name.Length == 1"), Values(anyEmpty));
        Assert.All([only, any, onlyEmpty, anyEmpty], check => Assert.Empty(check.Detail));
    }

    [VerifyTest]
    public void A_predicate_shows_the_names_of_the_locals_it_captures()
    {
        List<int> prices = [3, 12, 5];
        var limit = 10;

        var check = Fails(() => prices.Should().OnlyContain(price => price <= limit));

        Assert.Equal("prices.Should().OnlyContain(price => price <= limit)", check.Text);
        Assert.Equal("item at index 1 does not match: 12", check.Detail.Single());
    }

    [VerifyTest]
    public void Contain_with_an_item_and_Contain_with_a_predicate_bind_apart()
    {
        string[] names = ["a", "b"];
        List<object> things = ["a", 1];
        Func<object, bool> isText = thing => thing is string;

        names.Should().Contain("a");
        things.Should().Contain(thing => thing is int).And.Contain(isText).And.Contain("a");

        Assert.Equal("contains \"z\"", Fails(() => names.Should().Contain("z")).Expected);
        Assert.Equal("contains \"z\"", Fails(() => names.Should().Contain("z", "the reason {0}", 1)).Expected);
        Assert.Equal("an item matching isText", Fails(() => new List<object> { 1 }.Should().Contain(isText)).Expected);
    }

    [VerifyTest]
    public void A_reason_after_a_predicate_binds_to_because_and_is_not_formatted()
    {
        string[] names = ["a", "bob"];

        var any = Fails(() => names.Should().Contain(name => name == "z", "z is a {0}"));
        var only = Fails(() => names.Should().OnlyContain(name => name.Length == 1, "names are short"));

        Assert.Equal(("names.Should().Contain(name => name == \"z\")", "z is a {0}"), (any.Text, any.Because));
        Assert.Equal(("names.Should().OnlyContain(name => name.Length == 1)", "names are short"), (only.Text, only.Because));
    }

    [VerifyTest]
    public void OnlyContain_and_Contain_reject_a_null_predicate()
    {
        string[] names = ["a"];

        Assert.Throws<ArgumentNullException>("predicate", () => names.Should().OnlyContain(null!));
        Assert.Throws<ArgumentNullException>("predicate", () => names.Should().Contain((Func<string, bool>)null!));
    }

    [VerifyTest]
    public void A_failed_predicate_check_in_a_scope_continues_the_chain()
    {
        string[] names = ["a", "bob"];

        var failures = Recorded(() => names.Should().OnlyContain(name => name.Length == 1).And.Contain(name => name == "z").And.HaveCount(2));

        Assert.Equal(
            ["names.Should().OnlyContain(name => name.Length == 1)", "names.Should().Contain(name => name == \"z\")"],
            failures.Select(failure => failure.Check!.Text));
    }

    [VerifyTest]
    public void A_passing_predicate_check_allocates_nothing()
    {
        Assert.Equal(0, Allocated(static () =>
        {
            Letters.Should().OnlyContain(static name => name.Length == 1).And.Contain(static name => name == "b");
            Numbers.Should().OnlyContain(static number => number > 0).And.Contain(static number => number == 3);
        }));
    }

    // Dictionaries.

    [VerifyTest]
    public void The_checks_of_each_dictionary_type_pass()
    {
        var prices = new Dictionary<string, int> { ["a"] = 1 };
        IDictionary<string, int> dictionary = prices;
        IReadOnlyDictionary<string, int> readOnly = prices;

        prices.Should().ContainKey("a").And.NotContainKey("b").And.HaveCount(1).And.NotBeEmpty().And.Contain(new("a", 1)).And.NotBeNull();
        dictionary.Should().ContainKey("a");
        readOnly.Should().NotContainKey("b");
        prices.Should().ContainSingle().Which.Value.Should().Be(1);
        new Dictionary<string, int>().Should().BeEmpty();
    }

    [VerifyTest]
    public void A_dictionary_type_with_no_overload_of_its_own_gets_the_dictionary_checks()
    {
        new SortedDictionary<string, int>().Should().BeEmpty();
        new SortedDictionary<string, int> { ["a"] = 1 }.Should().ContainKey("a");
        new ConcurrentDictionary<string, int>(new Dictionary<string, int> { ["a"] = 1 }).Should().NotContainKey("b");
        new ReadOnlyDictionary<string, int>(new Dictionary<string, int>()).Should().BeEmpty();
    }

    [VerifyTest]
    public void ContainKey_gives_the_key_and_the_keys_the_dictionary_holds()
    {
        var prices = new Dictionary<string, int> { ["b"] = 2, ["c"] = 3 };

        var missing = Fails(() => prices.Should().ContainKey("a"));
        var present = Fails(() => prices.Should().NotContainKey("b"));

        Assert.Equal("prices.Should().ContainKey(\"a\")", missing.Text);
        Assert.Equal(("prices.Keys", "[\"b\", \"c\"]", "contains key \"a\""), (missing.SubjectText, missing.Actual, missing.Expected));
        Assert.Equal("does not contain key \"b\"", present.Expected);
    }

    [VerifyTest]
    public void A_dictionary_uses_its_own_comparer_for_keys()
    {
        var prices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["A"] = 1 };

        prices.Should().ContainKey("a");
    }

    [VerifyTest]
    public void Equal_on_a_dictionary_compares_the_entries_in_any_order()
    {
        var prices = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };
        var anyCase = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["A"] = 1 };
        Dictionary<string, int>? none = null;

        prices.Should().Equal(new Dictionary<string, int> { ["b"] = 2, ["a"] = 1 });
        anyCase.Should().Equal([new("a", 1)]);
        var value = Fails(() => prices.Should().Equal(new Dictionary<string, int> { ["a"] = 1, ["b"] = 3 }));
        var missing = Fails(() => prices.Should().Equal(new Dictionary<string, int> { ["a"] = 1, ["c"] = 2 }));
        var extra = Fails(() => prices.Should().Equal(new Dictionary<string, int> { ["a"] = 1 }));
        var fewer = Fails(() => anyCase.Should().Equal([new("a", 1), new("a", 1)]));
        var nothing = Fails(() => none.Should().Equal(prices));

        Assert.Equal("prices.Should().Equal([\"a\": 1, \"b\": 3])", value.Text);
        Assert.Equal(("[\"a\": 1, \"b\": 2]", "[\"a\": 1, \"b\": 3]"), Values(value));
        Assert.Equal("key \"b\": 2 in actual, 3 in expected", value.Detail.Single());
        Assert.Equal("key \"c\" is missing", missing.Detail.Single());
        Assert.Equal("key \"b\" is not expected", extra.Detail.Single());
        Assert.Equal("actual has 1 entry, expected has 2 entries", fewer.Detail.Single());
        Assert.Equal("null", nothing.Actual);
    }

    [VerifyTest]
    public void The_collection_checks_of_a_dictionary_give_its_entries()
    {
        var prices = new Dictionary<string, int> { ["b"] = 2 };

        var check = Fails(() => prices.Should().HaveCount(2));

        Assert.Equal("prices.Should().HaveCount(2)", check.Text);
        Assert.Equal(("[\"b\": 2]", "count 2"), Values(check));
    }

    [VerifyTest]
    public void BeSameAs_and_NotBeSameAs_on_a_dictionary_pass_and_keep_the_dictionary_checks()
    {
        var prices = new Dictionary<string, int> { ["a"] = 1 };
        IDictionary<string, int> returned = prices;
        IReadOnlyDictionary<string, int> readOnly = prices;

        returned.Should().BeSameAs(prices).And.NotBeSameAs(new Dictionary<string, int> { ["a"] = 1 }).And.ContainKey("a");
        readOnly.Should().BeSameAs(prices).And.NotContainKey("b");
    }

    [VerifyTest]
    public void BeSameAs_and_NotBeSameAs_on_a_dictionary_fail_as_on_any_type()
    {
        var prices = new Dictionary<string, int> { ["a"] = 1 };
        var copy = new Dictionary<string, int>(prices);

        var different = Fails(() => prices.Should().BeSameAs(copy));
        var same = Fails(() => prices.Should().NotBeSameAs(prices));

        Assert.Equal("prices.Should().BeSameAs([\"a\": 1])", different.Text);
        Assert.Equal(("[\"a\": 1]", "the same instance as [\"a\": 1]"), Values(different));
        Assert.Equal(Values(Fails(() => ((object)prices).Should().BeSameAs(copy))), Values(different));
        Assert.Equal(("[\"a\": 1]", "another instance than [\"a\": 1]"), Values(same));
        Assert.Equal(Values(Fails(() => ((object)prices).Should().NotBeSameAs(prices))), Values(same));
    }

    // Exceptions.

    [VerifyTest]
    public void The_checks_of_an_action_pass()
    {
        Action refund = () => throw new ArgumentOutOfRangeException("line", "Line 9 is out of range.");
        Action nothing = () => { };

        refund.Should().Throw<ArgumentException>().WithMessage("Line ? is out of range*").And.ParamName.Should().Be("line");
        refund.Should().ThrowExactly<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("line");
        nothing.Should().NotThrow();
    }

    [VerifyTest]
    public void Throw_gives_the_exception_thrown_or_nothing_thrown()
    {
        Action refund = () => throw new FormatException("bad digit");
        Action nothing = () => { };

        var wrong = FailureOf(() => refund.Should().Throw<ArgumentException>());
        var none = Fails(() => nothing.Should().Throw<ArgumentException>());

        var check = wrong.Check!;
        Assert.Equal("refund.Should().Throw<ArgumentException>()", check.Text);
        Assert.Null(check.SubjectText);
        Assert.Equal(("FormatException: bad digit", "ArgumentException"), (check.Actual, check.Expected));
        Assert.IsType<FormatException>(wrong.InnerException);
        Assert.Contains("actual    FormatException: bad digit\n", wrong.Message);
        Assert.Equal(("nothing thrown", "ArgumentException"), Values(none));
    }

    [VerifyTest]
    public void ThrowExactly_fails_for_a_derived_exception()
    {
        Action refund = () => throw new ArgumentNullException("line");

        var check = Fails(() => refund.Should().ThrowExactly<ArgumentException>());

        Assert.Equal("refund.Should().ThrowExactly<ArgumentException>()", check.Text);
        Assert.StartsWith("ArgumentNullException: ", check.Actual);
        Assert.Equal("exactly ArgumentException", check.Expected);
    }

    [VerifyTest]
    public void NotThrow_gives_the_exception_thrown()
    {
        Action refund = () => throw new FormatException("bad digit");

        var check = Fails(() => refund.Should().NotThrow());

        Assert.Equal("refund.Should().NotThrow()", check.Text);
        Assert.Equal(("FormatException: bad digit", "nothing thrown"), Values(check));
    }

    [VerifyTest]
    public async Task A_null_action_or_function_fails_the_check()
    {
        Action none = null!;
        Func<Task> noTask = null!;

        var thrown = Fails(() => none.Should().Throw<FormatException>());
        var exactly = Fails(() => none.Should().ThrowExactly<FormatException>());
        var quiet = Fails(() => none.Should().NotThrow());
        var awaited = await FailsAsync(() => noTask.Should().ThrowAsync<FormatException>());
        var awaitedQuiet = await FailsAsync(() => noTask.Should().NotThrowAsync());

        Assert.Equal(("none", "null", "FormatException"), (thrown.SubjectText, thrown.Actual, thrown.Expected));
        Assert.Equal("exactly FormatException", exactly.Expected);
        Assert.Equal(("null", "nothing thrown"), Values(quiet));
        Assert.Equal(("noTask", "null", "FormatException"), (awaited.SubjectText, awaited.Actual, awaited.Expected));
        Assert.Equal("nothing thrown", awaitedQuiet.Expected);
    }

    [VerifyTest]
    public void WithMessage_gives_the_message_and_the_pattern()
    {
        Action refund = () => throw new ArgumentOutOfRangeException("line", "Line 9 is out of range.");

        var check = Fails(() => refund.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*quantity*"));

        Assert.Equal("refund.Should().Throw<ArgumentOutOfRangeException>().WithMessage(\"*quantity*\")", check.Text);
        Assert.Equal(("\"Line 9 is out of range. (Parameter 'line')\"", "\"*quantity*\""), Values(check));
    }

    [VerifyTest]
    [Row("abc", "abc", true)]
    [Row("abc", "a*", true)]
    [Row("abc", "*c", true)]
    [Row("abc", "a?c", true)]
    [Row("abc", "*", true)]
    [Row("", "*", true)]
    [Row("abc", "a*b*c", true)]
    [Row("a*c", "a*c", true)]
    [Row("abc", "ab", false)]
    [Row("abc", "?", false)]
    [Row("abc", "*d", false)]
    [Row("abc", "ABC", false)]
    public void WithMessage_matches_star_and_question_mark(string message, string pattern, bool matches)
    {
        Action fail = () => throw new InvalidOperationException(message);

        var failures = Recorded(() => fail.Should().Throw<InvalidOperationException>().WithMessage(pattern));

        Assert.Equal(matches, failures.Count == 0);
    }

    [VerifyTest]
    public void WithMessage_matches_a_line_break_of_either_kind()
    {
        Action windows = () => throw new InvalidOperationException("Order 7\r\nhas no line 9.");
        Action unix = () => throw new InvalidOperationException("Order 7\nhas no line 9.");

        windows.Should().Throw<InvalidOperationException>().WithMessage("Order 7\nhas no line 9.");
        unix.Should().Throw<InvalidOperationException>().WithMessage("Order 7\r\nhas no line 9.");
        windows.Should().Throw<InvalidOperationException>().WithMessage("Order 7?has no line 9.");
    }

    [VerifyTest]
    public void WithInnerException_gives_the_inner_exception_or_none()
    {
        Action wrapped = () => throw new InvalidOperationException("outer", new FormatException("inner"));
        Action plain = () => throw new InvalidOperationException("outer");

        wrapped.Should().Throw<InvalidOperationException>().WithInnerException<FormatException>().WithMessage("inner");
        var wrong = Fails(() => wrapped.Should().Throw<InvalidOperationException>().WithInnerException<ArgumentException>());
        var none = Fails(() => plain.Should().Throw<InvalidOperationException>().WithInnerException<FormatException>());
        var after = Fails(() => wrapped.Should().Throw<InvalidOperationException>().WithInnerException<FormatException>().WithMessage("other"));

        Assert.Equal("wrapped.Should().Throw<InvalidOperationException>().WithInnerException<ArgumentException>()", wrong.Text);
        Assert.Equal(("FormatException: inner", "ArgumentException"), Values(wrong));
        Assert.Equal("no inner exception", none.Actual);
        Assert.Equal("wrapped.Should().Throw<InvalidOperationException>().WithInnerException<FormatException>().WithMessage(\"other\")", after.Text);
    }

    [VerifyTest]
    public async Task The_checks_of_an_async_function_pass()
    {
        Func<Task> refund = () => Task.FromException(new ArgumentOutOfRangeException("line", "Line 9 is out of range."));
        Func<Task> early = () => throw new FormatException("before the task");
        Func<Task> nothing = () => Task.CompletedTask;

        await refund.Should().ThrowAsync<ArgumentException>().WithMessage("Line 9*");
        (await refund.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>()).Which.ParamName.Should().Be("line");
        await early.Should().ThrowAsync<FormatException>();
        await nothing.Should().NotThrowAsync();
    }

    [VerifyTest]
    public async Task The_checks_of_an_async_function_give_the_exception_thrown_or_nothing_thrown()
    {
        Func<Task> refund = async () =>
        {
            await Task.Yield();
            throw new FormatException("bad digit");
        };
        Func<Task> nothing = () => Task.CompletedTask;

        var wrong = await FailsAsync(() => refund.Should().ThrowAsync<ArgumentException>());
        var none = await FailsAsync(() => nothing.Should().ThrowExactlyAsync<ArgumentException>());
        var thrown = await FailsAsync(() => refund.Should().NotThrowAsync());
        var message = await FailsAsync(() => refund.Should().ThrowAsync<FormatException>().WithMessage("good*"));

        Assert.Equal("refund.Should().ThrowAsync<ArgumentException>()", wrong.Text);
        Assert.Equal(("FormatException: bad digit", "ArgumentException"), Values(wrong));
        Assert.Equal(("nothing thrown", "exactly ArgumentException"), Values(none));
        Assert.Equal(("FormatException: bad digit", "nothing thrown"), Values(thrown));
        Assert.Equal("refund.Should().ThrowAsync<FormatException>().WithMessage(\"good*\")", message.Text);
    }

    // Which overload a subject binds to.

    [VerifyTest]
    public void Each_subject_type_binds_to_its_family()
    {
        Assert.IsType<NumericShould<int>>(3.Should());
        Assert.IsType<NullableNumericShould<int>>(((int?)3).Should());
        Assert.IsType<BooleanShould>(true.Should());
        Assert.IsType<NullableBooleanShould>(((bool?)true).Should());
        Assert.IsType<StringShould>("a".Should());
        Assert.IsType<CollectionShould<int>>(new List<int>().Should());
        Assert.IsType<CollectionShould<int>>(new[] { 1 }.Should());
        Assert.IsType<CollectionShould<int>>(Enumerable.Range(1, 2).Should());
        Assert.IsType<DictionaryShould<string, int>>(new Dictionary<string, int>().Should());
        Assert.IsType<ActionShould>(new Action(() => { }).Should());
        Assert.IsType<AsyncActionShould>(new Func<Task>(() => Task.CompletedTask).Should());
        Assert.IsType<ObjectShould<char>>('a'.Should());
        Assert.IsType<ObjectShould<DayOfWeek>>(DayOfWeek.Monday.Should());
        Assert.IsType<ObjectShould<DateTime>>(DateTime.UnixEpoch.Should());
        Assert.IsType<ObjectShould<TimeSpan?>>(((TimeSpan?)TimeSpan.Zero).Should());
        Assert.IsType<ShouldResult<NumericShould<int>>>(3.Should().BeGreaterThan(2));
        Assert.IsType<ShouldResult<ObjectShould<TimeSpan?>>>(((TimeSpan?)TimeSpan.Zero).Should().BeGreaterThanOrEqualTo(TimeSpan.Zero));
    }

    [VerifyTest]
    public void Each_sequence_type_binds_to_the_collection_checks()
    {
        List<int> list = [1];

        Assert.IsType<CollectionShould<int>>(((IList<int>)list).Should());
        Assert.IsType<CollectionShould<int>>(((IReadOnlyList<int>)list).Should());
        Assert.IsType<CollectionShould<int>>(((ICollection<int>)list).Should());
        Assert.IsType<CollectionShould<int>>(((IReadOnlyCollection<int>)list).Should());
        Assert.IsType<CollectionShould<int>>(((IEnumerable<int>)list).Should());
        Assert.IsType<CollectionShould<int>>(list.Order().Should());
        Assert.IsType<CollectionShould<int>>(new HashSet<int>().Should());
        Assert.IsType<CollectionShould<int>>(new SortedSet<int>().Should());
        Assert.IsType<CollectionShould<int>>(new ConcurrentQueue<int>().Should());
        Assert.IsType<CollectionShould<int>>(new ReadOnlyCollection<int>(list).Should());
        Assert.IsType<CollectionShould<int>>(ImmutableArray.Create(1).Should());
        Assert.IsType<CollectionShould<string>>(new Shelf().Should());
    }

    [VerifyTest]
    public void Each_dictionary_type_binds_to_the_dictionary_checks()
    {
        var prices = new Dictionary<string, int>();

        Assert.IsType<DictionaryShould<string, int>>(prices.Should());
        Assert.IsType<DictionaryShould<string, int>>(((IDictionary<string, int>)prices).Should());
        Assert.IsType<DictionaryShould<string, int>>(((IReadOnlyDictionary<string, int>)prices).Should());
        Assert.IsType<DictionaryShould<string, int>>(new SortedDictionary<string, int>().Should());
        Assert.IsType<DictionaryShould<string, int>>(new SortedList<string, int>().Should());
        Assert.IsType<DictionaryShould<string, int>>(new ConcurrentDictionary<string, int>().Should());
        Assert.IsType<DictionaryShould<string, int>>(new ReadOnlyDictionary<string, int>(prices).Should());
        Assert.IsType<DictionaryShould<string, int>>(ImmutableDictionary<string, int>.Empty.Should());
    }

    [VerifyTest]
    public void A_string_binds_to_the_string_checks_and_a_sequence_of_char_to_the_collection_checks()
    {
        string? none = null;
        IEnumerable<char> letters = "abc";

        Assert.IsType<StringShould>("x".Should());
        Assert.IsType<StringShould>(none.Should());
        Assert.IsType<StringShould>(ShouldExtensions.Should("x"));
        Assert.IsType<CollectionShould<char>>(letters.Should());
        Assert.IsType<CollectionShould<char>>("abc".ToCharArray().Should());
        Assert.IsType<ObjectShould<char>>(ShouldExtensions.Should('a'));
        "x".Should().StartWith("x");
    }

    private static readonly string[] Letters = ["a", "b"];

    private static readonly List<int> Numbers = [1, 2, 3];

    private static (string? Actual, string? Expected) Values(CheckFailure check) => (check.Actual, check.Expected);

    private static int NextLine([CallerLineNumber] int line = 0) => line + 1;

    /// <summary>
    /// Runs a check that must fail, and checks that its failure names this file and the line of the
    /// call, has both values, and gives them in its message.
    /// </summary>
    private static CheckFailure Fails(Action check, [CallerLineNumber] int line = 0) => FailsWithLine(check, line).Failure.Check!;

    private static (VerifyException Failure, int Line) FailsWithLine(Action check, [CallerLineNumber] int line = 0)
    {
        var failure = FailureOf(check);
        Assert.Contains($"\nat        FluentCheckSpecs.cs:{line}\n", failure.Message);
        AssertBothValues(failure, line);
        return (failure, line);
    }

    private static async Task<CheckFailure> FailsAsync(Func<Task> check, [CallerLineNumber] int line = 0)
    {
        var failure = Assert.Single(await RecordedAsync(check));
        AssertBothValues(failure, line);
        return failure.Check!;
    }

    /// <summary>The one failure that <paramref name="check"/> records in a scope of its own.</summary>
    private static VerifyException FailureOf(Action check) => Assert.Single(Recorded(check));

    /// <summary>
    /// Runs <paramref name="check"/> in a scope of its own and returns the failures it recorded. The test
    /// runs inside the runner's scope, which would otherwise take them.
    /// </summary>
    private static IReadOnlyList<VerifyException> Recorded(Action check)
    {
        var scope = VerifyScope.Begin();
        try
        {
            check();
            return scope.Failures;
        }
        finally
        {
            EndQuietly(scope);
        }
    }

    private static async Task<IReadOnlyList<VerifyException>> RecordedAsync(Func<Task> check)
    {
        var scope = VerifyScope.Begin();
        try
        {
            await check();
            return scope.Failures;
        }
        finally
        {
            EndQuietly(scope);
        }
    }

    /// <summary>Ends a scope whose failures the caller already read.</summary>
    private static void EndQuietly(VerifyScope scope)
    {
        try
        {
            scope.Dispose();
        }
        catch (VerifyException)
        {
        }
    }

    /// <summary>
    /// Runs <paramref name="body"/> without the execution context, so it starts with no scope, as a
    /// test under another framework does.
    /// </summary>
    private static Task OutsideTheRunnersScope(Action body)
    {
        using (ExecutionContext.SuppressFlow())
        {
            return Task.Run(body);
        }
    }

    private static void AssertBothValues(VerifyException failure, int line)
    {
        var check = Assert.IsType<CheckFailure>(failure.Check);
        Assert.EndsWith("FluentCheckSpecs.cs", check.File);
        Assert.Equal(line, check.Line);
        Assert.NotNull(check.Actual);
        Assert.NotNull(check.Expected);
        Assert.StartsWith("check     " + check.Text + "\n", failure.Message);
        Assert.Contains("\nactual    " + (check.SubjectText is null ? "" : check.SubjectText + " = ") + check.Actual + "\n", failure.Message);
        Assert.Contains("\nexpected  " + check.Expected, failure.Message);
    }

    private sealed record Point(int X, int Y);

    /// <summary>A user's own collection, with no overload of <c>Should</c> for its type or its interfaces.</summary>
    private sealed class Shelf : IEnumerable<string>
    {
        public IEnumerator<string> GetEnumerator()
        {
            yield return "tea";
            yield return "jam";
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>An interface over a list, as <c>IServiceCollection</c> is, so <c>Should</c> binds to the <see cref="IList{T}"/> overload.</summary>
    private interface IShelfList : IList<string>;

    private sealed class ShelfList : List<string>, IShelfList;
}
