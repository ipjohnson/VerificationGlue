using FluentValidation;
using Microsoft.CodeAnalysis;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of item 2 of "Facts from the user's code" in docs/design/generated-data.md: the rules of each
/// <c>AbstractValidator&lt;T&gt;</c> of the compilation become declared rules of <c>T</c>, and the rules the generator
/// cannot read are listed as not read in the table above the plan. Each spec also compiles the output against
/// VerificationGlue.Data and FluentValidation.
/// </summary>
public class FluentValidationSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using FluentValidation;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void The_validators_of_eShop_Ordering_declare_their_rules_on_the_commands_they_validate()
    {
        var (harness, run) = Run("""
            namespace Ordering;

            public record OrderItemDTO(int ProductId, string ProductName, decimal UnitPrice, decimal Discount, int Units, string PictureUrl);

            public class CreateOrderCommand
            {
                private readonly List<OrderItemDTO> _orderItems;

                public CreateOrderCommand(List<OrderItemDTO> orderItems, string userId, string userName, string city, string street, string state, string country, string zipcode,
                    string cardNumber, string cardHolderName, DateTime cardExpiration, string cardSecurityNumber, int cardTypeId)
                {
                    _orderItems = orderItems;
                    UserId = userId;
                    UserName = userName;
                    City = city;
                    Street = street;
                    State = state;
                    Country = country;
                    ZipCode = zipcode;
                    CardNumber = cardNumber;
                    CardHolderName = cardHolderName;
                    CardExpiration = cardExpiration;
                    CardSecurityNumber = cardSecurityNumber;
                    CardTypeId = cardTypeId;
                }

                public string UserId { get; private set; }
                public string UserName { get; private set; }
                public string City { get; private set; }
                public string Street { get; private set; }
                public string State { get; private set; }
                public string Country { get; private set; }
                public string ZipCode { get; private set; }
                public string CardNumber { get; private set; }
                public string CardHolderName { get; private set; }
                public DateTime CardExpiration { get; private set; }
                public string CardSecurityNumber { get; private set; }
                public int CardTypeId { get; private set; }
                public IEnumerable<OrderItemDTO> OrderItems => _orderItems;
            }

            public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
            {
                public CreateOrderCommandValidator()
                {
                    RuleFor(command => command.City).NotEmpty();
                    RuleFor(command => command.Street).NotEmpty();
                    RuleFor(command => command.State).NotEmpty();
                    RuleFor(command => command.Country).NotEmpty();
                    RuleFor(command => command.ZipCode).NotEmpty();
                    RuleFor(command => command.CardNumber).NotEmpty().Length(12, 19);
                    RuleFor(command => command.CardHolderName).NotEmpty();
                    RuleFor(command => command.CardExpiration).NotEmpty().Must(BeValidExpirationDate).WithMessage("Please specify a valid card expiration date");
                    RuleFor(command => command.CardSecurityNumber).NotEmpty().Length(3);
                    RuleFor(command => command.CardTypeId).NotEmpty();
                    RuleFor(command => command.OrderItems).Must(ContainOrderItems).WithMessage("No order items found");
                }

                private bool BeValidExpirationDate(DateTime dateTime) => dateTime >= DateTime.UtcNow;

                private bool ContainOrderItems(IEnumerable<OrderItemDTO> orderItems) => orderItems.Any();
            }

            public record CancelOrderCommand(int OrderNumber);

            public class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
            {
                public CancelOrderCommandValidator()
                {
                    RuleFor(order => order.OrderNumber).NotEmpty().WithMessage("No orderId found");
                }
            }

            public static class Calls
            {
                public static CreateOrderCommand Create() => Generate.A<CreateOrderCommand>();
                public static CancelOrderCommand Cancel() => Generate.A<CancelOrderCommand>();
            }
            """);

        Snapshot.Match(typeof(FluentValidationSpecs), nameof(The_validators_of_eShop_Ordering_declare_their_rules_on_the_commands_they_validate), DeclaredRuleSpecs.Plans(run));
        Assert.Empty(Errors(harness));
    }

    [VerifyTest]
    public void Each_rule_with_literal_arguments_is_read_and_each_rule_that_is_not_says_why()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public enum Status { Draft, Paid }

            public class Address
            {
                public string City { get; set; } = "";
            }

            public class Signup
            {
                public string? Name { get; set; }
                public string Code { get; set; } = "";
                public string Pin { get; set; } = "";
                public string Handle { get; set; } = "";
                public string Contact { get; set; } = "";
                public string Card { get; set; } = "";
                public string Sku { get; set; } = "";
                public int Age { get; set; }
                public int Seats { get; set; }
                public decimal Price { get; set; }
                public double Weight { get; set; }
                public int Count { get; set; }
                public bool Accepted { get; set; }
                public Status Status { get; set; }
                public string Country { get; set; } = "";
                public List<string>? Tags { get; set; }
                public int? Rank { get; set; }
                public int Level { get; set; }
                public string Nickname { get; set; } = "";
                public string Phone { get; set; } = "";
                public string Fax { get; set; } = "";
                public string Notes { get; set; } = "";
                public string Referral { get; set; } = "";
                public string Coupon { get; set; } = "";
                public List<string> Lines { get; set; } = [];
                public Address Address { get; set; } = new();
                public string Website { get; set; } = "";
                public string Bio { get; set; } = "";
            }

            public static class Limits
            {
                public const int Seats = 8;
                public static int Nickname = 12;
            }

            public static class SiteRules
            {
                public static IRuleBuilderOptions<T, string> ValidUrl<T>(this IRuleBuilder<T, string> rule) =>
                    rule.Must(value => Uri.TryCreate(value, UriKind.Absolute, out _));
            }

            public class AddressValidator : AbstractValidator<Address>
            {
                public AddressValidator() => RuleFor(address => address.City).MaximumLength(40);
            }

            public class BioValidator : AbstractValidator<Signup>
            {
                public BioValidator()
                {
                    RuleFor(x => x.Bio).MaximumLength(200);
                }
            }

            public class SignupValidator : AbstractValidator<Signup>
            {
                public SignupValidator(bool strict)
                {
                    RuleFor(x => x.Name).NotNull();
                    RuleFor(x => x.Code).Length(4, 8);
                    RuleFor(x => x.Pin).Length(6);
                    RuleFor(x => x.Handle).MinimumLength(3).MaximumLength(12);
                    RuleFor(x => x.Contact).NotEmpty().EmailAddress();
                    RuleFor(x => x.Card).CreditCard();
                    RuleFor(x => x.Sku).Matches("^[A-Z]{3}-[0-9]{4}$");
                    RuleFor(x => x.Age).InclusiveBetween(18, 65);
                    RuleFor(x => x.Seats).GreaterThan(0).LessThanOrEqualTo(Limits.Seats);
                    RuleFor(x => x.Price).ExclusiveBetween(0m, 100m);
                    RuleFor(x => x.Weight).GreaterThanOrEqualTo(0.5).LessThan(10.0);
                    RuleFor(x => x.Count).NotEmpty();
                    RuleFor(x => x.Accepted).NotEmpty();
                    RuleFor(x => x.Status).IsInEnum().NotEqual(Status.Draft);
                    RuleFor(x => x.Country).Equal("US");
                    RuleFor(x => x.Tags).NotEmpty();
                    RuleFor(x => x.Rank).NotEmpty();
                    RuleFor(x => x.Level).IsInEnum();
                    RuleFor(x => x.Nickname).MaximumLength(Limits.Nickname);
                    RuleFor(x => x.Phone).NotEmpty().When(x => x.Country == "US");
                    RuleFor(x => x.Fax).NotEmpty().MaximumLength(10).Unless(x => x.Phone != "", ApplyConditionTo.CurrentValidator);
                    When(x => x.Accepted, () =>
                    {
                        RuleFor(x => x.Notes).NotEmpty();
                    });
                    RuleSet("Marketing", () => RuleFor(x => x.Referral).NotEmpty());
                    if (strict)
                    {
                        RuleFor(x => x.Coupon).NotEmpty();
                    }

                    RuleForEach(x => x.Lines).NotEmpty();
                    RuleFor(x => x.Address.City).NotEmpty();
                    RuleFor(x => x.Address).SetValidator(new AddressValidator());
                    RuleFor(x => x.Website).ValidUrl().Must(value => value.StartsWith("https://"));
                    RuleFor(x => x.Bio).IsEnumName(typeof(Status));
                    Include(new BioValidator());
                }
            }

            public static class Calls
            {
                public static Signup Make() => Generate.A<Signup>();
            }
            """);

        Snapshot.Match(typeof(FluentValidationSpecs), nameof(Each_rule_with_literal_arguments_is_read_and_each_rule_that_is_not_says_why), DeclaredRuleSpecs.Plans(run));
        Assert.Empty(Errors(harness));
    }

    [VerifyTest]
    public void Comparisons_join_the_range_read_before_and_keep_the_tighter_bound_on_each_side()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public class Booking
            {
                [System.ComponentModel.DataAnnotations.Range(5, 10)] public int Guests { get; set; }
                public int Nights { get; set; }
                public int Rooms { get; set; }
                public decimal Deposit { get; set; }
                public int Floor { get; set; }
                public int Wing { get; set; }
            }

            public class BookingValidator : AbstractValidator<Booking>
            {
                public BookingValidator()
                {
                    RuleFor(x => x.Guests).GreaterThan(0).LessThanOrEqualTo(100);
                    RuleFor(x => x.Nights).GreaterThan(10).GreaterThanOrEqualTo(0);
                    RuleFor(x => x.Rooms).InclusiveBetween(10, 20).InclusiveBetween(1, 100);
                    RuleFor(x => x.Deposit).LessThan(50m).LessThanOrEqualTo(500m).GreaterThanOrEqualTo(0m);
                    RuleFor(x => x.Floor).GreaterThan(3).GreaterThanOrEqualTo(3).LessThanOrEqualTo(9).LessThan(9);
                    RuleFor(x => x.Wing).GreaterThanOrEqualTo(1);
                    RuleFor(x => x.Wing).GreaterThan(1);
                }
            }

            public static class Calls
            {
                public static Booking Make() => Generate.A<Booking>();
            }
            """);

        Snapshot.Match(typeof(FluentValidationSpecs), nameof(Comparisons_join_the_range_read_before_and_keep_the_tighter_bound_on_each_side), DeclaredRuleSpecs.Plans(run));
        Assert.Empty(Errors(harness));
    }

    [VerifyTest]
    public void A_compilation_without_FluentValidation_reads_no_validator()
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", """
                using VerificationGlue.Data;

                namespace Shop;

                public abstract class AbstractValidator<T>
                {
                    protected void RuleFor(System.Func<T, object> member) { }
                }

                public class Item
                {
                    public string Name { get; set; } = "";
                }

                public class ItemValidator : AbstractValidator<Item>
                {
                    public ItemValidator() => RuleFor(x => x.Name);
                }

                public static class Calls
                {
                    public static Item Make() => Generate.A<Item>();
                }
                """);
        var run = harness.Run();

        Assert.DoesNotContain("not read", DeclaredRuleSpecs.Plans(run), StringComparison.Ordinal);
        Assert.DoesNotContain("declared", DeclaredRuleSpecs.Plans(run), StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    /// <summary>The diagnostics of the output, without CS1701: FluentValidation is built against the reference assemblies of .NET 8.</summary>
    private static IEnumerable<Diagnostic> Errors(GeneratorDriverHarness harness) =>
        harness.OutputCompilationDiagnostics().Where(diagnostic => diagnostic.Id != "CS1701");

    private static (GeneratorDriverHarness Harness, GeneratorDriverRunResult Run) Run(string source)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [
                    .. PlatformReferences.All,
                    MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(AbstractValidator<>).Assembly.Location),
                ])
            .WithSource("Shop.cs", Usings + source);
        return (harness, harness.Run());
    }
}
