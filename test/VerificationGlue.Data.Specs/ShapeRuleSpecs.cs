using System.Globalization;

namespace VerificationGlue.Data.Specs.Inferred
{
    public sealed class Person
    {
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Username { get; set; } = "";
        public DateOnly DateOfBirth { get; set; }
    }

    public sealed record Contact(string Name, string Email);

    public sealed class Customer
    {
        public string Name { get; set; } = "";
        public DateOnly DateOfBirth { get; set; }
    }

    public sealed class Patient
    {
        public string Name { get; set; } = "";
        public DateOnly DateOfBirth { get; set; }
    }

    public sealed class Family
    {
        public List<Person> Children { get; set; } = [];
    }

    public sealed class Location
    {
        public string Street { get; set; } = "";
        public string City { get; set; } = "";
        public string State { get; set; } = "";
        public string PostalCode { get; set; } = "";
        public string Country { get; set; } = "";
        public string CountryCode { get; set; } = "";
        public double Latitude { get; set; }
        public double Longitude { get; set; }
    }

    public sealed record ShipTo(string Street, string City, string State, int Zip);

    public sealed class Order
    {
        public Location ShippingAddress { get; set; } = null!;
        public Location BillingAddress { get; set; } = null!;
        public List<OrderLine> Lines { get; set; } = [];
        public decimal Total { get; set; }
        public int LineCount { get; set; }
    }

    public sealed class OrderLine
    {
        public decimal Price { get; set; }
        public int Quantity { get; set; }
    }

    public sealed class Invoice
    {
        public decimal Total { get; set; }
        public InvoiceLine[] Lines { get; set; } = [];
    }

    public sealed class InvoiceLine
    {
        public decimal Amount { get; set; }
    }

    public sealed class Charge
    {
        public decimal Amount { get; set; }
        public decimal Fee { get; set; }
        public string Currency { get; set; } = "";
    }

    public sealed class Booking
    {
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }
        public DateTime StartsAt { get; set; }
        public DateTime? EndsAt { get; set; }
        public int MinGuests { get; set; }
        public int MaxGuests { get; set; }
        public decimal MinPrice { get; set; }
        public decimal MaxPrice { get; set; }
    }

    public sealed record Window(TimeOnly From, TimeOnly To);

    public sealed class Document
    {
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }
        public DateTimeOffset? DeletedAt { get; set; }
    }

    public sealed class Account
    {
        public string Password { get; set; } = "";
        public string ConfirmPassword { get; set; } = "";
        public string Email { get; set; } = "";
        public string? ConfirmEmail { get; set; }
    }

    public sealed class Cart
    {
        public int ItemCount { get; set; }
        public List<string> Items { get; set; } = [];
    }

    public sealed class Category
    {
        public int Id { get; set; }
        public int? ParentId { get; set; }
        public Category? Parent { get; set; }
    }

    public sealed class Folder
    {
        public long Id { get; set; }
        public long? ParentId { get; set; }
    }

    public sealed class Shift
    {
        public decimal Rate { get; set; }
    }
}

namespace VerificationGlue.Data.Specs.Inferred.Payroll
{
    public sealed class Timesheet
    {
        public Shift Shift { get; set; } = null!;
    }
}

namespace VerificationGlue.Data.Specs.Inferred.Billing
{
    public sealed class Statement
    {
        public Shift Shift { get; set; } = null!;
    }
}

namespace VerificationGlue.Data.Specs.Inferred
{
    /// <summary>
    /// The rules that the shape of a type and the path from the root add to generated values, run on the JIT. Each
    /// spec makes many values from one seed and checks that every one keeps the rule.
    /// </summary>
    public class ShapeRuleSpecs
    {
        private const int Runs = 200;

        private static readonly EnglishData English = new();

        private static readonly DateOnly Reference = DateOnly.FromDateTime(Dates.Reference);

