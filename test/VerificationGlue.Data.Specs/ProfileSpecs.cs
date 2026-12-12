using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VerificationGlue.Data.Specs.Invalid;

namespace VerificationGlue.Data.Specs.Profiled
{
    public sealed class Booking
    {
        [Range(5, 9)] public int Guests { get; set; }
        [Range(0.5, 2.5)] public decimal Factor { get; set; }
        [Range(typeof(DateTime), "2024-01-01", "2024-12-31")] public DateTime Booked { get; set; }
        [StringLength(12, MinimumLength = 4)] public string Title { get; set; } = "";
        [MaxLength(3)] public List<string> Tags { get; set; } = [];
        [MinLength(2)] public List<int> Scores { get; set; } = [];
        public string? Nickname { get; set; }
    }

    public sealed class Contact
    {
        [Required, MaxLength(8)] public string FirstName { get; set; } = "";
        [StringLength(30)] public string LastName { get; set; } = "";
        public string Comment { get; set; } = "";
        [EmailAddress] public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Website { get; set; } = "";
    }

    /// <summary>A type with no person shape, so its first name is free text.</summary>
    public sealed class Card
    {
        [Required, MaxLength(8)] public string FirstName { get; set; } = "";
        [StringLength(30)] public string Company { get; set; } = "";
        public string Comment { get; set; } = "";
        [EmailAddress] public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
    }

    public sealed class Ticket
    {
        [Key, Range(1, 1000)] public int Id { get; set; }
    }

    public static class Parameters
    {
        public static void Take([Generate(Profile = Profiles.Boundary)] Booking booking)
        {
        }
    }

    /// <summary>
    /// "Profiles" in docs/design/generated-data.md, run through the plans that the generator writes for this project:
    /// each profile draws other values from the same plan, chosen by a scope, a <c>[Generate]</c> parameter or the
    /// default.
    /// </summary>
    public class ProfileSpecs
    {
        private const int Runs = 200;

