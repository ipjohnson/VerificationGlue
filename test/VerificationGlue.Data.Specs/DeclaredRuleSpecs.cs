using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ValidationModules;
using VM = ValidationModules.Constraints;

namespace VerificationGlue.Data.Specs.Declared
{
    public enum Grade { Low, Medium, High }

    public sealed class SignUp
    {
        [Required] public string? Nickname { get; set; }
        [Required] public int? Age { get; set; }
        [Required, EmailAddress, StringLength(30)] public string Email { get; set; } = "";
        [Phone] public string Mobile { get; set; } = "";
        [Url] public string Website { get; set; } = "";
        [CreditCard] public string Card { get; set; } = "";
        [Range(18, 65)] public int Years { get; set; }
        [Range(0.5, 2.5)] public double Factor { get; set; }
        [Range(typeof(decimal), "0.01", "99.99")] public decimal Price { get; set; }
        [Range(1, 10, MinimumIsExclusive = true, MaximumIsExclusive = true)] public int Inside { get; set; }
        [Range(0.0, 1.0, MinimumIsExclusive = true)] public double Share { get; set; }
        [Range(typeof(DateTime), "2024-01-01", "2024-12-31")] public DateTime Booked { get; set; }
        [Range(typeof(TimeSpan), "00:10:00", "02:00:00")] public TimeSpan Slot { get; set; }
        [StringLength(12, MinimumLength = 4)] public string Code { get; set; } = "";
        [MinLength(30)] public string Remark { get; set; } = "";
        [MaxLength(8)] public string FirstName { get; set; } = "";
        [Length(2, 3)] public List<string> Tags { get; set; } = [];
        [MinLength(2), MaxLength(4)] public string[] Labels { get; set; } = [];
        [AllowedValues("draft", "active")] public string State { get; set; } = "";
        [AllowedValues(1, 2, 3)] public int Tier { get; set; }
        [AllowedValues(Grade.Low, Grade.High)] public Grade Priority { get; set; }
        [DeniedValues("admin", "root")] public string Username { get; set; } = "";
        [DeniedValues(Grade.Medium)] public Grade Other { get; set; }
        [Base64String, StringLength(16)] public string Payload { get; set; } = "";
        [FileExtensions(Extensions = "pdf,docx")] public string Attachment { get; set; } = "";
    }

    public sealed record Member([property: Required] string? Name, [property: Range(1, 5)] int Rank, [property: StringLength(6)] string Nickname);

    public sealed class Listing
    {
        [VM.Required] public string? Title { get; set; }
        [VM.StringLength(20, Min = 5)] public string Summary { get; set; } = "";
        [VM.StringLength(Min = 3)] public string Remark { get; set; } = "";
        [VM.Range(10, 20)] public int Stock { get; set; }
        [VM.Range("0.5", "1.5")] public decimal Weight { get; set; }
        [VM.Range(Min = 100)] public int Views { get; set; }
        [VM.Range(0, 10, ExclusiveMax = true)] public int Below { get; set; }
        [VM.MultipleOf(5)] public int Pack { get; set; }
        [VM.Range(1, 2), VM.MultipleOf("0.25")] public decimal Step { get; set; }
        [VM.EmailAddress] public string Contact { get; set; } = "";
        [VM.Phone] public string Reach { get; set; } = "";
        [VM.Url] public string Site { get; set; } = "";
        [VM.CreditCard] public string Pan { get; set; } = "";
        [VM.Base64String] public string Blob { get; set; } = "";
        [VM.FileExtensions(Extensions = "csv")] public string Export { get; set; } = "";
        [VM.FileExtensions] public string Image { get; set; } = "";
        [VM.AllowedValues("new", "used")] public string Condition { get; set; } = "";
        [VM.DeniedValues(0)] public int Slot { get; set; }
        [VM.EnumDefined] public Grade Grade { get; set; }
        [VM.ItemCount(2, 3), VM.UniqueItems] public List<Grade> Grades { get; set; } = [];
        [VM.ItemCount(max: 2)] public Grade[] Few { get; set; } = [];
    }

    public sealed class Booking
    {
        public string? Guest { get; set; }
        public int Guests { get; set; }
        public decimal Rate { get; set; }
        public decimal Discount { get; set; }
        public List<string>? Requests { get; set; }
        public string? Room { get; set; }
        public string Code { get; set; } = "";
        public List<byte> Nights { get; set; } = [];
    }

