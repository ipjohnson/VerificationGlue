using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using VerificationGlue.Data.Specs.Declared;
using VerificationGlue.Data.Specs.Fluent;
using Inferred = VerificationGlue.Data.Specs.Inferred;

namespace VerificationGlue.Data.Specs.Invalid
{
    public sealed class Buyer
    {
        [Required, StringLength(40)] public string Name { get; set; } = "";
        [Required, EmailAddress, StringLength(30)] public string Email { get; set; } = "";
        public Address? Address { get; set; }
    }

    public sealed class Address
    {
        [StringLength(2, MinimumLength = 2)] public string State { get; set; } = "";
        [RegularExpression(@"^\d{5}$")] public string PostalCode { get; set; } = "";
    }

    public sealed class Basket(Buyer buyer)
    {
        public Buyer Buyer { get; } = buyer;
        [MinLength(1), MaxLength(4)] public List<Item> Items { get; set; } = [];
        [Range(0.01, 10000.0)] public decimal Total { get; set; }
        [Range(1, 500)] public decimal Tip { get; set; }
    }

    public sealed class Item
    {
        [Required, StringLength(8)] public string Sku { get; set; } = "";
        [Range(1, 100)] public int Quantity { get; set; }
    }

    /// <summary>A range shape, whose rule is inferred, beside a declared rule.</summary>
    public sealed class Stay
    {
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }
        [Range(1, 9)] public int Guests { get; set; }
    }

    /// <summary>A type with no rule: a nullable annotation is not one.</summary>
    public sealed class Note
    {
        public string Title { get; set; } = "";
        public string? Body { get; set; }
    }

    /// <summary>Its constructor throws on a negative weight, so no value breaks a rule of the weight.</summary>
    public sealed class Crate
    {
        public Crate(int weight)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(weight);
            Weight = weight;
        }

        public int Weight { get; }

        [Range(1, 5)] public int Boxes { get; set; }
    }

    public static class Parameters
    {
        public static void Take([Generate(Validity = Validity.Invalid), Range(1, 10)] int quantity, [Generate(Validity = Validity.Invalid)] Item item)
        {
        }
    }

    /// <summary>
    /// "Valid and invalid" in docs/design/generated-data.md, run on the JIT: <see cref="Validity.Invalid"/>,
    /// <c>Invalid()</c> and <c>Breaks(rule)</c>. Each spec checks the invalid values with the validators that check the
    /// valid ones, and finds exactly one broken rule in each.
    /// </summary>
    public class ValiditySpecs
    {
        private const int Runs = 400;

        [VerifyTest]
        public void An_invalid_value_breaks_exactly_one_DataAnnotations_rule_and_each_rule_breaks_in_some_value()
        {
            using var scope = Generate.Scope(61);

            var broken = Enumerable.Range(0, Runs).Select(_ => Assert.Single(Results(Generate.A<SignUp>(Validity.Invalid)))).ToList();

            var members = typeof(SignUp).GetProperties().Select(property => property.Name).Order(StringComparer.Ordinal);
            Assert.Equal(members, broken.Select(result => Assert.Single(result.MemberNames)).Distinct().Order(StringComparer.Ordinal));
        }

        [VerifyTest]
        public void An_invalid_value_fails_its_FluentValidation_validator_on_exactly_one_rule_and_each_rule_fails_in_some_value()
        {
            using var scope = Generate.Scope(62);
            var validator = new SignupValidator();

            var failures = Enumerable.Range(0, Runs).Select(_ =>
            {
                var errors = validator.Validate(Generate.A<Signup>(Validity.Invalid)).Errors;
                return Assert.Single(errors);
            }).ToList();

            var members = typeof(Signup).GetProperties().Select(property => property.Name).Order(StringComparer.Ordinal);
            Assert.Equal(members, failures.Select(failure => failure.PropertyName).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(21, failures.Select(failure => (failure.PropertyName, failure.ErrorCode)).Distinct().Count());
        }

        [VerifyTest]
        public void An_invalid_value_breaks_one_rule_of_a_member_of_a_value_or_an_item_below_it_and_every_other_member_is_valid()
        {
            using var scope = Generate.Scope(63);

            var paths = Enumerable.Range(0, Runs).Select(_ => Assert.Single(Errors(Generate.A<Basket>(Validity.Invalid)))).ToHashSet(StringComparer.Ordinal);

            Assert.Contains("Buyer.Email", paths);
            Assert.Contains("Buyer.Address.PostalCode", paths);
            Assert.Contains("Items[0].Quantity", paths);
            Assert.Contains("Items", paths);
            Assert.Contains("Total", paths);
            Assert.Contains("Tip", paths);
        }

        [VerifyTest]
        public void Invalid_and_Breaks_choose_the_member_and_the_rule_at_any_index()
        {
            using var scope = Generate.Scope(64);

            for (var run = 0; run < 50; run++)
            {
                Assert.Equal("Items[2].Quantity", Assert.Single(Errors(Generate.A<Basket>(o => o.Where(t => t.Items[2].Quantity).Invalid()))));
                Assert.Equal("Buyer.Email", Assert.Single(Errors(Generate.A<Basket>(o => o.Where(t => t.Buyer.Email).Breaks(Rule.EmailAddress)))));
                var postal = Generate.A<Basket>(o => o.Where(t => t.Buyer.Address!.PostalCode).Breaks(Rule.RegularExpression));
                Assert.Equal("Buyer.Address.PostalCode", Assert.Single(Errors(postal)));
                Assert.DoesNotMatch(@"^\d{5}$", postal.Buyer.Address!.PostalCode);
                Assert.Empty(Generate.A<Basket>(o => o.Where(t => t.Items).Breaks(Rule.MinLength)).Items);
                Assert.Equal(5, Generate.A<Basket>(o => o.Where(t => t.Items).Breaks(Rule.MaxLength)).Items.Count);
                Assert.Null(Generate.A<Basket>(o => o.Where(t => t.Buyer.Name).Breaks(Rule.Required)).Buyer.Name);
                Assert.Equal(41, Generate.A<Basket>(o => o.Where(t => t.Buyer.Name).Breaks(Rule.StringLength)).Buyer.Name.Length);
            }
        }

        [VerifyTest]
        public void A_value_that_breaks_a_length_keeps_the_email_or_pattern_the_member_also_has()
        {
            using var scope = Generate.Scope(65);

            for (var run = 0; run < 50; run++)
            {
                var email = Generate.A<Buyer>(o => o.Where(t => t.Email).Breaks(Rule.StringLength)).Email;
                Assert.Equal(31, email.Length);
                Assert.True(new EmailAddressAttribute().IsValid(email), email);
                var payload = Generate.A<SignUp>(o => o.Where(t => t.Payload).Breaks(Rule.StringLength)).Payload;
                Assert.Equal(17, payload.Length);
                Assert.True(new Base64StringAttribute().IsValid(payload), payload);
            }
        }

        [VerifyTest]
        public void Marks_on_two_members_break_one_rule_of_one_of_them()
        {
            using var scope = Generate.Scope(66);

            var paths = Enumerable.Range(0, 100)
                .Select(_ => Assert.Single(Errors(Generate.A<Basket>(o => o.Where(t => t.Total).Invalid().Where(t => t.Buyer.Name).Invalid()))))
                .Distinct()
                .Order(StringComparer.Ordinal);

            Assert.Equal(["Buyer.Name", "Total"], paths);
        }

        [VerifyTest]
        public void A_rule_at_or_below_a_path_that_an_override_sets_is_not_broken()
        {
            using var scope = Generate.Scope(67);
            var buyer = new Buyer { Name = "Ava Harrison", Email = "ava@example.com" };

            var baskets = Enumerable.Range(0, 100).Select(_ => Generate.A<Basket>(o => o.Where(t => t.Buyer).Is(buyer).Where(t => t.Items).Count(2), Validity.Invalid)).ToList();

            Assert.All(baskets, basket =>
            {
                Assert.Same(buyer, basket.Buyer);
                Assert.DoesNotContain(Assert.Single(Errors(basket)), new[] { "Items", "Buyer.Name", "Buyer.Email" });
            });
        }

        [VerifyTest]
        public void The_seed_replays_the_broken_rule_and_the_record_replays_the_invalid_value()
        {
            string[] Make(long seed)
            {
                using var scope = Generate.Scope(seed);
                return Enumerable.Range(0, 20).Select(_ => JsonSerializer.Serialize(Generate.A<Basket>(Validity.Invalid))).ToArray();
            }

            Assert.Equal(Make(68), Make(68));
            Assert.NotEqual(Make(68), Make(69));

            using var replayScope = Generate.Scope(70);
            Basket made = null!;
            var values = Listen(() => made = Generate.A<Basket>(Validity.Invalid));
            var replayed = Assert.Single(values).Replay();

            Assert.Equal(JsonSerializer.Serialize(made), JsonSerializer.Serialize(replayed.Value));
            Assert.Empty(replayed.Overridden);
            Assert.False(replayed.Overran);
        }

        [VerifyTest]
        public void A_value_with_one_rule_to_break_has_the_draws_of_the_valid_value_until_the_broken_member()
        {
            Inferred.Location Location(bool invalid)
            {
                using var scope = Generate.Scope(71);
                return invalid ? Generate.A<Inferred.Location>(o => o.Where(t => t.PostalCode).Breaks(Rule.Inferred)) : Generate.A<Inferred.Location>();
            }

            var valid = Location(invalid: false);
            var broken = Location(invalid: true);

            Assert.Equal(InvalidValues.OtherRegion(valid.PostalCode), broken.PostalCode);
            Assert.NotEqual(valid.PostalCode[0], broken.PostalCode[0]);
            Assert.Equal((valid.Street, valid.City, valid.State), (broken.Street, broken.City, broken.State));
        }

        [VerifyTest]
        public void Validity_Invalid_never_breaks_an_inferred_rule_and_Breaks_Rule_Inferred_breaks_each_one()
        {
            using var scope = Generate.Scope(72);

#pragma warning disable VGD0013, VGD0014
            var failure = Assert.Throws<InvalidOperationException>(() => Generate.A<Inferred.Booking>(Validity.Invalid));
            Assert.Contains("have no declared rule that the generator can break. Its rules are inferred, and Where(...).Breaks(Rule.Inferred) breaks one of them.", failure.Message, StringComparison.Ordinal);
            var only = Assert.Throws<InvalidOperationException>(() => Generate.A<Inferred.Booking>(o => o.Where(t => t.CheckOut).Invalid()));
#pragma warning restore VGD0013, VGD0014
            Assert.Contains("'CheckOut' has only inferred rules, which Breaks(Rule.Inferred) breaks.", only.Message, StringComparison.Ordinal);

            for (var run = 0; run < 50; run++)
            {
                var stay = Generate.A<Inferred.Booking>(o => o.Where(t => t.CheckOut).Breaks(Rule.Inferred));
                Assert.True(stay.CheckOut < stay.CheckIn);
                var late = Generate.A<Inferred.Booking>(o => o.Where(t => t.EndsAt).Breaks(Rule.Inferred));
                Assert.NotNull(late.EndsAt);
                Assert.True(late.EndsAt < late.StartsAt);
                var guests = Generate.A<Inferred.Booking>(o => o.Where(t => t.MaxGuests).Breaks(Rule.Inferred));
                Assert.True(guests.MaxGuests < guests.MinGuests);
                var document = Generate.A<Inferred.Document>(o => o.Where(t => t.DeletedAt).Breaks(Rule.Inferred));
                Assert.True(document.DeletedAt < document.UpdatedAt);
                var account = Generate.A<Inferred.Account>(o => o.Where(t => t.ConfirmEmail).Breaks(Rule.Inferred));
                Assert.NotNull(account.ConfirmEmail);
                Assert.NotEqual(account.Email, account.ConfirmEmail);
                var password = Generate.A<Inferred.Account>(o => o.Where(t => t.ConfirmPassword).Breaks(Rule.Inferred));
                Assert.NotEqual(password.Password, password.ConfirmPassword);
                var cart = Generate.A<Inferred.Cart>(o => o.Where(t => t.ItemCount).Breaks(Rule.Inferred));
                Assert.Equal(cart.Items.Count + 1, cart.ItemCount);
                var invoice = Generate.A<Inferred.Invoice>(o => o.Where(t => t.Total).Breaks(Rule.Inferred));
                Assert.Equal(invoice.Lines.Sum(line => line.Amount) + 1, invoice.Total);
                var category = Generate.A<Inferred.Category>(o => o.Where(t => t.ParentId).Breaks(Rule.Inferred));
                Assert.NotNull(category.Parent);
                Assert.NotEqual(category.Parent.Id, category.ParentId);
                var loop = Generate.A<Inferred.Category>(o => o.Where(t => t.Parent).Breaks(Rule.Inferred));
                Assert.Same(loop, loop.Parent);
                Assert.NotNull(Generate.A<Inferred.Folder>(o => o.Where(t => t.ParentId).Breaks(Rule.Inferred)).ParentId);
                var person = Generate.A<Inferred.Person>(o => o.Where(t => t.FullName).Breaks(Rule.Inferred));
                Assert.NotEqual($"{person.FirstName} {person.LastName}", person.FullName);
                var born = Generate.A<Inferred.Person>(o => o.Where(t => t.DateOfBirth).Breaks(Rule.Inferred)).DateOfBirth;
                Assert.InRange(born, new DateOnly(1905, 1, 1), new DateOnly(1925, 1, 1));
                var amount = Generate.A<Inferred.Charge>(o => o.Where(t => t.Amount).Breaks(Rule.Inferred)).Amount;
                Assert.NotEqual(decimal.Round(amount, 4), amount);
                Assert.InRange(Generate.A<Inferred.Location>(o => o.Where(t => t.Latitude).Breaks(Rule.Inferred)).Latitude, 91, 179);
            }
        }

        [VerifyTest]
        public void A_type_with_both_kinds_of_rule_breaks_only_the_declared_ones()
        {
            using var scope = Generate.Scope(73);

            var stays = Enumerable.Range(0, 100).Select(_ => Generate.A<Stay>(Validity.Invalid)).ToList();

            Assert.All(stays, stay =>
            {
                Assert.Equal("Guests", Assert.Single(Errors(stay)));
                Assert.True(stay.CheckOut >= stay.CheckIn);
            });
        }

        [VerifyTest]
        public void A_nullable_annotation_alone_is_not_a_rule()
        {
            using var scope = Generate.Scope(74);

#pragma warning disable VGD0013, VGD0014
            var call = Assert.Throws<InvalidOperationException>(() => Generate.A<Note>(Validity.Invalid));
            var member = Assert.Throws<InvalidOperationException>(() => Generate.A<Note>(o => o.Where(t => t.Body).Invalid()));
            var rule = Assert.Throws<InvalidOperationException>(() => Generate.A<Buyer>(o => o.Where(t => t.Name).Breaks(Rule.Range)));
#pragma warning restore VGD0013, VGD0014

            Assert.StartsWith("Generate.A<VerificationGlue.Data.Specs.Invalid.Note>(Validity.Invalid) at ValiditySpecs.cs:", call.Message, StringComparison.Ordinal);
            Assert.EndsWith("asks for an invalid VerificationGlue.Data.Specs.Invalid.Note, and VerificationGlue.Data.Specs.Invalid.Note and the types its plan reaches have no declared rule that the generator can break. A nullable annotation alone is not a rule. Add a validation attribute or a validator to a member, or remove Validity.Invalid.", call.Message, StringComparison.Ordinal);
            Assert.EndsWith("asks Invalid() of 'Body', and the plan has no declared rule at that path that it can break. 'Body' has no rule that the generator can break. A nullable annotation alone is not a rule. Add a validation attribute or a validator rule to the member.", member.Message, StringComparison.Ordinal);
            Assert.EndsWith("asks Breaks(Rule.Range) of 'Name', and the plan has no Range rule at that path that it can break. The rules of 'Name' that the generator can break are [Required], [StringLength].", rule.Message, StringComparison.Ordinal);
            Assert.All(Enumerable.Range(0, 100).Select(_ => Generate.A<Note>()), note => Assert.NotNull(note.Title));
        }

        [VerifyTest]
        public void A_member_that_a_guard_clause_reads_is_not_broken_because_construction_would_throw()
        {
            using var scope = Generate.Scope(75);

            Assert.All(Enumerable.Range(0, 100).Select(_ => Generate.A<Crate>(Validity.Invalid)), crate =>
            {
                Assert.True(crate.Weight >= 0);
                Assert.True(crate.Boxes is < 1 or > 5, crate.Boxes.ToString(CultureInfo.InvariantCulture));
            });
#pragma warning disable VGD0014
            Assert.Throws<InvalidOperationException>(() => Generate.A<Crate>(o => o.Where(t => t.Weight).Invalid()));
#pragma warning restore VGD0014
        }

        [VerifyTest]
        public void A_key_is_broken_by_a_copy_of_a_value_made_before_in_the_scope()
        {
            using var scope = Generate.Scope(76);

            var none = Assert.Throws<InvalidOperationException>(() => Generate.A<Entities.Product>(o => o.Where(t => t.Sku).Breaks(Rule.Key)));
            Assert.Contains("the scope made none. Make one first.", none.Message, StringComparison.Ordinal);
            var first = Generate.A<Entities.Product>();

            var copy = Generate.A<Entities.Product>(o => o.Where(t => t.Sku).Breaks(Rule.Key));

            Assert.Equal(first.Sku, copy.Sku);
        }

        [VerifyTest]
        public void A_Generate_parameter_with_Validity_Invalid_breaks_a_rule_of_its_own_attributes_or_of_its_value()
        {
            using var scope = Generate.Scope(77);
            const string Method = "M:VerificationGlue.Data.Specs.Invalid.Parameters.Take(System.Int32,VerificationGlue.Data.Specs.Invalid.Item)";
            var invalid = new GenerateAttribute { Validity = Validity.Invalid };

            var quantity = Generate.Parameter<int>(Method + "#quantity", "quantity", invalid);
            var item = Generate.Parameter<Item>(Method + "#item", "item", invalid);
            var valid = Generate.Parameter<int>(Method + "#quantity", "quantity");

            Assert.True(quantity is 0 or 11, quantity.ToString(CultureInfo.InvariantCulture));
            Assert.Single(Errors(item));
            Assert.InRange(valid, 1, 10);
        }

        [VerifyTest]
        public void A_pattern_rule_is_broken_by_a_string_one_character_from_a_match()
        {
            using var scope = Generate.Scope(78);

            var codes = Enumerable.Range(0, 100).Select(_ => Generate.A<Address>(o => o.Where(t => t.PostalCode).Breaks(Rule.RegularExpression)).PostalCode).ToList();

            Assert.All(codes, code =>
            {
                Assert.DoesNotMatch(@"^\d{5}$", code);
                Assert.InRange(code.Length, 4, 6);
            });
        }

        [VerifyTest]
        public void Each_rule_of_the_other_spec_types_breaks_alone_as_their_validators_check_it()
        {
            using var scope = Generate.Scope(79);
            var eShop = new CreateOrderCommandValidator(NullLogger<CreateOrderCommandValidator>.Instance);
            var listings = new Regexes.ListingValidator();
            var sku = new Regex(@"^[A-Z]{2}-\d{5}$");
            var color = new Regex("^#[0-9a-f]{6}$");

            for (var run = 0; run < Runs; run++)
            {
                // Must(BeValidExpirationDate) compares with the clock, so the plan does not read it, and a valid value can fail it.
                Assert.Single(eShop.Validate(Generate.A<CreateOrderCommand>(Validity.Invalid)).Errors, error => error.ErrorMessage != CreateOrderCommandValidator.ExpirationMessage);
                Assert.Single(listings.Validate(Generate.A<Regexes.Listing>(Validity.Invalid)).Errors);
                Assert.Single(Results(Generate.A<Declared.Member>(Validity.Invalid)));
                var product = Generate.A<Regexes.Product>(Validity.Invalid);
                Assert.Equal(1, Results(product).Count + (sku.IsMatch(product.Sku) ? 0 : 1) + (color.IsMatch(product.Color) ? 0 : 1));
                Assert.False(Enum.IsDefined(Generate.A<Declared.Parcel>(Validity.Invalid).Grade));
                Assert.DoesNotMatch(@"^[A-Z]{2}-\d{5}$", Generate.A<Regexes.Shipment>(Validity.Invalid).Tracking);
                Generate.A<Declared.Listing>(Validity.Invalid);
                Generate.A<Declared.Booking>(Validity.Invalid);
                Generate.A<Entities.Order>(Validity.Invalid);
            }
        }

        [VerifyTest]
        public void An_undefined_validity_or_rule_throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Generate.A<Item>((Validity)2));
            Assert.Throws<ArgumentOutOfRangeException>(() => Generate.A<Item>(o => o.Where(t => t.Sku).Breaks((Rule)99)));
        }

        internal static List<ValidationResult> Results(object value)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(value, new ValidationContext(value), results, validateAllProperties: true);
            return results;
        }

        /// <summary>The path of each member that breaks a DataAnnotations rule, in the value and in each value of this namespace below it.</summary>
        internal static List<string> Errors(object value, string path = "")
        {
            string Join(string name) => path.Length == 0 ? name : path + "." + name;
            var errors = Results(value).SelectMany(result => result.MemberNames).Select(Join).ToList();
            foreach (var property in value.GetType().GetProperties())
            {
                switch (property.GetValue(value))
                {
                    case System.Collections.IEnumerable items and not string:
                        var index = 0;
                        foreach (var item in items)
                        {
                            if (item?.GetType().Namespace == typeof(Basket).Namespace)
                            {
                                errors.AddRange(Errors(item!, $"{Join(property.Name)}[{index}]"));
                            }

                            index++;
                        }

                        break;
                    case { } inner when inner.GetType().Namespace == typeof(Basket).Namespace:
                        errors.AddRange(Errors(inner, Join(property.Name)));
                        break;
                }
            }

            return errors;
        }

        internal static List<GeneratedValue> Listen(Action make)
        {
            var previous = GenerateReports.Listener;
            var collector = new Collector();
            GenerateReports.Listener = collector;
            try
            {
                make();
            }
            finally
            {
                GenerateReports.Listener = previous;
            }

            return collector.Values;
        }

        private sealed class Collector : IGenerateListener
        {
            public List<GeneratedValue> Values { get; } = [];

            public void Generated(GeneratedValue value) => Values.Add(value);
        }
    }
}
