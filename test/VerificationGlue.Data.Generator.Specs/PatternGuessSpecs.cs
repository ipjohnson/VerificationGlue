using Microsoft.CodeAnalysis;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // GeneratorSnapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of the patterns the generator guesses, one input for each part of "Guessing a member's pattern" in
/// docs/design/generated-data.md. A snapshot holds the table of each plan and the line that fills each member, and
/// each spec also compiles the output against VerificationGlue.Data.
/// </summary>
public class PatternGuessSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.Text.Json.Serialization;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void The_worked_example_of_an_employee_gets_a_name_an_email_dates_a_salary_in_its_range_and_lorem_words()
    {
        var (harness, run) = Run("""
            namespace Shop;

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

            public static class Calls
            {
                public static Employee Make() => Generate.A<Employee>();
            }
            """);

        GeneratorSnapshot.Match<PatternGuessSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_name_splits_at_camel_case_snake_case_and_digits_and_neighbours_that_join_are_one_token()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Signup
            {
                public string ShippingAddressLine1 { get; set; } = "";
                public string ShippingAddressLine2 { get; set; } = "";
                public string first_name { get; set; } = "";
                public string LAST_NAME { get; set; } = "";
                public string GivenName { get; set; } = "";
                public string FamilyName { get; set; } = "";
                public string DisplayName { get; set; } = "";
                public string UserName { get; set; } = "";
                public string EMail { get; set; } = "";
                public string EmailAddress { get; set; } = "";
                public string IPAddress { get; set; } = "";
                public string MacAddress { get; set; } = "";
                public string PhoneNumber { get; set; } = "";
                public string PostalCode { get; set; } = "";
                public string ZipCode { get; set; } = "";
                public string CountryCode { get; set; } = "";
                public string CurrencyCode { get; set; } = "";
                public string CompanyName { get; set; } = "";
                public string ProductName { get; set; } = "";
                public string JobTitle { get; set; } = "";
                public string ImageUrl { get; set; } = "";
                public string TimeZone { get; set; } = "";
                public string UserAgent { get; set; } = "";
                public DateTime DateOfBirth { get; set; }
                public DateTime ExpiryDate { get; set; }
                public List<string> Emails { get; set; } = [];
                public string[] Categories { get; set; } = [];
            }

            public static class Calls
            {
                public static Signup Make() => Generate.A<Signup>();
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(A_name_splits_at_camel_case_snake_case_and_digits_and_neighbours_that_join_are_one_token), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_JSON_name_in_snake_or_kebab_case_is_read_as_the_member_name_is()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed record Contact([property: JsonPropertyName("given_name")] string A, string B)
            {
                [JsonPropertyName("e-mail")]
                public string Reach { get; set; } = "";

                [JsonPropertyName("zip-code")]
                public int Field1 { get; set; }

                [JsonPropertyName("email")]
                public string Email { get; set; } = "";
            }

            public static class Calls
            {
                public static Contact Make() => Generate.A<Contact>();
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(A_JSON_name_in_snake_or_kebab_case_is_read_as_the_member_name_is), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_unit_gives_the_range_of_a_number_and_a_TimeSpan_named_Timeout_is_seconds_to_minutes()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Parcel
            {
                public decimal WeightKg { get; set; }
                public double HeightCm { get; set; }
                public float DistanceKm { get; set; }
                public int DurationMs { get; set; }
                public int TimeoutSeconds { get; set; }
                public long SizeBytes { get; set; }
                public int PriceCents { get; set; }
                public TimeSpan Timeout { get; set; }
                public byte SizeBytesSmall { get; set; }
                public string WeightLbs { get; set; } = "";
            }

            public static class Calls
            {
                public static Parcel Make() => Generate.A<Parcel>();
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(A_unit_gives_the_range_of_a_number_and_a_TimeSpan_named_Timeout_is_seconds_to_minutes), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void Prefixes_start_a_bool_suffixes_end_a_date_and_Url_Id_Count_Code_Key_Hash_and_Token_have_patterns()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Account
            {
                public bool IsActive { get; set; }
                public bool HasChildren { get; set; }
                public bool CanEdit { get; set; }
                public string HasEmail { get; set; } = "";
                public DateTime CreatedAt { get; set; }
                public DateOnly HiredOn { get; set; }
                public DateTimeOffset UpdatedOn { get; set; }
                public DateTime LastModified { get; set; }
                public DateTime StartDate { get; set; }
                public DateTime NextDate { get; set; }
                public TimeOnly OpensAt { get; set; }
                public string AddOn { get; set; } = "";
                public string Url { get; set; } = "";
                public string Uri { get; set; } = "";
                public int Id { get; set; }
                public long CustomerId { get; set; }
                public string ExternalId { get; set; } = "";
                public Guid TraceKey { get; set; }
                public int Count { get; set; }
                public string Code { get; set; } = "";
                public string Key { get; set; } = "";
                public string Hash { get; set; } = "";
                public string Token { get; set; } = "";
                public string PreviousEmail { get; set; } = "";
                public decimal OriginalPrice { get; set; }
                public decimal MaxPrice { get; set; }
                public int MinAge { get; set; }
            }

            public static class Calls
            {
                public static Account Make() => Generate.A<Account>();
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(Prefixes_start_a_bool_suffixes_end_a_date_and_Url_Id_Count_Code_Key_Hash_and_Token_have_patterns), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void Abbreviations_stand_for_the_tokens_they_shorten()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Form
            {
                public string Addr { get; set; } = "";
                public int Qty { get; set; }
                public decimal Amt { get; set; }
                public string Desc { get; set; } = "";
                public DateOnly Dob { get; set; }
                public string Tel { get; set; } = "";
                public int OrderNo { get; set; }
                public int Num { get; set; }
                public string AccountNbr { get; set; } = "";
                public decimal Pct { get; set; }
                public DateTime Dt { get; set; }
            }

            public static class Calls
            {
                public static Form Make() => Generate.A<Form>();
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(Abbreviations_stand_for_the_tokens_they_shorten), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_declaring_type_makes_Name_Title_and_Code_a_person_a_company_a_product_or_a_word()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public class Named
            {
                public string Name { get; set; } = "";
            }

            public sealed class Customer : Named;
            public sealed class User : Named;
            public sealed class Contact : Named;

            public sealed class Employee
            {
                public string Name { get; set; } = "";
                public string Title { get; set; } = "";
            }

            public sealed class Company : Named;
            public sealed class Vendor : Named;
            public sealed class Supplier : Named;

            public sealed class Product
            {
                public string Name { get; set; } = "";
                public string Title { get; set; } = "";
                public string Code { get; set; } = "";
            }

            public sealed class Item : Named;
            public sealed class Category : Named;
            public sealed class Tag : Named;

            public sealed class Country
            {
                public string Name { get; set; } = "";
                public string Code { get; set; } = "";
            }

            public sealed class ShippingAddress
            {
                public string State { get; set; } = "";
            }

            public sealed class Widget
            {
                public string Name { get; set; } = "";
                public string Title { get; set; } = "";
                public string Code { get; set; } = "";
                public string State { get; set; } = "";
            }

            public sealed class Catalog
            {
                public Customer Customer { get; set; } = null!;
                public User User { get; set; } = null!;
                public Contact Contact { get; set; } = null!;
                public Employee Employee { get; set; } = null!;
                public Company Company { get; set; } = null!;
                public Vendor Vendor { get; set; } = null!;
                public Supplier Supplier { get; set; } = null!;
                public Product Product { get; set; } = null!;
                public Item Item { get; set; } = null!;
                public Category Category { get; set; } = null!;
                public Tag Tag { get; set; } = null!;
                public Country Country { get; set; } = null!;
                public ShippingAddress ShippingAddress { get; set; } = null!;
                public Widget Widget { get; set; } = null!;
            }

            public static class Calls
            {
                public static Catalog Make() => Generate.A<Catalog>();
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(The_declaring_type_makes_Name_Title_and_Code_a_person_a_company_a_product_or_a_word), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_member_type_picks_the_form_of_a_pattern_and_a_pattern_that_does_not_fit_is_not_used()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Listing
            {
                public int Zip { get; set; }
                public Mailing Mailing { get; set; } = null!;
                public int Rating { get; set; }
                public double Score { get; set; }
                public decimal AverageRating { get; set; }
                public int Percent { get; set; }
                public decimal Percentage { get; set; }
                public double Ratio { get; set; }
                public int Ratio2 { get; set; }
                public int Email { get; set; }
                public Guid Id { get; set; }
                public string Version { get; set; } = "";
                public int Version2 { get; set; }
                public int Year { get; set; }
                public short Age { get; set; }
                public byte Hour { get; set; }
                public double Latitude { get; set; }
                public decimal Longitude { get; set; }
                public string Price { get; set; } = "";
                public decimal Salary { get; set; }
                [Range(1, 10)] public int Quantity { get; set; }
                [Range(0.5, 2.5)] public double Factor { get; set; }
                [Range(2020, 2030)] public int ModelYear { get; set; }
                [Range(0.1, 0.9)] public decimal Level { get; set; }
                [Range(0.25, 0.75)] public double Priority { get; set; }
                [Range(2.5, 4.5)] public decimal Rank { get; set; }
                [Range(0.5, 3.5)] public int Index { get; set; }
                public int Width { get; set; }
                public char Grade { get; set; }
            }

            public sealed class Mailing
            {
                public string Zip { get; set; } = "";
            }

            public static class Calls
            {
                public static Listing Make() => Generate.A<Listing>();
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(The_member_type_picks_the_form_of_a_pattern_and_a_pattern_that_does_not_fit_is_not_used), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_attribute_outscores_the_name_and_a_string_with_no_pattern_gets_lorem_words_that_fit_its_length()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Profile
            {
                [EmailAddress] public string Contact { get; set; } = "";
                [Phone] public string Reach { get; set; } = "";
                [Url] public string Site { get; set; } = "";
                [CreditCard] public string Pan { get; set; } = "";
                [EmailAddress] public string Phone { get; set; } = "";
                public string Status { get; set; } = "";
                [StringLength(8)] public string Motto { get; set; } = "";
                [StringLength(40, MinimumLength = 30)] public string Slogan { get; set; } = "";
                [MinLength(5)] public string Remark { get; set; } = "";
                [MaxLength(3)] public string Flag { get; set; } = "";
                [Length(2, 4)] public string Initial { get; set; } = "";
                [MaxLength(20)] public string Description { get; set; } = "";
                public string? Nickname { get; set; }
                public string Name { get; set; } = "";
                public Dictionary<string, decimal> Prices { get; set; } = [];
            }

            public static class Calls
            {
                public static Profile Make() => Generate.A<Profile>();
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(An_attribute_outscores_the_name_and_a_string_with_no_pattern_gets_lorem_words_that_fit_its_length), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_names_of_the_built_in_patterns_pick_them()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Person
            {
                public string FirstName { get; set; } = "";
                public string Surname { get; set; } = "";
                public string FullName { get; set; } = "";
                public string Email { get; set; } = "";
                public string Username { get; set; } = "";
                public string Login { get; set; } = "";
                public string Password { get; set; } = "";
                public string Mobile { get; set; } = "";
                public DateOnly Birthday { get; set; }
                public string Company { get; set; } = "";
                public string Employer { get; set; } = "";
                public string Department { get; set; } = "";
            }

            public sealed class Address
            {
                public string Street { get; set; } = "";
                public string AddressLine1 { get; set; } = "";
                public string City { get; set; } = "";
                public string Town { get; set; } = "";
                public string State { get; set; } = "";
                public string Zip { get; set; } = "";
                public string Country { get; set; } = "";
                public string CountryCode { get; set; } = "";
            }

            public sealed class Product
            {
                public string ProductName { get; set; } = "";
                public string Sku { get; set; } = "";
                public string Category { get; set; } = "";
                public decimal Price { get; set; }
                public decimal Cost { get; set; }
                public int Quantity { get; set; }
                public int Count { get; set; }
                public int Percent { get; set; }
                public int Rating { get; set; }
                public string Description { get; set; } = "";
                public string Notes { get; set; } = "";
                public string Comment { get; set; } = "";
                public string Body { get; set; } = "";
                public string Title { get; set; } = "";
                public string Subject { get; set; } = "";
                public string Slug { get; set; } = "";
                public List<string> Tags { get; set; } = [];
            }

            public sealed class Page
            {
                public string Url { get; set; } = "";
                public string Website { get; set; } = "";
                public string Domain { get; set; } = "";
                public string IpAddress { get; set; } = "";
                public string MacAddress { get; set; } = "";
                public string UserAgent { get; set; } = "";
                public string CardNumber { get; set; } = "";
                public string Iban { get; set; } = "";
                public string Isbn { get; set; } = "";
                public string Ean { get; set; } = "";
                public string Currency { get; set; } = "";
                public string Language { get; set; } = "";
                public string Culture { get; set; } = "";
                public string TimeZone { get; set; } = "";
                public string MimeType { get; set; } = "";
                public string FileName { get; set; } = "";
                public string Version { get; set; } = "";
                public string Color { get; set; } = "";
                public DateTime CreatedAt { get; set; }
                public DateTime UpdatedAt { get; set; }
                public DateTime Expires { get; set; }
                public Guid Key { get; set; }
            }

            public sealed class Everything
            {
                public Person Person { get; set; } = null!;
                public Address Address { get; set; } = null!;
                public Product Product { get; set; } = null!;
                public Page Page { get; set; } = null!;
            }

            public static class Calls
            {
                public static Everything Make() => Generate.A<Everything>();
            }
            """);

        GeneratorSnapshot.Match<PatternGuessSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_shape_of_a_type_and_the_path_from_the_root_change_the_draws_and_add_inferred_rules()
    {
        var (harness, run) = Run("""
            namespace Shop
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

                public sealed record Signer(string Name, string Email);

                public sealed class ShipTo
                {
                    public string Street { get; set; } = "";
                    public string City { get; set; } = "";
                    public string State { get; set; } = "";
                    public int Zip { get; set; }
                    public string Country { get; set; } = "";
                    public double Latitude { get; set; }
                    public double Longitude { get; set; }
                }

                public sealed class Point
                {
                    public decimal Lat { get; set; }
                    public decimal Lng { get; set; }
                }

                public sealed class Charge
                {
                    public decimal Amount { get; set; }
                    public string Currency { get; set; } = "";
                }

                public sealed class Booking
                {
                    public DateOnly CheckIn { get; set; }
                    public DateOnly CheckOut { get; set; }
                    public DateTime? EndsAt { get; set; }
                    public DateTime StartsAt { get; set; }
                    public int MinGuests { get; set; }
                    public int MaxGuests { get; set; }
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

                public sealed class Invoice
                {
                    public decimal Total { get; set; }
                    public List<InvoiceLine> Lines { get; set; } = [];
                }

                public sealed class InvoiceLine
                {
                    public decimal Price { get; set; }
                    public int Quantity { get; set; }
                }

                public sealed class Hidden(string password)
                {
                    public string ConfirmPassword { get; set; } = password;
                }

                public sealed class Shift
                {
                    public decimal Rate { get; set; }
                }

                public sealed class Everything
                {
                    public Person Person { get; set; } = null!;
                    public Signer Signer { get; set; } = null!;
                    public ShipTo ShippingAddress { get; set; } = null!;
                    public ShipTo BillingAddress { get; set; } = null!;
                    public Point Point { get; set; } = null!;
                    public Charge Charge { get; set; } = null!;
                    public Booking Booking { get; set; } = null!;
                    public Window Window { get; set; } = null!;
                    public Document Document { get; set; } = null!;
                    public Account Account { get; set; } = null!;
                    public Cart Cart { get; set; } = null!;
                    public Category Category { get; set; } = null!;
                    public Folder Folder { get; set; } = null!;
                    public Invoice Invoice { get; set; } = null!;
                    public Hidden Hidden { get; set; } = null!;
                    public Shift Shift { get; set; } = null!;
                }

                public static class Calls
                {
                    public static Everything Make() => Generate.A<Everything>();
                }
            }
            """);

        Snapshot.Match(typeof(PatternGuessSpecs), nameof(The_shape_of_a_type_and_the_path_from_the_root_change_the_draws_and_add_inferred_rules), Guesses(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    /// <summary>The table above each plan and each line that fills a member, from the generated file.</summary>
    private static string Guesses(GeneratorDriverRunResult run)
    {
        Assert.Null(run.Results.Single().Exception);
        Assert.Empty(run.Diagnostics);
        var lines = run.Results.Single().GeneratedSources.Single().SourceText.ToString().Split('\n');
        var end = Array.FindIndex(lines, line => line.StartsWith("    file static class Values", StringComparison.Ordinal));
        return string.Join("\n", lines.Take(end)
            .Where(line => line.StartsWith("    // ", StringComparison.Ordinal) ||
                line.StartsWith("    file sealed class", StringComparison.Ordinal) ||
                line.Contains("Values.", StringComparison.Ordinal))
            .Where(line => !line.Contains("GenerateRule.", StringComparison.Ordinal))
            .Select(line => line.StartsWith("    // Member ", StringComparison.Ordinal) ? "\n" + line.Trim() : line.Trim())).TrimStart('\n') + "\n";
    }

    private static (GeneratorDriverHarness Harness, GeneratorDriverRunResult Run) Run(string source)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", Usings + source);
        return (harness, harness.Run());
    }
}