        [VerifyTest]
        public void Boundary_gives_the_edges_of_each_rule_and_every_value_still_passes_its_rules()
        {
            using var scope = Generate.Scope(3, profile: Profiles.Boundary);

            var bookings = Generate.Many<Booking>(Runs);

            Assert.Equal([5, 9], bookings.Select(booking => booking.Guests).Distinct().Order());
            Assert.Equal(["0.50", "2.50"], bookings.Select(booking => booking.Factor.ToString(CultureInfo.InvariantCulture)).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal([new DateTime(2024, 1, 1), new DateTime(2024, 12, 31)], bookings.Select(booking => booking.Booked).Distinct().Order());
            Assert.Equal([4, 12], bookings.Select(booking => booking.Title.Length).Distinct().Order());
            Assert.Equal([0, 3], bookings.Select(booking => booking.Tags.Count).Distinct().Order());
            Assert.Equal([2, 5], bookings.Select(booking => booking.Scores.Count).Distinct().Order());
            Assert.Equal([0, 100], bookings.SelectMany(booking => booking.Scores).Distinct().Order());
            Assert.InRange(bookings.Count(booking => booking.Nickname is null), Runs / 4, Runs * 3 / 4);
            Assert.All(bookings, booking => Assert.True(Validator.TryValidateObject(booking, new ValidationContext(booking), null, validateAllProperties: true)));
        }

        [VerifyTest]
        public void Typical_spreads_across_each_rule_and_a_nullable_value_is_null_about_one_time_in_ten()
        {
            using var scope = Generate.Scope(3);

            var bookings = Generate.Many<Booking>(Runs);

            Assert.Equal(Profiles.Typical, scope.Profile);
            Assert.Equal([5, 6, 7, 8, 9], bookings.Select(booking => booking.Guests).Distinct().Order());
            Assert.True(bookings.Select(booking => booking.Title.Length).Distinct().Count() > 2);
            Assert.InRange(bookings.Count(booking => booking.Nickname is null), 5, 40);
        }

        [VerifyTest]
        public void Boundary_with_Invalid_gives_a_value_just_past_an_edge_of_the_broken_rule_and_the_edges_of_the_rest()
        {
            using var scope = Generate.Scope(4, profile: Profiles.Boundary);

            var guests = Enumerable.Range(0, Runs).Select(_ => Generate.A<Booking>(o => o.Where(t => t.Guests).Invalid())).ToList();
            var titles = Enumerable.Range(0, Runs).Select(_ => Generate.A<Booking>(o => o.Where(t => t.Title).Invalid())).ToList();

            Assert.Equal([4, 10], guests.Select(booking => booking.Guests).Distinct().Order());
            Assert.All(guests, booking => Assert.Contains(booking.Title.Length, new[] { 4, 12 }));
            Assert.Equal([3, 13], titles.Select(booking => booking.Title.Length).Distinct().Order());
            Assert.All(titles, booking => Assert.Contains(booking.Guests, new[] { 5, 9 }));
            Assert.All(guests.Concat(titles), booking =>
            {
                var results = new List<ValidationResult>();
                Assert.False(Validator.TryValidateObject(booking, new ValidationContext(booking), results, validateAllProperties: true));
                Assert.Single(results);
            });
        }

        [VerifyTest]
        public void A_unique_member_under_boundary_draws_again_under_typical_once_both_edges_are_taken()
        {
            using var scope = Generate.Scope(5, profile: Profiles.Boundary);

            var tickets = Generate.Many<Ticket>(50);

            Assert.Equal(50, tickets.Select(ticket => ticket.Id).Distinct().Count());
            Assert.All(tickets, ticket => Assert.InRange(ticket.Id, 1, 1000));
            Assert.Contains(tickets, ticket => ticket.Id is 1 or 1000);
        }

        [VerifyTest]
        public void Realistic_gives_com_domains_and_phone_numbers_outside_the_range_reserved_for_fiction()
        {
            List<Contact> realistic;
            using (Generate.Scope(6, profile: Profiles.Realistic))
            {
                realistic = Generate.Many<Contact>(Runs);
            }

            List<Contact> typical;
            using (Generate.Scope(6))
            {
                typical = Generate.Many<Contact>(Runs);
            }

            var domains = Locales.English.RealisticEmailDomains;
            Assert.All(realistic, contact =>
            {
                Assert.Contains(contact.Email[(contact.Email.IndexOf('@') + 1)..], domains);
                Assert.Contains(new Uri(contact.Website).Host, domains);
                Assert.DoesNotMatch(@"555[ .-]01\d\d$", contact.Phone);
                Assert.Matches(@"^(\+1 )?\(?[24678]\d\d\)?[ .-]\d{3}[ .-]\d{4}$|^8\d2-\d{4}$", contact.Phone);
            });
            Assert.True(realistic.Select(contact => contact.Phone[..3]).Distinct().Count() > 3);
            Assert.All(typical, contact =>
            {
                Assert.Contains(contact.Email[(contact.Email.IndexOf('@') + 1)..], Locales.English.EmailDomains);
                Assert.Contains("555", contact.Phone, StringComparison.Ordinal);
            });
            Assert.Equal(typical.Select(contact => contact.FirstName), realistic.Select(contact => contact.FirstName));
        }

        [VerifyTest]
        public void Hostile_gives_naughty_strings_that_fit_each_rule_to_free_text_and_leaves_values_with_a_form_or_a_shape()
        {
            using var scope = Generate.Scope(7, profile: Profiles.Hostile);

            var contacts = Generate.Many<Card>(Runs);
            var people = Generate.Many<Contact>(Runs);

            Assert.All(contacts, contact =>
            {
                Assert.Contains(contact.FirstName, NaughtyStrings.All);
                Assert.InRange(contact.FirstName.Length, 1, 8);
                Assert.False(string.IsNullOrWhiteSpace(contact.FirstName));
                Assert.Contains(contact.Company, NaughtyStrings.All);
                Assert.InRange(contact.Company.Length, 1, 30);
                Assert.Contains(contact.Comment, NaughtyStrings.All);
                Assert.DoesNotContain(contact.Email, NaughtyStrings.All);
                Assert.True(new EmailAddressAttribute().IsValid(contact.Email));
                Assert.Contains("555", contact.Phone, StringComparison.Ordinal);
                Assert.True(Validator.TryValidateObject(contact, new ValidationContext(contact), null, validateAllProperties: true));
            });
            Assert.All(people, person =>
            {
                Assert.DoesNotContain(person.FirstName, NaughtyStrings.All);
                Assert.True(
                    person.Email.Contains(person.FirstName.ToLowerInvariant(), StringComparison.Ordinal) ||
                    person.Email.Contains(person.LastName.ToLowerInvariant(), StringComparison.Ordinal),
                    person.Email);
                Assert.Contains(person.Comment, NaughtyStrings.All);
            });
            Assert.True(contacts.Select(contact => contact.Comment).Distinct().Count() > 50);
            Assert.Contains(contacts, contact => contact.Comment.Length > 30);
        }

        [VerifyTest]
        public void A_generate_parameter_takes_its_profile_over_the_scope_and_a_name_that_is_no_profile_throws()
        {
            const string Key = "M:VerificationGlue.Data.Specs.Profiled.Parameters.Take(VerificationGlue.Data.Specs.Profiled.Booking)#booking";
            using var scope = Generate.Scope(8);

            var bookings = Enumerable.Range(0, 40)
                .Select(seed =>
                {
                    using var each = Generate.Scope(seed);
                    return Generate.Parameter<Booking>(Key, "booking", new GenerateAttribute { Profile = "Boundary" });
                })
                .ToList();
            var thrown = Assert.Throws<ArgumentException>(() => Generate.Parameter<Booking>(Key, "booking", new GenerateAttribute { Profile = "rough" }));

            Assert.Equal([5, 9], bookings.Select(booking => booking.Guests).Distinct().Order());
            Assert.Contains("'rough' is not a profile. The profiles are typical, boundary, realistic, hostile.", thrown.Message, StringComparison.Ordinal);
        }

        [VerifyTest]
        public void A_scope_names_a_profile_ignoring_case_an_inner_scope_keeps_it_and_another_name_throws()
        {
            using var outer = Generate.Scope(9, profile: "HOSTILE");
            using var inner = Generate.Scope(10);

            Assert.Equal(Profiles.Hostile, outer.Profile);
            Assert.Equal(Profiles.Hostile, inner.Profile);
            Assert.Throws<ArgumentException>(() => Generate.Scope(11, profile: "boundry"));
            Assert.Throws<ArgumentException>(() => Generate.Scope(11, profile: " "));
            Assert.Throws<ArgumentException>(() => Profiles.UseByDefault("boundry"));
            Assert.Equal(Profiles.Typical, Profiles.Default);
            Assert.Equal([Profiles.Typical, Profiles.Boundary, Profiles.Realistic, Profiles.Hostile], Profiles.All);
        }

        [VerifyTest]
        public void A_replay_under_a_profile_makes_the_same_value()
        {
            using var scope = Generate.Scope(12, profile: Profiles.Boundary);
            Booking made = null!;

            var value = Assert.Single(ValiditySpecs.Listen(() => made = Generate.A<Booking>()));
            var replayed = (Booking)value.Replay().Value!;

            Assert.Equal(Profiles.Boundary, value.Profile);
            Assert.Equal(made.Guests, replayed.Guests);
            Assert.Equal(made.Title, replayed.Title);
            Assert.Equal(made.Tags, replayed.Tags);
            Assert.Equal(made.Nickname, replayed.Nickname);
        }

        [VerifyTest]
        public void Under_typical_a_number_takes_an_edge_at_a_first_draw_of_14_or_15_and_the_text_draws_draw_nothing()
        {
            // The first 0 is the draw of swarm testing, which turns no feature off.
            ulong[] choices = [0, 14, 15, 3, 7, 15, 14, 0];
            var context = GenerateContext.Start(GenerateSource.Replay(choices), TypeOf<Booking>.Root, instance: null, profile: Profiles.Typical);

            Assert.Equal(-5, ProfileValues.Long(context, -5, 5));
            Assert.Equal(5, ProfileValues.Long(context, -5, 5));
            Assert.Equal(2, ProfileValues.Long(context, -5, 5));
            Assert.Equal("2.50", ProfileValues.Decimal(context, 0.5m, 2.5m, 2).ToString(CultureInfo.InvariantCulture));
            Assert.Equal(-1, ProfileValues.Double(context, -1, 1));
            Assert.True(ProfileValues.IsNull(context, 1));
            Assert.Null(ProfileValues.Length(context, 1, 8));
            Assert.Null(ProfileValues.Hostile(context, 1, 8));
            Assert.Equal(choices, context.Source.Choices);
            Assert.False(context.Source.Overran);
        }

        [VerifyTest]
        public void Under_boundary_a_decimal_edge_is_the_nearest_number_of_its_scale_inside_the_range()
        {
            var context = GenerateContext.Start(GenerateSource.Replay([0, 1]), TypeOf<Booking>.Root, instance: null, profile: Profiles.Boundary);

            Assert.Equal("0.01", ProfileValues.Decimal(context, 0.001m, 2.999m, 2).ToString(CultureInfo.InvariantCulture));
            Assert.Equal("2.99", ProfileValues.Decimal(context, 0.001m, 2.999m, 2).ToString(CultureInfo.InvariantCulture));
            Assert.Throws<ArgumentOutOfRangeException>(() => context.Count(2, 5, least: 3));
        }

        [VerifyTest]
        public void Under_hostile_a_length_that_no_naughty_string_fits_draws_nothing_and_the_plan_draws_as_usual()
        {
            var context = GenerateContext.Start(new GenerateSource(14), TypeOf<Booking>.Root, instance: null, profile: Profiles.Hostile);
            var swarm = context.Source.Choices.Count;

            Assert.Null(ProfileValues.Hostile(context, 5000, 6000));
            Assert.Equal(swarm, context.Source.Choices.Count);
            Assert.All(Enumerable.Range(0, 50), _ => Assert.InRange(ProfileValues.Hostile(context, 1, 3)!.Length, 1, 3));
        }
    }
}
