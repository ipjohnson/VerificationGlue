using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using VerificationGlue.Data.Specs.Guessing;

namespace VerificationGlue.Data.Specs.Guessing
{
    public sealed class Employee
    {
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public Employee? Manager { get; set; }
        public DateOnly HiredOn { get; set; }
        public DateOnly? TerminatedOn { get; set; }
        [Range(30_000, 400_000)] public decimal Salary { get; set; }
        public string Status { get; set; } = "";
    }

    public static class Payroll
    {
        public static bool IsPaid(Employee employee) => employee.Status switch
        {
            "Active" or "OnLeave" => true,
            _ => false,
        };
    }

    public sealed class Signup
    {
        public string FirstName { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public string ShippingAddressLine1 { get; set; } = "";
        public string CountryCode { get; set; } = "";
        public string Website { get; set; } = "";
        public string IpAddress { get; set; } = "";
        public string Code { get; set; } = "";
        public bool IsActive { get; set; }
        public Guid Id { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime DateOfBirth { get; set; }
        public List<string> Tags { get; set; } = [];
    }

    public sealed class Parcel
    {
        public int PriceCents { get; set; }
        public int Zip { get; set; }
        public decimal WeightKg { get; set; }
        public TimeSpan Timeout { get; set; }
        public int Rating { get; set; }
        [StringLength(8)] public string Motto { get; set; } = "";
        [StringLength(40, MinimumLength = 30)] public string Slogan { get; set; } = "";
    }

    public sealed class Ranged
    {
        [Range(2020, 2030)] public int ModelYear { get; set; }
        [Range(0.1, 0.9)] public decimal Level { get; set; }
        [Range(0.25, 0.75)] public double Priority { get; set; }
        [Range(2.5, 4.5)] public decimal Rank { get; set; }
        [Range(0.5, 3.5)] public int Index { get; set; }
    }
}

namespace VerificationGlue.Data.Specs
{
    /// <summary>The values that the guessed patterns of generated plans give, run on the JIT.</summary>
    public class GuessedPatternSpecs
    {
        private const int Runs = 200;

        [VerifyTest]
        public void The_employee_of_the_worked_example_gets_the_values_the_design_describes()
        {
            using var scope = Generate.Scope(4127);
            var employees = Generate.Many<Employee>(Runs);
            var reference = DateOnly.FromDateTime(Dates.Reference);

            static string Domain(string email) => email[(email.IndexOf('@') + 1)..];

            static string Local(string name) => new(name.ToLowerInvariant().Where(char.IsAsciiLetterLower).ToArray());

            Assert.All(employees, employee =>
            {
                Assert.Matches(@"^[A-Z]\S* [A-Z]\S*$", employee.Name);
                var names = employee.Name.Split(' ');
                Assert.Matches(@"^[a-z0-9._]+@[a-z]+\.example\.(com|org|net)$", employee.Email);
                Assert.True(
                    employee.Email.Contains(Local(names[1]), StringComparison.Ordinal) || employee.Email.StartsWith(Local(names[0]), StringComparison.Ordinal),
                    $"{employee.Email} is built from {employee.Name}");
                Assert.True(employee.HiredOn < reference);
                if (employee.TerminatedOn is { } terminated)
                {
                    Assert.InRange(terminated, employee.HiredOn, reference);
                }

                Assert.InRange(employee.Salary, 30_000m, 250_000m);
                Assert.Equal(decimal.Truncate(employee.Salary), employee.Salary);
                Assert.Contains(employee.Status, new[] { "Active", "OnLeave" });
                if (employee.Manager is { } manager)
                {
                    Assert.Equal(Domain(employee.Email), Domain(manager.Email));
                    Assert.Null(manager.Manager);
                }
            });

            Assert.InRange(employees.Count(employee => employee.TerminatedOn is null), Runs * 6 / 10, Runs * 95 / 100);
            Assert.Contains(employees, employee => employee.TerminatedOn is not null);
            Assert.Contains(employees, employee => employee.Manager is not null);
            Assert.True(employees.Select(employee => Domain(employee.Email)).Distinct().Count() > Runs / 2);
        }