        [VerifyTest]
        public void A_person_draws_the_names_once_so_the_full_name_email_and_username_are_built_from_them()
        {
            using var scope = Generate.Scope(1);
            var people = Generate.Many<Person>(Runs);

            Assert.All(people, person =>
            {
                Assert.Equal($"{person.FirstName} {person.LastName}", person.FullName);
                Assert.True(
                    person.Email.StartsWith(Local(person.FirstName), StringComparison.Ordinal) || person.Email.Contains(Local(person.LastName), StringComparison.Ordinal),
                    $"{person.Email} from {person.FullName}");
                Assert.Matches(@"@example\.(com|org|net)$", person.Email);
                Assert.True(
                    person.Username.StartsWith(Local(person.FirstName), StringComparison.Ordinal) || person.Username.Contains(Local(person.LastName), StringComparison.Ordinal),
                    $"{person.Username} from {person.FullName}");
            });
        }

        [VerifyTest]
        public void A_Name_beside_an_Email_is_a_full_name_and_the_email_is_built_from_it_in_a_constructor_too()
        {
            using var scope = Generate.Scope(2);
            var contacts = Generate.Many<Contact>(Runs);

            Assert.All(contacts, contact =>
            {
                var names = contact.Name.Split(' ');
                Assert.Equal(2, names.Length);
                Assert.True(
                    contact.Email.StartsWith(Local(names[0]), StringComparison.Ordinal) || contact.Email.Contains(Local(names[1]), StringComparison.Ordinal),
                    $"{contact.Email} from {contact.Name}");
            });
        }

        [VerifyTest]
        public void The_age_of_a_birth_date_fits_the_path()
        {
            using var scope = Generate.Scope(3);
            var customers = Generate.Many<Customer>(Runs).Select(customer => Age(customer.DateOfBirth)).ToList();
            var patients = Generate.Many<Patient>(Runs).Select(patient => Age(patient.DateOfBirth)).ToList();
            var children = Generate.Many<Family>(Runs).SelectMany(family => family.Children).Select(child => Age(child.DateOfBirth)).ToList();

            Assert.All(customers, age => Assert.InRange(age, 18, 90));
            Assert.All(patients, age => Assert.InRange(age, 0, 100));
            Assert.Contains(patients, age => age < 18);
            Assert.All(children, age => Assert.InRange(age, 0, 17));
        }

        [VerifyTest]
        public void An_address_is_one_place_whose_state_postal_code_country_and_point_agree()
        {
            using var scope = Generate.Scope(4);
            var locations = Generate.Many<Location>(Runs);

            Assert.All(locations, location =>
            {
                var state = StateIndex(location.State);
                Assert.InRange(int.Parse(location.PostalCode[..3], CultureInfo.InvariantCulture), Prefix(state, 2), Prefix(state, 3));
                Assert.Matches("^[0-9]{5}$", location.PostalCode);
                Assert.Equal(("United States", "US"), (location.Country, location.CountryCode));
                Assert.Matches(@"^(\d|PO Box )", location.Street);
                var city = Enumerable.Range(0, English.RealCities.Count).FirstOrDefault(i => English.RealCities[i] == location.City, -1);
                if (city >= 0 && English.RealCities.Field(city, 1) != "DC")
                {
                    Assert.Equal(English.RealCities.Field(city, 1), location.State);
                    Assert.InRange(location.Latitude, Coordinate(city, 2) - 0.02, Coordinate(city, 2) + 0.02);
                    Assert.InRange(location.Longitude, Coordinate(city, 3) - 0.02, Coordinate(city, 3) + 0.02);
                }

                Assert.Contains(Enumerable.Range(0, English.RealCities.Count), i =>
                    Math.Abs(location.Latitude - Coordinate(i, 2)) <= 0.02 && Math.Abs(location.Longitude - Coordinate(i, 3)) <= 0.02);
            });
            Assert.Contains(locations, location => English.RealCities.Contains(location.City));
        }

        [VerifyTest]
        public void A_type_with_a_street_a_city_a_state_and_a_zip_is_an_address_whatever_its_name()
        {
            using var scope = Generate.Scope(5);
            var places = Generate.Many<ShipTo>(Runs);

            Assert.All(places, place =>
            {
                var state = StateIndex(place.State);
                Assert.InRange(place.Zip / 100, Prefix(state, 2), Prefix(state, 3));
            });
        }

        [VerifyTest]
        public void A_shipping_and_a_billing_address_beside_it_are_usually_the_same_and_sometimes_differ()
        {
            using var scope = Generate.Scope(6);
            var orders = Generate.Many<Order>(Runs);

            var same = orders.Count(order => Describe(order.ShippingAddress) == Describe(order.BillingAddress));

            Assert.InRange(same, Runs * 7 / 10, Runs * 9 / 10);
        }

