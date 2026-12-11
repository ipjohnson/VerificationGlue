using Microsoft.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using VerificationGlue.Data.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A <c>[Generate]</c> parameter, run with the VerificationGlue.Data generator beside the test generator: the runner
/// supplies it as a parameter-level provider from its generated plan, in a scope with the attempt's seed, the test's
/// <c>FakeTimeProvider</c> and the language of <c>[Culture]</c>, and with <c>GenerateReports.Listener</c> set.
/// </summary>
public class GenerateParameterSpecs
{
    private const string Tests = """
        using System.ComponentModel.DataAnnotations;
        using Microsoft.Extensions.Time.Testing;
        using VerificationGlue.Data;
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        namespace Shop;

        public sealed class Customer
        {
            public string Name { get; set; } = "";
            public string Email { get; set; } = "";
            public DateTime BirthDate { get; set; }
        }

        public sealed class Order
        {
            public Customer Customer { get; set; } = new();
            public int Quantity { get; set; }
        }

        public sealed class ProbeGenerator : IGenerator<Probe>
        {
            public Probe Generate(GenerateContext context) => new(context.Profile, context.Reference);
        }

        [GenerateWith<ProbeGenerator>]
        public sealed record Probe(string Profile, DateTime Reference);

        public static class Seen
        {
            public static readonly List<string> Names = [];
        }

        public partial class GenerateTests
        {
            [VerifyTest]
            public void Each_parameter_gets_a_value_from_its_plan(
                [Generate] Order order,
                [Generate] string email,
                [Generate(As = "PostalCode")] string postcode,
                [Generate, Range(1, 10)] int quantity,
                TestContext context)
            {
                order.Customer.Name.Should().NotBeEmpty();
                email.Should().Contain("@");
                postcode.Any(char.IsDigit).Should().BeTrue();
                quantity.Should().BeInRange(1, 10);
                context.Parameters[0].IsGenerated.Should().BeTrue();
                context.Parameters[4].IsGenerated.Should().BeFalse();
            }

            [VerifyTest]
            public void A_parameter_draws_from_the_stream_of_its_name([Generate] Order order) =>
                order.Customer.Name.Should().Be(Generate.Parameter<Order>("M:Shop.GenerateTests.A_parameter_draws_from_the_stream_of_its_name(Shop.Order)#order", "order").Customer.Name);

            [VerifyTest]
            public void A_shared_parameter_is_every_value_of_its_type([Generate] Order order, [Generate(Shared = true)] Customer customer, [Generate] Customer other)
            {
                order.Customer.Should().BeSameAs(customer);
                other.Should().BeSameAs(customer);
                Generate.A<Customer>().Should().BeSameAs(customer);
                Generate.A<Order>().Customer.Should().BeSameAs(customer);
            }

            [VerifyTest]
            public void The_seed_is_the_hash_of_the_run_seed_and_the_test_ID(TestContext context) =>
                Generate.CurrentSeed.Should().Be(GenerateSeed.ForTest(TestRun.Seed, context.Uid));

            [VerifyTest]
            [Seed(81723)]
            public void A_seed_attribute_fixes_the_seed() => Generate.CurrentSeed.Should().Be(81723);

            [VerifyTest]
            [Retry(2)]
            public void A_retry_sees_the_same_data([Generate] Order order, TestContext context)
            {
                Seen.Names.Add(order.Customer.Name + " " + Generate.A<Customer>().Email);
                if (context.Attempt == 1)
                {
                    throw new InvalidOperationException("The first attempt fails.");
                }

                Seen.Names.Distinct().Should().ContainSingle();
            }

            [VerifyTest]
            public void Dates_are_relative_to_the_fake_clock([Fake<TimeProvider>] FakeTimeProvider time, [Generate] Probe probe, [Generate] Customer customer)
            {
                probe.Reference.Should().Be(time.GetUtcNow().UtcDateTime);
                (customer.BirthDate <= time.GetUtcNow().UtcDateTime.AddYears(-18)).Should().BeTrue();
                time.SetUtcNow(new DateTimeOffset(2030, 5, 1, 0, 0, 0, TimeSpan.Zero));
                Generate.A<Probe>().Reference.Should().Be(new DateTime(2030, 5, 1, 0, 0, 0, DateTimeKind.Utc));
            }

            [VerifyTest]
            public void Without_a_fake_clock_dates_are_relative_to_the_reference_date([Generate] Probe probe) =>
                probe.Reference.Should().Be(Dates.Reference);

            [VerifyTest]
            public void The_profile_of_the_attribute_reaches_the_generators([Generate(Profile = "boundary")] Probe probe, [Generate] Probe plain)
            {
                probe.Profile.Should().Be("boundary");
                plain.Profile.Should().Be("typical");
            }

            [VerifyTest]
            [Culture("fr-FR")]
            public void The_culture_of_the_test_is_the_language_of_the_data() => Generate.CurrentCulture.Should().Be("fr-FR");

            [VerifyTest]
            public void Each_value_is_reported_to_the_listener([Generate] Order order, TestContext context)
            {
                Generate.A<Customer>();
                GenerateReports.Listener.Should().BeSameAs(context.Generated);
                string.Join(", ", context.Generated.Values.Select(value => value.Call)).Should().Be("[Generate] order, Generate.A<Shop.Customer>()");
                context.Generated.Values[0].Seed.Should().Be(GenerateSeed.ForParameter(Generate.CurrentSeed, "order"));
            }
        }

        public sealed partial class CheckoutTests([Generate] Customer buyer)
        {
            [VerifyTest]
            public void A_constructor_parameter_is_generated() => buyer.Email.Should().Contain("@");
        }
        """;

