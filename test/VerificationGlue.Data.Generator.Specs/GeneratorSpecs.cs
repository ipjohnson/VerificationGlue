using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // GeneratorSnapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// "Generators" and "Which rule fills a member" in docs/design/generated-data.md: a generator attribute on a member, a
/// parameter or a type gets a typed call in the plan, VGD0008 reports one the plan cannot call, and VGD0009 a generator
/// that draws from <c>System.Random</c>.
/// </summary>
public class GeneratorSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.IO;
        using System.Linq;
        using VerificationGlue.Data;

        """;

    private const string Generators = """
        namespace Shop;

        public sealed class SkuGenerator : IGenerator<string>
        {
            public string Generate(GenerateContext context) => $"SKU-{context.Source.Int(1000, 9999)}";
        }

        public sealed class CustomerEmailGenerator : IGenerator<string>
        {
            public string Generate(GenerateContext context) => $"customer{context.Source.Int(1, 99999)}@shop.test";
        }

        public sealed class CustomerEmailAttribute : GenerateWithAttribute<CustomerEmailGenerator>;

        [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
        public sealed class BetweenAttribute(int min, int max) : Attribute, IGenerator<int>
        {
            public int Generate(GenerateContext context) => context.Source.Int(min, max);
        }

        public sealed class StreamGenerator : IGenerator<Stream>
        {
            public Stream Generate(GenerateContext context) => new MemoryStream(new byte[context.Source.Int(0, 8)]);
        }

        """;

    [VerifyTest]
    public void A_generator_attribute_on_a_member_or_a_parameter_gets_a_typed_call_that_wins_over_every_other_rule()
    {
        var (harness, run) = Run(Generators + """
            public sealed record Line([CustomerEmail] string Contact, [property: Between(1, 9)] int Quantity)
            {
                [GenerateWith<SkuGenerator>] public string Sku { get; init; } = "";
                [GenerateWith<SkuGenerator>] public string? Alias { get; set; }
            }

            public sealed class Account
            {
                public string Password { get; set; } = "";
                [GenerateWith<SkuGenerator>] public string ConfirmPassword { get; set; } = "";
                [Between(10, 20)] public int Count;
                [GenerateWith<StreamGenerator>] public required Stream Body { get; init; }
                [DoNotGenerate, GenerateWith<SkuGenerator>] public string Kept { get; set; } = "";
                [GenerateWith<SkuGenerator>] public int Mismatched { get; set; }
            }

            public static class Calls
            {
                public static Line Make() => Generate.A<Line>();

                public static Account Open() => Generate.A<Account>();
            }
            """);

        GeneratorSnapshot.Match<GeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_generator_on_a_type_makes_each_value_of_the_type_and_the_plan_below_it_is_its_default()
    {
        var (harness, run) = Run(Generators + """
            public sealed class OrderLine
            {
                public decimal Price { get; set; }
                public int Quantity { get; set; }
            }

            public sealed class OrderGenerator : IGenerator<Order>
            {
                public Order Generate(GenerateContext context)
                {
                    var order = context.Default<Order>();
                    order.Total = order.Lines.Sum(line => line.Price * line.Quantity);
                    return order;
                }
            }

            [GenerateWith<OrderGenerator>]
            public sealed class Order
            {
                public List<OrderLine> Lines { get; set; } = [];
                public decimal Total { get; set; }
            }

            public sealed class Basket
            {
                public Order Order { get; set; } = new();
                public Order[] History { get; set; } = [];
            }

            public sealed class TokenGenerator : IGenerator<Token>
            {
                public Token Generate(GenerateContext context) => Token.Parse($"T{context.Source.Int(1, 9)}");
            }

            [GenerateWith<TokenGenerator>]
            public sealed class Token
            {
                private Token(string text) => Text = text;
                public string Text { get; }
                public static Token Parse(string text) => new(text);
            }

            public sealed class TicketGenerator : IGenerator<Ticket>
            {
                public Ticket Generate(GenerateContext context) => context.Default<Ticket>();
            }

            [GenerateWith<TicketGenerator>]
            public sealed class Ticket
            {
                public Ticket(string code)
                {
                    if (!Valid(code)) throw new ArgumentException("The code is not valid.", nameof(code));
                    Code = code;
                }

                public string Code { get; }

                private static bool Valid(string code) => code.Length > 0;
            }

            public sealed class PaymentGenerator : IGenerator<Payment>
            {
                public Payment Generate(GenerateContext context) => context.Default<Payment>();
            }

            [GenerateWith<PaymentGenerator>]
            public abstract class Payment
            {
                public decimal Amount { get; set; }
            }

            public sealed class Card : Payment
            {
                public string Number { get; set; } = "";
            }

            public sealed class Voucher
            {
                public Token Token { get; set; } = null!;
                public Ticket Ticket { get; set; } = null!;
                public Payment Payment { get; set; } = null!;
            }

            public static class Calls
            {
                public static Basket Make() => Generate.A<Basket>();

                public static Voucher Redeem() => Generate.A<Voucher>();
            }
            """);

        GeneratorSnapshot.Match<GeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_member_or_a_type_that_only_a_generator_makes_is_neither_VGD0003_nor_VGD0004()
    {
        var diagnostics = PlanDiagnostics(Generators + """
            public sealed class LockedGenerator : IGenerator<Locked>
            {
                public Locked Generate(GenerateContext context) => Locked.Make(context.Source.Int(1, 9));
            }

            [GenerateWith<LockedGenerator>]
            public sealed class Locked
            {
                private Locked(int value) => Value = value;
                public int Value { get; }
                public static Locked Make(int value) => new(value);
            }

            public sealed class Upload(Locked locked, [GenerateWith<StreamGenerator>] Stream body)
            {
                public Locked Locked { get; } = locked;
                public Stream Body { get; } = body;
            }

            public static class Calls
            {
                public static Upload Make() => Generate.A<Upload>();

                public static Locked Lock() => Generate.A<Locked>();
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void A_generator_that_does_not_make_the_type_it_is_on_is_VGD0008_at_the_attribute()
    {
        var source = Generators + """
            public sealed class NoGenerator;

            public sealed class OrderGenerator : IGenerator<string>, IGenerator<int>
            {
                string IGenerator<string>.Generate(GenerateContext context) => "";
                int IGenerator<int>.Generate(GenerateContext context) => 0;
            }

            [GenerateWith<OrderGenerator>]
            public sealed class Order(
                [GenerateWith<SkuGenerator>] decimal total,
                [Between(1, 2)] string code)
            {
                public decimal Total { get; } = total;
                public string Code { get; } = code;
                [GenerateWith<NoGenerator>] public string Note { get; set; } = "";
                [CustomerEmail] public string? Email { get; set; }
                [Between(1, 9)] public int? Quantity;
                [GenerateWith<SkuGenerator>, CustomerEmail] public string Sku { get; set; } = "";
            }
            """;

        var diagnostics = GeneratorDiagnostics(source);

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGD0008", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        });
        Assert.Equal(
            [
                "[GenerateWith<OrderGenerator>] on the type 'Shop.Order' cannot fill it: 'Shop.OrderGenerator' implements IGenerator<string> and IGenerator<int> and not IGenerator<Shop.Order>. The generated plan does not call this generator.",
                "[GenerateWith<SkuGenerator>] on the parameter 'total' of 'Shop.Order' cannot fill it: 'Shop.SkuGenerator' implements IGenerator<string> and not IGenerator<decimal>. The generated plan does not call this generator.",
                "[Between] on the parameter 'code' of 'Shop.Order' cannot fill it: 'Shop.BetweenAttribute' implements IGenerator<int> and not IGenerator<string>. The generated plan does not call this generator.",
                "[GenerateWith<NoGenerator>] on the member 'Shop.Order.Note' cannot fill it: 'Shop.NoGenerator' does not implement IGenerator<T>. The generated plan does not call this generator.",
                "[Between] on the member 'Shop.Order.Quantity' cannot fill it: 'Shop.BetweenAttribute' implements IGenerator<int> and not IGenerator<int?>. The generated plan does not call this generator.",
                "[CustomerEmail] on the member 'Shop.Order.Sku' cannot fill it: [GenerateWith<SkuGenerator>] fills it first. The generated plan does not call this generator.",
            ],
            Messages(diagnostics));
        Assert.Equal("GenerateWith<SkuGenerator>", Text(source, diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).ElementAt(1)));
    }

    [VerifyTest]
    public void A_generator_the_generated_plans_cannot_name_or_make_is_VGD0008()
    {
        var diagnostics = GeneratorDiagnostics(Generators + """
            public sealed class Order
            {
                [GenerateWith<Hidden>] public string Name { get; set; } = "";
                [Made(typeof(Hidden))] public string Code { get; set; } = "";

                private sealed class Hidden : IGenerator<string>
                {
                    public string Generate(GenerateContext context) => "";
                }
            }

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class MadeAttribute(Type type) : Attribute, IGenerator<string>
            {
                public string Generate(GenerateContext context) => type.Name;
            }
            """);

        Assert.Equal(
            [
                "[GenerateWith<Hidden>] on the member 'Shop.Order.Name' cannot fill it: the generated plans cannot name 'Shop.Order.Hidden'. The generated plan does not call this generator.",
                "[Made] on the member 'Shop.Order.Code' cannot fill it: the generated plans cannot make the attribute, because its class, its constructor or a named argument is not accessible, or an argument is not a constant they can write. The generated plan does not call this generator.",
            ],
            Messages(diagnostics));
    }

    [VerifyTest]
    public void New_Random_and_Random_Shared_inside_a_generator_are_VGD0009()
    {
        var source = """
            namespace Shop;

            public sealed class DiceGenerator : IGenerator<int>
            {
                private readonly Random _random = new();

                public int Generate(GenerateContext context) => _random.Next(1, 7) + Random.Shared.Next(1, 7) + new Random(42).Next() + Roll();

                private static int Roll()
                {
                    int Local() => new Random().Next();
                    return Local();
                }

                private sealed class Inner
                {
                    public int Next() => Random.Shared.Next();
                }
            }

            public sealed class Dice
            {
                public int Roll() => new Random().Next() + Random.Shared.Next();
            }

            public sealed class SourceGenerator : IGenerator<int>
            {
                public int Generate(GenerateContext context) => context.Source.Int(1, 6);
            }
            """;

        var diagnostics = GeneratorDiagnostics(source);

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGD0009", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        });
        Assert.Equal(
            [
                "'new()' in 'Shop.DiceGenerator', which implements IGenerator<T>, draws from System.Random. A seed does not replay its values, and a failing value cannot be reduced. Draw from context.Source.",
                "'Random.Shared' in 'Shop.DiceGenerator', which implements IGenerator<T>, draws from System.Random. A seed does not replay its values, and a failing value cannot be reduced. Draw from context.Source.",
                "'new Random(42)' in 'Shop.DiceGenerator', which implements IGenerator<T>, draws from System.Random. A seed does not replay its values, and a failing value cannot be reduced. Draw from context.Source.",
                "'new Random()' in 'Shop.DiceGenerator', which implements IGenerator<T>, draws from System.Random. A seed does not replay its values, and a failing value cannot be reduced. Draw from context.Source.",
                "'Random.Shared' in 'Shop.DiceGenerator', which implements IGenerator<T>, draws from System.Random. A seed does not replay its values, and a failing value cannot be reduced. Draw from context.Source.",
            ],
            Messages(diagnostics));
    }

    private static string[] Messages(ImmutableArray<Diagnostic> diagnostics) =>
        [.. diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => diagnostic.GetMessage())];

    private static string Text(string source, Diagnostic diagnostic) =>
        (Usings + source).Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length);

    private static ImmutableArray<Diagnostic> GeneratorDiagnostics(string source) => Analyze(source, new GeneratorAnalyzer());

    private static ImmutableArray<Diagnostic> PlanDiagnostics(string source) => Analyze(source, new PlanAnalyzer(), new GeneratorAnalyzer());

    private static ImmutableArray<Diagnostic> Analyze(string source, params DiagnosticAnalyzer[] analyzers)
    {
        var (harness, _) = Run(source);
        Assert.Empty(harness.OutputCompilationDiagnostics());

        return harness.OutputCompilation
            .WithAnalyzers([.. analyzers])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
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