    public sealed class BookingRules : IValidationRulesFor<Booking>
    {
        public static void Describe(ValidationRules<Booking> rules, Booking x)
        {
            rules.Require(x.Guest).Length(2, 12);
            rules.Range(x.Guests, 1, 4);
            rules.RangeAtLeast(x.Rate, 50m);
            rules.RangeAtMost(x.Discount, 0.5m);
            rules.Count(x.Requests, 1, 2);
            rules.AllowedValues(x.Room, "single", "double");
            rules.For(x.Code, field: "code").Length(3, 6);
            rules.Unique(x.Nights);
        }
    }

    public sealed class Parcel
    {
        [JsonRequired] public string? Id { get; set; }
        [JsonRequired] public int? Weight { get; set; }
        [JsonConverter(typeof(JsonStringEnumConverter<Grade>))] public Grade Grade { get; set; }
        public Box Box { get; set; } = null!;
    }

    [JsonDerivedType(typeof(SmallBox), "small")]
    [JsonDerivedType(typeof(LargeBox), "large")]
    public abstract class Box;

    public sealed class SmallBox : Box
    {
        public int Side { get; set; }
    }

    public sealed class LargeBox : Box
    {
        public int Width { get; set; }
    }

    public sealed class Crate : Box;

    [JsonSerializable(typeof(Parcel))]
    internal sealed partial class ParcelContext : JsonSerializerContext;

    public enum TicketPriority { Minor, Major, Blocker }

    public static class Channels
    {
        public const string Web = "web";
        public const string Chat = "chat";
    }

    public sealed class Ticket
    {
        public string Status { get; set; } = "";
        public string Priority { get; set; } = "";
        public string Channel { get; set; } = "";
    }

    public static class Router
    {
        public static int Route(Ticket ticket) => ticket.Status switch
        {
            "Open" => 1,
            "Waiting" or "Closed" => 2,
            _ => 0,
        };
    }

    /// <summary>
    /// The facts of items 1, 3, 9 and 10 of "Facts from the user's code" in docs/design/generated-data.md, run on the
    /// JIT. Each spec makes many values from one seed and checks that every one passes the rules the type declares.
    /// </summary>
    public class DeclaredRuleSpecs
    {
        private const int Runs = 200;

        [VerifyTest]
        public void A_value_passes_each_DataAnnotations_attribute_of_its_type_as_Validator_checks_it()
        {
            using var scope = Generate.Scope(11);
            var signUps = Generate.Many<SignUp>(Runs);
            var members = Generate.Many<Member>(Runs);

            Assert.All(signUps.Cast<object>().Concat(members), Valid);
            Assert.Contains(signUps, signUp => signUp.Priority == Grade.High);
            Assert.Contains(signUps, signUp => signUp.Tier == 3);
            Assert.All(signUps, signUp => Assert.NotEqual(Grade.Medium, signUp.Other));
            Assert.All(signUps, signUp => Assert.InRange(signUp.Inside, 2, 9));
        }

        [VerifyTest]
        public void A_value_passes_each_ValidationModules_attribute_read_by_name()
        {
            using var scope = Generate.Scope(12);
            var listings = Generate.Many<Listing>(Runs);

            Assert.All(listings, listing =>
            {
                Assert.False(string.IsNullOrWhiteSpace(listing.Title));
                Assert.InRange(listing.Summary.Length, 5, 20);
                Assert.True(listing.Remark.Length >= 3, listing.Remark);
                Assert.InRange(listing.Stock, 10, 20);
                Assert.InRange(listing.Weight, 0.5m, 1.5m);
                Assert.True(listing.Views >= 100, listing.Views.ToString(CultureInfo.InvariantCulture));
                Assert.InRange(listing.Below, 0, 9);
                Assert.Equal(0, listing.Pack % 5);
                Assert.InRange(listing.Step, 1m, 2m);
                Assert.Equal(0m, listing.Step % 0.25m);
                Assert.True(new EmailAddressAttribute().IsValid(listing.Contact), listing.Contact);
                Assert.True(new PhoneAttribute().IsValid(listing.Reach), listing.Reach);
                Assert.True(new UrlAttribute().IsValid(listing.Site), listing.Site);
                Assert.True(new CreditCardAttribute().IsValid(listing.Pan), listing.Pan);
                Assert.True(new Base64StringAttribute().IsValid(listing.Blob), listing.Blob);
                Assert.EndsWith(".csv", listing.Export, StringComparison.Ordinal);
                Assert.Contains(Path.GetExtension(listing.Image), new[] { ".png", ".jpg", ".jpeg", ".gif" });
                Assert.Contains(listing.Condition, new[] { "new", "used" });
                Assert.NotEqual(0, listing.Slot);
                Assert.True(Enum.IsDefined(listing.Grade));
                Assert.InRange(listing.Grades.Count, 2, 3);
                Assert.Equal(listing.Grades.Count, listing.Grades.Distinct().Count());
                Assert.InRange(listing.Few.Length, 1, 2);
            });
        }