        [VerifyTest]
        public void A_total_is_the_sum_of_its_lines_and_a_count_is_the_number_of_its_items()
        {
            using var scope = Generate.Scope(7);
            var orders = Generate.Many<Order>(Runs);
            var invoices = Generate.Many<Invoice>(Runs);
            var carts = Generate.Many<Cart>(Runs);

            Assert.All(orders, order =>
            {
                Assert.Equal(order.Lines.Sum(line => line.Price * line.Quantity), order.Total);
                Assert.Equal(order.Lines.Count, order.LineCount);
            });
            Assert.All(invoices, invoice => Assert.Equal(invoice.Lines.Sum(line => line.Amount), invoice.Total));
            Assert.All(carts, cart => Assert.Equal(cart.Items.Count, cart.ItemCount));
        }

        [VerifyTest]
        public void An_amount_beside_a_currency_has_the_decimal_places_of_that_currency()
        {
            using var scope = Generate.Scope(8);
            var charges = Generate.Many<Charge>(Runs * 5);

            Assert.All(charges, charge =>
            {
                var index = Enumerable.Range(0, English.Currencies.Count).Single(i => English.Currencies[i] == charge.Currency);
                var digits = int.Parse(English.Currencies.Field(index, 3), CultureInfo.InvariantCulture);
                Assert.Equal(decimal.Round(charge.Amount, digits), charge.Amount);
                Assert.Equal(decimal.Round(charge.Fee, digits), charge.Fee);
            });
            Assert.Contains(charges, charge => charge.Currency != "USD");
        }

        [VerifyTest]
        public void The_end_of_a_range_is_at_or_after_its_start_and_a_nullable_end_is_mostly_null()
        {
            using var scope = Generate.Scope(9);
            var bookings = Generate.Many<Booking>(Runs);
            var windows = Generate.Many<Window>(Runs);

            Assert.All(bookings, booking =>
            {
                Assert.True(booking.CheckOut >= booking.CheckIn, $"{booking.CheckIn} to {booking.CheckOut}");
                Assert.True(booking.CheckOut <= Reference);
                Assert.True(booking.EndsAt is null || booking.EndsAt >= booking.StartsAt, $"{booking.StartsAt} to {booking.EndsAt}");
                Assert.True(booking.MaxGuests >= booking.MinGuests, $"{booking.MinGuests} to {booking.MaxGuests}");
                Assert.True(booking.MaxPrice >= booking.MinPrice, $"{booking.MinPrice} to {booking.MaxPrice}");
            });
            Assert.All(windows, window => Assert.True(window.To >= window.From, $"{window.From} to {window.To}"));
            Assert.InRange(bookings.Count(booking => booking.EndsAt is null), Runs * 6 / 10, Runs * 95 / 100);
            Assert.Contains(bookings, booking => booking.EndsAt is not null);
        }

        [VerifyTest]
        public void An_audit_is_created_then_updated_then_deleted_and_DeletedAt_is_mostly_null()
        {
            using var scope = Generate.Scope(10);
            var documents = Generate.Many<Document>(Runs);

            Assert.All(documents, document =>
            {
                Assert.True(document.UpdatedAt >= document.CreatedAt);
                Assert.True(document.DeletedAt is null || document.DeletedAt >= document.UpdatedAt);
                Assert.True(document.UpdatedAt <= Dates.Reference);
            });
            Assert.InRange(documents.Count(document => document.DeletedAt is null), Runs * 6 / 10, Runs * 95 / 100);
        }

        [VerifyTest]
        public void A_confirmation_equals_the_member_it_confirms()
        {
            using var scope = Generate.Scope(11);
            var accounts = Generate.Many<Account>(Runs);

            Assert.All(accounts, account =>
            {
                Assert.Equal(account.Password, account.ConfirmPassword);
                Assert.Equal(account.Email, account.ConfirmEmail);
            });
        }

