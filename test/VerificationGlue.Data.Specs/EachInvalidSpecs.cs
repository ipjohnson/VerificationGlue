using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using FluentValidation;

namespace VerificationGlue.Data.Specs.Invalid
{
    /// <summary>A member with a Range attribute and a validator's Range, so two rules have the same path and rule.</summary>
    public sealed class Seat
    {
        [Range(1, 40)] public int Row { get; set; }
    }

    public sealed class SeatValidator : AbstractValidator<Seat>
    {
        public SeatValidator() => RuleFor(seat => seat.Row).InclusiveBetween(1, 30);
    }

    /// <summary>
    /// "Every case at once" in docs/design/generated-data.md: <see cref="Generate.EachInvalid{T}"/> gives one case for
    /// each rule a value can break, in the order of the plan, keyed by path and rule, and each case's value breaks that
    /// rule alone.
    /// </summary>
    public class EachInvalidSpecs
    {
        private static readonly string[] BasketKeys =
        [
            "Items:MinLength",
            "Items:MaxLength",
            "Total:Range",
            "Tip:Range",
            "Buyer.Name:Required",
            "Buyer.Name:StringLength",
            "Buyer.Email:Required",
            "Buyer.Email:EmailAddress",
            "Buyer.Email:StringLength",
            "Buyer.Address.State:StringLength",
            "Buyer.Address.PostalCode:RegularExpression",
            "Items[0].Sku:Required",
            "Items[0].Sku:StringLength",
            "Items[0].Quantity:Range",
        ];

        [VerifyTest]
        public void Each_case_has_the_key_of_its_path_and_rule_in_the_order_of_the_plan()
        {
            var cases = Generate.EachInvalid<Basket>();

            Assert.Equal(BasketKeys, cases.Select(each => each.Key));
            Assert.All(cases, each => Assert.Equal(each.Path + ":" + each.Rule, each.Key));
            Assert.All(cases, each => Assert.Equal(each.Key, each.ToString()));
            Assert.Equal(BasketKeys, Generate.EachInvalid<Basket>().Select(each => each.Key));
        }

        [VerifyTest]
        public void Listing_the_cases_makes_no_value()
        {
            using var scope = Generate.Scope(90);

            var values = ValiditySpecs.Listen(() => Generate.EachInvalid<Basket>());

            Assert.Empty(values);
        }

        [VerifyTest]
        public void Each_case_breaks_its_rule_alone_and_every_other_member_is_valid()
        {
            for (var seed = 91; seed < 111; seed++)
            {
                using var scope = Generate.Scope(seed);

                Assert.All(Generate.EachInvalid<Basket>(), each => Assert.Equal(each.Path, Assert.Single(ValiditySpecs.Errors(each.Value))));
            }
        }

        [VerifyTest]
        public void A_case_makes_its_value_once_in_a_scope_and_again_in_a_new_scope_from_that_scope_s_seed()
        {
            var each = Generate.EachInvalid<Basket>().Single(found => found.Key == "Buyer.Email:EmailAddress");
            string Made(long seed, bool other)
            {
                using var scope = Generate.Scope(seed);
                if (other)
                {
                    Generate.A<Basket>();
                    Generate.EachInvalid<Basket>()[0].Value.ToString();
                }

                var first = each.Value;
                Assert.Same(first, each.Value);
                return JsonSerializer.Serialize(first);
            }

            var made = Made(112, other: false);

            Assert.Equal(made, Made(112, other: true));
            Assert.NotEqual(made, Made(113, other: false));
        }

        [VerifyTest]
        public void A_read_where_no_scope_is_open_gives_the_value_made_last()
        {
            var each = Generate.EachInvalid<Basket>()[0];
            Basket made;
            using (Generate.Scope(114))
            {
                made = each.Value;
            }

            Basket read = null!;
            var open = true;
            var thread = new Thread(() =>
            {
                open = Generate.Open is not null;
                read = each.Value;
            });
            using (ExecutionContext.SuppressFlow())
            {
                thread.Start();
            }

            thread.Join();

            Assert.False(open);

            Assert.Same(made, read);
        }

        [VerifyTest]
        public void The_listener_receives_each_case_and_its_replay_names_the_broken_rule()
        {
            using var scope = Generate.Scope(115);
            var each = Generate.EachInvalid<Basket>().Single(found => found.Key == "Items[0].Quantity:Range");

            Basket made = null!;
            var value = Assert.Single(ValiditySpecs.Listen(() => made = each.Value));
            var replayed = value.Replay();

            Assert.Equal($"Generate.EachInvalid<{typeof(Basket).FullName}>()", value.Call);
            Assert.EndsWith("EachInvalidSpecs.cs", value.File);
            Assert.Equal(JsonSerializer.Serialize(made), JsonSerializer.Serialize(replayed.Value));
            Assert.Equal("Items[0].Quantity", replayed.Broken!.Path);
            Assert.Equal(Rule.Range, replayed.Broken.Rule);
            Assert.Equal("[Range]", replayed.Broken.From);
            Assert.Empty(replayed.Overridden);
            Assert.Null(Assert.Single(ValiditySpecs.Listen(() => Generate.A<Basket>())).Replay().Broken);
        }

        [VerifyTest]
        public void An_inferred_rule_is_a_case_only_with_inferred_true()
        {
            using var scope = Generate.Scope(116);

            Assert.Equal(["Guests:Range"], Generate.EachInvalid<Stay>().Select(each => each.Key));
            var cases = Generate.EachInvalid<Stay>(inferred: true);
            Assert.Equal("Guests:Range", cases[0].Key);
            var checkOut = Assert.Single(cases, each => each.Key == "CheckOut:Inferred");
            Assert.True(checkOut.Value.CheckOut < checkOut.Value.CheckIn);
            Assert.InRange(checkOut.Value.Guests, 1, 9);
        }

        [VerifyTest]
        public void A_rule_that_construction_cannot_reach_is_left_out()
        {
            using var scope = Generate.Scope(117);

            Assert.Equal(["Boxes:Range"], Generate.EachInvalid<Crate>().Select(each => each.Key));
            Assert.Equal(["Name:MaxLength"], Generate.EachInvalid<Entities.Product>().Select(each => each.Key));
            Assert.All(Generate.EachInvalid<Crate>(), each => Assert.True(each.Value.Weight >= 0));
        }

        [VerifyTest]
        public void A_second_rule_of_the_same_rule_at_the_same_path_adds_what_gives_it_to_its_key()
        {
            using var scope = Generate.Scope(118);

            var cases = Generate.EachInvalid<Seat>();

            Assert.Equal(["Row:Range", "Row:Range:SeatValidator.InclusiveBetween"], cases.Select(each => each.Key));
        }

        [VerifyTest]
        public void A_type_with_no_rule_a_case_can_break_throws_and_says_why()
        {
            var none = Assert.Throws<InvalidOperationException>(() => Generate.EachInvalid<Note>());
            Assert.Contains($"Generate.EachInvalid<{typeof(Note).FullName}>() at EachInvalidSpecs.cs:", none.Message, StringComparison.Ordinal);
            Assert.EndsWith("A nullable annotation alone is not a rule. Add a validation attribute or a validator to a member.", none.Message, StringComparison.Ordinal);

            var inferred = Assert.Throws<InvalidOperationException>(() => Generate.EachInvalid<Inferred.Booking>());
            Assert.EndsWith("Its rules are inferred, and EachInvalid<T>(inferred: true) lists them.", inferred.Message, StringComparison.Ordinal);
            Assert.NotEmpty(Generate.EachInvalid<Inferred.Booking>(inferred: true));
        }
    }
}