        [VerifyTest]
        public void A_value_passes_the_rules_of_a_ValidationModules_rules_class()
        {
            using var scope = Generate.Scope(13);
            var bookings = Generate.Many<Booking>(Runs);

            Assert.All(bookings, booking =>
            {
                Assert.NotNull(booking.Guest);
                Assert.InRange(booking.Guest.Length, 2, 12);
                Assert.InRange(booking.Guests, 1, 4);
                Assert.True(booking.Rate >= 50m, booking.Rate.ToString(CultureInfo.InvariantCulture));
                Assert.True(booking.Discount <= 0.5m, booking.Discount.ToString(CultureInfo.InvariantCulture));
                if (booking.Requests is { } requests)
                {
                    Assert.InRange(requests.Count, 1, 2);
                }

                if (booking.Room is { } room)
                {
                    Assert.Contains(room, new[] { "single", "double" });
                }

                Assert.InRange(booking.Code.Length, 3, 6);
                Assert.Equal(booking.Nights.Count, booking.Nights.Distinct().Count());
            });
        }

        [VerifyTest]
        public void A_type_that_a_JsonSerializable_context_lists_gets_a_plan_whose_values_round_trip_through_the_context()
        {
            using var scope = Generate.Scope(14);
            Assert.NotNull(Plans<Parcel>.Instance);

            var parcels = Enumerable.Range(0, Runs).Select(_ => Unnamed<Parcel>()).ToList();

            Assert.All(parcels, parcel =>
            {
                Assert.NotNull(parcel.Id);
                Assert.NotNull(parcel.Weight);
                Assert.IsNotType<Crate>(parcel.Box);
                var json = JsonSerializer.Serialize(parcel, ParcelContext.Default.Parcel);
                Assert.Contains($"\"Grade\":\"{parcel.Grade}\"", json, StringComparison.Ordinal);
                var read = JsonSerializer.Deserialize(json, ParcelContext.Default.Parcel)!;
                Assert.Equal((parcel.Id, parcel.Weight, parcel.Grade, parcel.Box.GetType()), (read.Id, read.Weight, read.Grade, read.Box.GetType()));
            });
            Assert.Contains(parcels, parcel => parcel.Box is SmallBox);
            Assert.Contains(parcels, parcel => parcel.Box is LargeBox);
        }

        [VerifyTest]
        public void A_string_member_gets_the_switch_arms_enum_members_or_const_fields_that_the_code_gives_it()
        {
            using var scope = Generate.Scope(15);
            var tickets = Generate.Many<Ticket>(Runs);

            Assert.Equal(["Closed", "Open", "Waiting"], tickets.Select(ticket => ticket.Status).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(["Blocker", "Major", "Minor"], tickets.Select(ticket => ticket.Priority).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(["chat", "web"], tickets.Select(ticket => ticket.Channel).Distinct().Order(StringComparer.Ordinal));
        }

        private static void Valid(object value)
        {
            var results = new List<ValidationResult>();
            Assert.True(
                Validator.TryValidateObject(value, new ValidationContext(value), results, validateAllProperties: true),
                string.Join("; ", results.Select(result => $"{string.Join(", ", result.MemberNames)}: {result.ErrorMessage}")));
        }

        /// <summary>A value from <c>Plans&lt;T&gt;</c>. A call in a generic method names no type, so it adds no plan.</summary>
        private static T Unnamed<T>() => Generate.A<T>();
    }
}