    private static readonly Lazy<Dictionary<string, Func<Task<IReadOnlyList<Exception>>>>> Loaded =
        new(() => Registrations.Load(
            [("/repo/Tests/GenerateTests.cs", Tests)],
            [],
            [MetadataReference.CreateFromFile(typeof(FakeTimeProvider).Assembly.Location)],
            new PlanGenerator(),
            new TestGenerator()));

    [VerifyTest]
    [Row("Each_parameter_gets_a_value_from_its_plan(Shop.Order,System.String,System.String,System.Int32,VerificationGlue.Tests.TestContext)")]
    [Row("A_parameter_draws_from_the_stream_of_its_name(Shop.Order)")]
    [Row("A_shared_parameter_is_every_value_of_its_type(Shop.Order,Shop.Customer,Shop.Customer)")]
    [Row("The_seed_is_the_hash_of_the_run_seed_and_the_test_ID(VerificationGlue.Tests.TestContext)")]
    [Row("A_seed_attribute_fixes_the_seed()")]
    [Row("A_retry_sees_the_same_data(Shop.Order,VerificationGlue.Tests.TestContext)")]
    [Row("Dates_are_relative_to_the_fake_clock(Microsoft.Extensions.Time.Testing.FakeTimeProvider,Shop.Probe,Shop.Customer)")]
    [Row("Without_a_fake_clock_dates_are_relative_to_the_reference_date(Shop.Probe)")]
    [Row("The_profile_of_the_attribute_reaches_the_generators(Shop.Probe,Shop.Probe)")]
    [Row("The_culture_of_the_test_is_the_language_of_the_data()")]
    [Row("Each_value_is_reported_to_the_listener(Shop.Order,VerificationGlue.Tests.TestContext)")]
    public async Task The_test_passes(string test) => Assert.Empty(await Run("Shop.GenerateTests." + test));

    [VerifyTest]
    public async Task A_constructor_parameter_is_generated() =>
        Assert.Empty(await Run("Shop.CheckoutTests.A_constructor_parameter_is_generated()"));

    [VerifyTest]
    public async Task A_parameter_without_a_plan_fails_the_test_with_the_parameter_s_name()
    {
        var tests = Registrations.Load("""
            using VerificationGlue.Data;
            using VerificationGlue.Tests;

            namespace Unplanned;

            public sealed class Invoice
            {
                public decimal Total { get; set; }
            }

            public partial class InvoiceTests
            {
                [VerifyTest]
                public void Pays([Generate] Invoice invoice)
                {
                }
            }
            """, new TestGenerator());

        var failure = Assert.Single(await tests["Unplanned.InvoiceTests.Pays(Unplanned.Invoice)"]());

        Assert.Equal(
            "Test parameter 'invoice' of type Unplanned.Invoice has no value, because [Generate] on the parameter threw InvalidOperationException: " +
            "The [Generate] parameter 'invoice' of type Unplanned.Invoice has no plan. The VerificationGlue.Data generator writes one for each [Generate] parameter " +
            "of the project that declares it, and it did not run for M:Unplanned.InvoiceTests.Pays(Unplanned.Invoice)#invoice. " +
            "Reference the VerificationGlue.Data package, which adds the generator, from that project.",
            failure.Message);
    }

    private static Task<IReadOnlyList<Exception>> Run(string uid) => Loaded.Value[uid]();
}