        [VerifyTest]
        public void A_parent_of_the_same_type_is_made_once_and_ParentId_is_its_Id()
        {
            using var scope = Generate.Scope(12);
            var categories = Generate.Many<Category>(Runs);
            var folders = Generate.Many<Folder>(Runs);

            Assert.All(categories, category =>
            {
                Assert.Equal(category.Parent?.Id, category.ParentId);
                Assert.Null(category.Parent?.Parent);
                Assert.Null(category.Parent?.ParentId);
            });
            Assert.Contains(categories, category => category.Parent is not null);
            Assert.All(folders, folder => Assert.Null(folder.ParentId));
        }

        [VerifyTest]
        public void The_namespace_of_the_root_makes_a_rate_an_hourly_wage_in_payroll_money_in_billing_and_a_percent_otherwise()
        {
            using var scope = Generate.Scope(13);
            var payroll = Generate.Many<Payroll.Timesheet>(Runs).Select(sheet => sheet.Shift.Rate).ToList();
            var billing = Generate.Many<Billing.Statement>(Runs).Select(statement => statement.Shift.Rate).ToList();
            var plain = Generate.Many<Shift>(Runs).Select(shift => shift.Rate).ToList();

            Assert.All(payroll, rate => Assert.InRange(rate, 15m, 80m));
            Assert.All(billing, rate => Assert.InRange(rate, 1m, 1000m));
            Assert.Contains(billing, rate => rate > 100m);
            Assert.All(plain, rate => Assert.InRange(rate, 0m, 100m));
            Assert.Contains(plain, rate => rate < 15m);
        }

        [VerifyTest]
        public void A_seed_replays_the_values_that_shapes_and_paths_give()
        {
            static string Run()
            {
                using var scope = Generate.Scope(14);
                var order = Generate.A<Order>();
                var employee = Generate.A<Guessing.Employee>();
                return $"{Describe(order.ShippingAddress)}|{Describe(order.BillingAddress)}|{order.Total}|{employee.Email}|{employee.Manager?.Email}|{employee.TerminatedOn}";
            }

            Assert.Equal(Run(), Run());
        }

        [VerifyTest]
        public void EnglishData_Address_is_in_the_United_States_with_a_state_postal_code_and_point_that_agree()
        {
            var source = new GenerateSource(15);

            for (var i = 0; i < 500; i++)
            {
                var address = English.Address(source);
                var state = StateIndex(address.StateCode);
                Assert.Equal(English.UsStates[state], address.State);
                Assert.InRange(int.Parse(address.PostalCode[..3], CultureInfo.InvariantCulture), Prefix(state, 2), Prefix(state, 3));
                Assert.Equal(("United States", "US"), (address.Country, address.CountryCode));
                Assert.Contains(Enumerable.Range(0, English.RealCities.Count), city =>
                    Math.Abs(address.Latitude - Coordinate(city, 2)) <= 0.02 && Math.Abs(address.Longitude - Coordinate(city, 3)) <= 0.02);
            }
        }

        [VerifyTest]
        public void A_company_domain_is_a_last_name_under_a_reserved_domain_and_an_email_can_take_it()
        {
            var source = new GenerateSource(16);

            var domain = English.CompanyDomain(source);
            var email = English.Email(source, "Ava", "O'Hara", domain);

            Assert.Matches(@"^[a-z]+\.example\.(com|org|net)$", domain);
            Assert.EndsWith("@" + domain, email, StringComparison.Ordinal);
            Assert.Matches(@"^[a-z0-9._]+@", email);
        }

        private static int Age(DateOnly birth)
        {
            var age = Reference.Year - birth.Year;
            return birth > Reference.AddYears(-age) ? age - 1 : age;
        }

        private static string Local(string name) => new(name.ToLowerInvariant().Where(char.IsAsciiLetterLower).ToArray());

        private static int StateIndex(string code) =>
            Enumerable.Range(0, English.UsStates.Count).Single(i => English.UsStates.Field(i, 1) == code);

        private static int Prefix(int state, int field) => int.Parse(English.UsStates.Field(state, field), CultureInfo.InvariantCulture);

        private static double Coordinate(int city, int field) => double.Parse(English.RealCities.Field(city, field), CultureInfo.InvariantCulture);

        private static string Describe(Location location) =>
            $"{location.Street}, {location.City}, {location.State} {location.PostalCode}, {location.Latitude}, {location.Longitude}";
    }
}