        [VerifyTest]
        public void Names_give_phones_addresses_codes_urls_reserved_addresses_bools_ids_and_dates()
        {
            using var scope = Generate.Scope(58213);
            var signups = Generate.Many<Signup>(Runs);

            Assert.All(signups, signup =>
            {
                Assert.Matches("^[A-Z][a-z]+$", signup.FirstName);
                Assert.Matches(@"555[-. ]01\d\d$", signup.PhoneNumber);
                Assert.Matches(@"^(\d{1,4} |PO Box \d{4}$)", signup.ShippingAddressLine1);
                Assert.Matches("^[A-Z]{2}$", signup.CountryCode);
                Assert.StartsWith("https://example.", signup.Website, StringComparison.Ordinal);
                var ip = IPAddress.Parse(signup.IpAddress).GetAddressBytes();
                Assert.Contains($"{ip[0]}.{ip[1]}.{ip[2]}", new[] { "192.0.2", "198.51.100", "203.0.113" });
                Assert.Matches("^[A-Z0-9]{4,8}$", signup.Code);
                Assert.Equal(7, signup.Id.Version);
                Assert.True(signup.ExpiresAt > Dates.Reference);
                Assert.InRange(Dates.Reference.Year - signup.DateOfBirth.Year, 18, 91);
                Assert.All(signup.Tags, tag => Assert.Matches("^[a-z]+$", tag));
            });
            Assert.Contains(signups, signup => signup.IsActive);
            Assert.Contains(signups, signup => !signup.IsActive);
        }

        [VerifyTest]
        public void Units_member_types_and_lengths_give_numbers_in_range_and_strings_that_fit()
        {
            using var scope = Generate.Scope(43215);
            var parcels = Generate.Many<Parcel>(Runs);

            Assert.All(parcels, parcel =>
            {
                Assert.InRange(parcel.PriceCents, 1, 100_000);
                Assert.InRange(parcel.Zip, 10_000, 99_999);
                Assert.InRange(parcel.WeightKg, 0.1m, 200m);
                Assert.True(decimal.Round(parcel.WeightKg, 2) == parcel.WeightKg, parcel.WeightKg.ToString(CultureInfo.InvariantCulture));
                Assert.InRange(parcel.Timeout, TimeSpan.FromSeconds(1), TimeSpan.FromHours(1));
                Assert.InRange(parcel.Rating, 1, 5);
                Assert.InRange(parcel.Motto.Length, 1, 8);
                Assert.InRange(parcel.Slogan.Length, 30, 40);
                Assert.Equal(parcel.Slogan.Trim(), parcel.Slogan);
            });
        }

        [VerifyTest]
        public void A_Range_holds_for_a_year_and_for_bounds_finer_than_the_scale_of_the_pattern()
        {
            using var scope = Generate.Scope(2020);
            var values = Generate.Many<Ranged>(Runs);

            Assert.All(values, value =>
            {
                Assert.InRange(value.ModelYear, 2020, 2030);
                Assert.InRange(value.Level, 0.1m, 0.9m);
                Assert.InRange(value.Priority, 0.25, 0.75);
                Assert.InRange(value.Rank, 2.5m, 4.5m);
                Assert.InRange(value.Index, 1, 3);
            });
            Assert.True(values.Select(value => value.Level).Distinct().Count() > 2);
            Assert.True(values.Select(value => value.Priority).Distinct().Count() > 2);
        }

        [VerifyTest]
        public void A_seed_replays_the_same_guessed_values()
        {
            static string Describe(Signup signup) =>
                $"{signup.FirstName}|{signup.PhoneNumber}|{signup.ShippingAddressLine1}|{signup.Website}|{signup.Code}|{signup.Id}|{string.Join(",", signup.Tags)}";

            string Run()
            {
                using var scope = Generate.Scope(614);
                return Describe(Generate.A<Signup>());
            }

            Assert.Equal(Run(), Run());
        }
    }
}
