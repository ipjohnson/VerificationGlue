using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace VerificationGlue.Data.Specs.Examples
{
    public sealed class Coupon
    {
        [StringLength(8)]
        public string Code { get; set; } = "";

        [Range(1, 50)]
        public int Discount { get; set; }

        /// <summary>The note printed on the receipt.</summary>
        /// <example>Thank you</example>
        public string Note { get; set; } = "";

        [DefaultValue(7)]
        public int ValidDays { get; set; }
    }

    public readonly struct Quantity
    {
        public Quantity(int value)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 99);
            Value = value;
        }

        public int Value { get; }
    }

    public sealed class Sku
    {
        public Sku(string code)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            if (code.Length > 10)
            {
                throw new ArgumentException("A SKU has at most 10 characters.", nameof(code));
            }

            Code = code;
        }

        public string Code { get; }
    }

    public sealed class EvenNumber
    {
        public EvenNumber(int value)
        {
            if (!IsEven(value))
            {
                throw new ArgumentException("The value is odd.", nameof(value));
            }

            Value = value;
        }

        public int Value { get; }

        private static bool IsEven(int value) => value % 2 == 0;
    }

    public sealed class Window
    {
        public Window(int floor, int ceiling)
        {
            if (ceiling < floor)
            {
                throw new ArgumentException("The ceiling is below the floor.", nameof(ceiling));
            }

            Floor = floor;
            Ceiling = ceiling;
        }

        public int Floor { get; }

        public int Ceiling { get; }
    }

    public sealed class Refused
    {
        public Refused(int value)
        {
            if (!Accepts(value))
            {
                throw new ArgumentException("No value is accepted.", nameof(value));
            }
        }

        private static bool Accepts(int value) => value == int.MinValue && value == int.MaxValue;
    }
}

namespace VerificationGlue.Data.Specs
{
    using VerificationGlue.Data.Specs.Examples;

    /// <summary>Items 7 and 8 of "Facts from the user's code" in docs/design/generated-data.md, run against the plans the generator writes for this project.</summary>
    public class ExampleSpecs
    {
        [VerifyTest]
        [Row("WINTER10", 10)]
        [Row("TOO-LONG-CODE", 80)]
        public void Rows_literals_DefaultValue_and_example_tags_are_mixed_into_the_draws(string code, int discount)
        {
            _ = new Coupon { Code = "SPRING25", Discount = 25 };
            using var scope = Generate.Scope(470);

            var coupons = Generate.Many<Coupon>(200);

            Assert.Contains(coupons, coupon => coupon.Code == "SPRING25");
            Assert.Contains(coupons, coupon => coupon.Code == code || code.Length > 8);
            Assert.Contains(coupons, coupon => coupon.Discount == 25);
            Assert.Contains(coupons, coupon => coupon.Discount == discount || discount > 50);
            Assert.Contains(coupons, coupon => coupon.Note == "Thank you");
            Assert.Contains(coupons, coupon => coupon.ValidDays == 7);
            Assert.DoesNotContain(coupons, coupon => coupon.Code == "TOO-LONG-CODE" || coupon.Discount == 80);
            Assert.All(coupons, coupon => Assert.InRange(coupon.Discount, 1, 50));
            Assert.All(coupons, coupon => Assert.InRange(coupon.Code.Length, 1, 8));
        }

        [VerifyTest]
        public void Guard_clauses_that_the_generator_reads_keep_every_draw_inside_them()
        {
            using var scope = Generate.Scope(8);

            var quantities = Generate.Many<Quantity>(200);
            var skus = Generate.Many<Sku>(200);

            Assert.All(quantities, quantity => Assert.InRange(quantity.Value, 1, 99));
            Assert.All(skus, sku => Assert.InRange(sku.Code.Length, 1, 10));
            Assert.DoesNotContain(skus, sku => sku.Code.Trim().Length == 0);
            Assert.Empty(scope.Retries);
        }

        [VerifyTest]
        public void A_guard_the_generator_does_not_read_makes_the_plan_draw_again_and_the_scope_counts_it()
        {
            using var scope = Generate.Scope(12);

            var numbers = Generate.Many<EvenNumber>(50);

            Assert.All(numbers, number => Assert.Equal(0, number.Value % 2));
            var retries = Assert.Single(scope.Retries);
            Assert.Equal(typeof(EvenNumber), retries.Key);
            Assert.True(retries.Value > 0);
        }

        [VerifyTest]
        public void A_guard_that_compares_two_parameters_makes_the_plan_draw_again()
        {
            using var scope = Generate.Scope(21);

            var windows = Generate.Many<Window>(50);

            Assert.All(windows, window => Assert.True(window.Ceiling >= window.Floor));
            Assert.True(scope.Retries[typeof(Window)] > 0);
        }

        [VerifyTest]
        public void A_value_that_its_constructor_rejects_100_times_in_a_row_throws_with_the_last_rejection()
        {
            using var scope = Generate.Scope(3);

            var exception = Assert.Throws<InvalidOperationException>(() => Generate.A<Refused>());

            Assert.StartsWith(
                "Generating VerificationGlue.Data.Specs.Examples.Refused made 100 values of VerificationGlue.Data.Specs.Examples.Refused at '', and each threw ArgumentException. The last said: No value is accepted. (Parameter 'value')",
                exception.Message,
                StringComparison.Ordinal);
            Assert.IsType<ArgumentException>(exception.InnerException);
            Assert.Equal(99, scope.Retries[typeof(Refused)]);
        }

        [VerifyTest]
        public void Construct_makes_the_value_again_from_the_same_source_and_counts_each_retry()
        {
            using var scope = Generate.Scope(5);
            var context = Generate.A<Node>().Context;
            var calls = 0;

            var value = context.Construct(each =>
            {
                calls++;
                var drawn = each.Source.Int(0, 1000);
                return calls < 3 ? throw new ArgumentOutOfRangeException(nameof(each)) : drawn;
            });

            Assert.Equal(3, calls);
            Assert.InRange(value, 0, 1000);
            Assert.Equal(2, scope.Retries[typeof(int)]);
        }
    }
}
