using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace VerificationGlue.Data.Specs.Fluent
{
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
        public const string ExpirationMessage = "Please specify a valid card expiration date";

        public CreateOrderCommandValidator(ILogger<CreateOrderCommandValidator> logger)
        {
            RuleFor(command => command.City).NotEmpty();
            RuleFor(command => command.Street).NotEmpty();
            RuleFor(command => command.State).NotEmpty();
            RuleFor(command => command.Country).NotEmpty();
            RuleFor(command => command.ZipCode).NotEmpty();
            RuleFor(command => command.CardNumber).NotEmpty().Length(12, 19);
            RuleFor(command => command.CardHolderName).NotEmpty();
            RuleFor(command => command.CardExpiration).NotEmpty().Must(BeValidExpirationDate).WithMessage(ExpirationMessage);
            RuleFor(command => command.CardSecurityNumber).NotEmpty().Length(3);
            RuleFor(command => command.CardTypeId).NotEmpty();
            RuleFor(command => command.OrderItems).Must(ContainOrderItems).WithMessage("No order items found");

            if (logger.IsEnabled(LogLevel.Trace))
            {
                logger.LogTrace("INSTANCE CREATED - {ClassName}", GetType().Name);
            }
        }

        private bool BeValidExpirationDate(DateTime dateTime) => dateTime >= DateTime.UtcNow;

        private bool ContainOrderItems(IEnumerable<OrderItemDTO> orderItems) => orderItems.Any();
    }

    public record CancelOrderCommand(int OrderNumber);

    public class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
    {
        public CancelOrderCommandValidator(ILogger<CancelOrderCommandValidator> logger)
        {
            RuleFor(order => order.OrderNumber).NotEmpty().WithMessage("No orderId found");

            if (logger.IsEnabled(LogLevel.Trace))
            {
                logger.LogTrace("INSTANCE CREATED - {ClassName}", GetType().Name);
            }
        }
    }

    public enum Status { Draft, Paid, Shipped }

    public class Signup
    {
        public string? Name { get; set; }
        public string Code { get; set; } = "";
        public string Pin { get; set; } = "";
        public string Handle { get; set; } = "";
        public string Contact { get; set; } = "";
        public string Card { get; set; } = "";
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
    }

    public static class Limits
    {
        public const int Seats = 8;
    }

    public class SignupValidator : AbstractValidator<Signup>
    {
        public SignupValidator()
        {
            RuleFor(x => x.Name).NotNull();
            RuleFor(x => x.Code).Length(4, 8);
            RuleFor(x => x.Pin).Length(6);
            RuleFor(x => x.Handle).MinimumLength(3).MaximumLength(12);
            RuleFor(x => x.Contact).NotEmpty().EmailAddress();
            RuleFor(x => x.Card).CreditCard();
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
        }
    }

    public class Booking
    {
        [System.ComponentModel.DataAnnotations.Range(5, 10)] public int Guests { get; set; }
        public int Nights { get; set; }
        public int Rooms { get; set; }
        public decimal Deposit { get; set; }
        public int Floor { get; set; }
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
        }
    }

    /// <summary>
    /// Item 2 of "Facts from the user's code" in docs/design/generated-data.md, run on the JIT. Each spec makes many
    /// values from one seed and validates each one with the FluentValidation validator whose rules the generator read.
    /// </summary>
    public class FluentValidationSpecs
    {
        private const int Runs = 200;

        [VerifyTest]
        public void A_command_fails_its_eShop_validator_only_on_the_rule_the_generator_does_not_read()
        {
            using var scope = Generate.Scope(21);
            var validator = new CreateOrderCommandValidator(NullLogger<CreateOrderCommandValidator>.Instance);

            var failures = Generate.Many<CreateOrderCommand>(Runs).SelectMany(command => validator.Validate(command).Errors).ToList();

            // Must(BeValidExpirationDate) compares with the clock, so the plan lists it as not read.
            Assert.All(failures, failure => Assert.Equal(
                (nameof(CreateOrderCommand.CardExpiration), CreateOrderCommandValidator.ExpirationMessage),
                (failure.PropertyName, failure.ErrorMessage)));
        }

        [VerifyTest]
        public void A_command_passes_the_NotEmpty_rule_of_its_eShop_validator_on_a_number()
        {
            using var scope = Generate.Scope(22);
            var validator = new CancelOrderCommandValidator(NullLogger<CancelOrderCommandValidator>.Instance);

            var commands = Generate.Many<CancelOrderCommand>(Runs);

            Assert.All(commands, command => Assert.Empty(validator.Validate(command).Errors));
        }

        [VerifyTest]
        public void A_value_passes_each_rule_with_literal_arguments_as_FluentValidation_checks_it()
        {
            using var scope = Generate.Scope(23);
            var validator = new SignupValidator();

            var signups = Generate.Many<Signup>(Runs);

            Assert.All(signups, signup =>
            {
                var errors = validator.Validate(signup).Errors;
                Assert.True(errors.Count == 0, string.Join("; ", errors.Select(error => $"{error.PropertyName}: {error.ErrorMessage}")));
            });
            Assert.Contains(signups, signup => signup.Status == Status.Shipped);
            Assert.Contains(signups, signup => signup.Seats == Limits.Seats);
        }

        [VerifyTest]
        public void A_value_passes_both_of_two_ranges_on_one_member_whichever_is_read_first()
        {
            using var scope = Generate.Scope(24);
            var validator = new BookingValidator();

            var bookings = Generate.Many<Booking>(Runs);

            Assert.All(bookings, booking =>
            {
                var errors = validator.Validate(booking).Errors;
                Assert.True(errors.Count == 0, string.Join("; ", errors.Select(error => $"{error.PropertyName}: {error.ErrorMessage}")));
                Assert.True(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
                    booking, new System.ComponentModel.DataAnnotations.ValidationContext(booking), null, validateAllProperties: true));
            });
        }
    }
}
