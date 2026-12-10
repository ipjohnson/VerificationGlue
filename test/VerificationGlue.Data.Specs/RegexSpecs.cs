using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using FluentValidation;
using ValidationModules;
using VerificationGlue.Data.Specs.Regexes;
using VM = ValidationModules.Constraints;

namespace VerificationGlue.Data.Specs.Regexes
{
    public static partial class Patterns
    {
        [GeneratedRegex(@"^[A-Z]{2}-\d{5}$")]
        public static partial Regex Sku();

        [GeneratedRegex("^[a-z]+(-[a-z]+)*$", RegexOptions.IgnoreCase)]
        public static partial Regex Slug();
    }

    public sealed class Product
    {
        [RegularExpression(@"^[A-Z]{3}-\d{4}$")] public string Code { get; set; } = "";
        [RegularExpression("Mr|Mrs|Ms")] public string Title { get; set; } = "";
        [RegularExpression("^[a-z]+$"), StringLength(8, MinimumLength = 6)] public string Handle { get; set; } = "";
        [Required, RegularExpression("^[a-z]*$")] public string Tag { get; set; } = "";
        [RegularExpression(@"^\d{2}$"), DeniedValues("00", "11")] public string Pin { get; set; } = "";
        [VM.Pattern(typeof(Patterns), nameof(Patterns.Sku))] public string Sku { get; set; } = "";
        [VM.Pattern("^#[0-9a-f]{6}$")] public string Color { get; set; } = "";
    }

    public sealed class Listing
    {
        public string Slug { get; set; } = "";
        public string Isbn { get; set; } = "";
        public string Postcode { get; set; } = "";
        public string Reference { get; set; } = "";
        public string Initials { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public sealed class ListingValidator : AbstractValidator<Listing>
    {
        public ListingValidator()
        {
            RuleFor(x => x.Slug).NotEmpty().Matches(Patterns.Slug());
            RuleFor(x => x.Isbn).Matches(@"^97[89]\d{10}$");
            RuleFor(x => x.Postcode).Must(code => Regex.IsMatch(code, @"^[A-Z]{1,2}\d[A-Z\d]? \d[A-Z]{2}$"));
            RuleFor(x => x.Reference).Must(BeReference);
            RuleFor(x => x.Initials).Matches("^[a-z]{2,3}$", RegexOptions.IgnoreCase).MaximumLength(2);
            RuleFor(x => x.Password).NotEmpty().MinimumLength(8).Matches("[A-Z]").Matches("[a-z]").Matches("[0-9]");
        }

        private static bool BeReference(string reference) => Patterns.Sku().IsMatch(reference);
    }

    public sealed class Shipment
    {
        public string Tracking { get; set; } = "";
    }

    public sealed class ShipmentRules : IValidationRulesFor<Shipment>
    {
        public static void Describe(ValidationRules<Shipment> rules, Shipment x) => rules.Pattern(x.Tracking, Patterns.Sku);
    }
}

namespace VerificationGlue.Data.Specs
{
    /// <summary>
    /// Item 5 of "Facts from the user's code" in docs/design/generated-data.md, end to end: the plans that the generator
    /// writes draw strings from the automata of <c>[RegularExpression]</c>, a <c>[GeneratedRegex]</c> that a
    /// ValidationModules rule names, and the <c>Matches</c> and <c>Must</c> rules of a FluentValidation validator. Each
    /// value is checked with System.Text.RegularExpressions, through the validation that the code declares.
    /// </summary>
    public class RegexSpecs
    {
        [VerifyTest]
        public void Each_product_passes_its_validation_attributes_and_matches_its_GeneratedRegex()
        {
            using var scope = Generate.Scope(7);
            var products = Generate.Many<Product>(300);

            foreach (var product in products)
            {
                var results = new List<ValidationResult>();
                var valid = Validator.TryValidateObject(product, new ValidationContext(product), results, validateAllProperties: true);
                Assert.True(valid, string.Join("; ", results.Select(result => result.ErrorMessage)));
                Assert.Matches(Patterns.Sku(), product.Sku);
                Assert.Matches(new Regex("^#[0-9a-f]{6}$"), product.Color);
                Assert.InRange(product.Handle.Length, 6, 8);
                Assert.NotEqual("", product.Tag);
            }

            // "Mrs" matches the pattern, but its first match is "Mr", so [RegularExpression] rejects it.
            Assert.Equal(["Mr", "Ms"], products.Select(product => product.Title).Distinct().Order().ToList());
        }

        [VerifyTest]
        public void Each_listing_passes_its_FluentValidation_validator()
        {
            using var scope = Generate.Scope(19);
            var validator = new ListingValidator();

            foreach (var listing in Generate.Many<Listing>(300))
            {
                var result = validator.Validate(listing);
                Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(error => $"{error.PropertyName}: '{error.AttemptedValue}' {error.ErrorMessage}")));
            }
        }

        [VerifyTest]
        public void A_rules_class_pattern_draws_from_the_GeneratedRegex_it_names()
        {
            using var scope = Generate.Scope(23);

            Assert.All(Generate.Many<Shipment>(200), shipment => Assert.Matches(Patterns.Sku(), shipment.Tracking));
        }

        [VerifyTest]
        public void A_seed_replays_the_same_strings_and_a_replay_with_no_choices_gives_the_shortest()
        {
            static string Draw(long seed)
            {
                using var scope = Generate.Scope(seed);
                return string.Join(", ", Generate.Many<Product>(20).Select(product => $"{product.Code} {product.Sku} {product.Handle}"));
            }

            Assert.Equal(Draw(11), Draw(11));
            Assert.NotEqual(Draw(11), Draw(12));

            var reduced = Plans<Product>.Instance!.Create(GenerateContext.Start(GenerateSource.Replay([]), TypeOf<Product>.Root, instance: null));

            Assert.Equal(
                ("AAA-0000", "Mr", "aaaaaa", "a", "AA-00000", "#000000"),
                (reduced.Code, reduced.Title, reduced.Handle, reduced.Tag, reduced.Sku, reduced.Color));
        }
    }
}
