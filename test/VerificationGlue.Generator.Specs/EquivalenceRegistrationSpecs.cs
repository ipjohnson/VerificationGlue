using System.Reflection;
using Microsoft.CodeAnalysis;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Generator.Specs;

/// <summary>
/// Compiles one project twice: with every generated file, so each call runs its interceptor, and
/// without the interceptor files, so each call reaches <c>VerifySyntax</c> and the comparer that the
/// module initializer registered for its types. Both give the same differences.
/// </summary>
public class EquivalenceRegistrationSpecs
{
    private const string Path = "/repo/Project/Tests/Registered.cs";

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public sealed record Address(string City, string Street);

        public sealed record Customer(string Name, Address Address);

        public sealed record Invoice(int Id, Customer? Customer, decimal Total);

        public static class Catalog
        {
            public sealed class Entry
            {
                public string Sku { get; set; } = "";
                public Price Cost { get; set; } = new();

                public sealed class Price
                {
                    public decimal Amount { get; set; }
                    public string Currency { get; set; } = "EUR";
                }
            }
        }

        public sealed record OrderLine(int Id, string Sku, int Quantity);

        public sealed record LineView(string Sku, int Quantity);

        public sealed class Order
        {
            public int Id { get; set; }
            public List<OrderLine> Lines { get; set; } = [];
            public OrderLine[] Returns { get; set; } = [];
            public int Count { get; set; }
            public double Weight { get; set; }
            public DateTime PlacedAt { get; set; }
            public decimal? Discount { get; set; }
        }

        public sealed class OrderView
        {
            public int Id { get; set; }
            public List<LineView> Lines { get; set; } = [];
            public string Note { get; set; } = "";
        }

        public sealed record Tag(string Name);

        public static class Cases
        {
            private static readonly DateTime Placed = new(2026, 11, 17, 9, 30, 0);

            private static Invoice Invoice(string city, decimal total = 30m) => new(7, new Customer("Ada", new Address(city, "High St")), total);

            private static Order Order(params OrderLine[] lines) => new() { Id = 7, Lines = [.. lines], Count = 2, Weight = 2.5, PlacedAt = Placed, Discount = 1m };

            public static void Named() => VerifyEquivalent(Invoice("London"), Invoice("Paris", 31m));
            public static void NamedPass() => VerifyEquivalent(Invoice("London"), Invoice("London"));
            public static void Nested() => VerifyEquivalent(new Catalog.Entry { Sku = "A", Cost = new() { Amount = 2 } }, new Catalog.Entry { Sku = "B", Cost = new() { Amount = 3 } });
            public static void Unordered() => VerifyEquivalent(Order(new(1, "A", 1), new(2, "B", 1)), Order(new(2, "B", 1), new(3, "C", 1)), o => o.Unordered(x => x.Lines));
            public static void UnorderedPass() => VerifyEquivalent(Order(new(1, "A", 1), new(2, "B", 1)), Order(new(2, "B", 1), new(1, "A", 1)), o => o.Unordered(x => x.Lines));
            public static void Ordered() => VerifyEquivalent(Order(new(1, "A", 1), new(2, "B", 1)), Order(new(2, "B", 1), new(1, "A", 1)));
            public static void Ignore() => VerifyEquivalent(Invoice("London"), Invoice("Paris", 31m), o => o.Ignore(x => x.Customer!.Address.City));
            public static void IgnoreEach() => VerifyEquivalent(
                new Order { Lines = [new(1, "A", 2)], Returns = [new(1, "A", 2)] },
                new Order { Lines = [new(10, "A", 3)], Returns = [new(10, "A", 2)] },
                o => o.IgnoreEach(x => x.Lines, line => line.Id));
            public static void IgnoreEachUnordered() => VerifyEquivalent(
                Order(new(1, "A", 1), new(2, "B", 1)),
                Order(new(20, "B", 1), new(10, "A", 1)),
                o => o.Unordered(x => x.Lines).IgnoreEach(x => x.Lines, line => line.Id));
            public static void Tolerance() => VerifyEquivalent(
                Order(),
                new Order { Id = 7, Count = 3, Weight = 2.0, PlacedAt = Placed.AddSeconds(2), Discount = 1.05m },
                o => o.Tolerance(x => x.Count, 0.5).Tolerance(x => x.Weight, 0.25).Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1)).Tolerance(x => x.Discount, 0.1m));
            public static void TolerancePass() => VerifyEquivalent(
                Order(),
                new Order { Id = 7, Count = 3, Weight = 2.4, PlacedAt = Placed.AddMilliseconds(800), Discount = 1.05m },
                o => o.Tolerance(x => x.Count, 1.5).Tolerance(x => x.Weight, 0.25).Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1)).Tolerance(x => x.Discount, 0.1m));
            public static void Anonymous() => VerifyEquivalent(Order(new OrderLine(1, "A", 2)), new { Id = 8, Lines = new[] { new { Sku = "A", Quantity = 3 } } });
            public static void AnonymousIgnore() => VerifyEquivalent(Order(new OrderLine(1, "A", 2)), new { Id = 7, Email = "ada@example.com" }, o => o.Ignore(x => x.Email));
            public static void AnonymousBoth() => VerifyEquivalent(new { Id = 1, Name = "Ada" }, new { Id = 2, Name = "Ada" });
            public static void Pair() => VerifyEquivalent(Order(new(1, "A", 2), new(2, "B", 1)), new OrderView { Id = 7, Lines = [new("A", 2), new("B", 4)], Note = "gift" });
            public static void PairOptions() => VerifyEquivalent(
                Order(new(1, "A", 2), new(2, "B", 1)),
                new OrderView { Id = 7, Lines = [new("B", 1), new("A", 2)], Note = "gift" },
                o => o.Ignore(x => x.Note).Unordered(x => x.Lines));
            public static void Check() => CheckEquivalent(Invoice("London"), Invoice("Paris"), o => o.Ignore(x => x.Total));
            public static void PassesLine() => VerifyEquivalent(new Tag("a"), new Tag("b"), line: 42);
        }
        """;

    private static readonly Lazy<Assembly> Intercepted = new(() => GeneratorHarness.Load((Path, Source)));

    private static readonly Lazy<Assembly> Registered = new(() => GeneratorHarness.LoadWithout(".Interceptors.g.cs", (Path, Source)));

    [VerifyTest]
    public void A_named_type_and_a_nested_type_compare_through_the_registered_comparer()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: Invoice(\"London\") is not equivalent to Invoice(\"Paris\", 31m)",
                "  Customer.Address.City: expected \"Paris\", found \"London\"",
                "  Total: expected 31, found 30"),
            SameAsIntercepted("Named"));
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Catalog.Entry { Sku = \"A\", Cost = new() { Amount = 2 } } is not equivalent to new Catalog.Entry { Sku = \"B\", Cost = new() { Amount = 3 } }",
                "  Sku: expected \"B\", found \"A\"",
                "  Cost.Amount: expected 3, found 2"),
            SameAsIntercepted("Nested"));
        Run(Registered.Value, "NamedPass");
    }

    [VerifyTest]
    public void The_module_initializer_registers_the_comparers_before_the_first_call()
    {
        var failure = Fail(Registered.Value, "Named");

        Assert.DoesNotContain("generator did not run", failure.Message);
        Assert.EndsWith($"\n  at Registered.cs:{LineOf("Named()")}", failure.Message);
    }

    [VerifyTest]
    public void Unordered_applies_to_the_list_it_names_in_the_call_that_names_it()
    {
        Assert.Equal(
            Lines(
                "  Lines: missing OrderLine { Id = 3, Sku = C, Quantity = 1 }",
                "  Lines: extra OrderLine { Id = 1, Sku = A, Quantity = 1 }"),
            Differences(SameAsIntercepted("Unordered")));
        Run(Registered.Value, "UnorderedPass");
        Assert.Equal(
            Lines(
                "  Lines[0].Id: expected 2, found 1",
                "  Lines[0].Sku: expected \"B\", found \"A\"",
                "  Lines[1].Id: expected 1, found 2",
                "  Lines[1].Sku: expected \"A\", found \"B\""),
            Differences(SameAsIntercepted("Ordered")));
    }

    [VerifyTest]
    public void Ignore_and_IgnoreEach_skip_the_members_they_name()
    {
        Assert.Equal("  Total: expected 31, found 30", Differences(SameAsIntercepted("Ignore")));
        Assert.Equal(
            Lines(
                "  Lines[0].Quantity: expected 3, found 2",
                "  Returns[0].Id: expected 10, found 1"),
            Differences(SameAsIntercepted("IgnoreEach")));
        Run(Registered.Value, "IgnoreEachUnordered");
        Run(Intercepted.Value, "IgnoreEachUnordered");
    }

    [VerifyTest]
    public void A_tolerance_compares_numbers_and_dates_within_its_value()
    {
        Assert.Equal(
            Lines(
                "  Count: expected 3 within 0.5, found 2",
                "  Weight: expected 2 within 0.25, found 2.5",
                "  PlacedAt: expected 11/17/2026 09:30:02 within 00:00:01, found 11/17/2026 09:30:00"),
            Differences(SameAsIntercepted("Tolerance")));
        Run(Registered.Value, "TolerancePass");
        Run(Intercepted.Value, "TolerancePass");
    }

    [VerifyTest]
    public void An_anonymous_type_is_registered_by_an_example_of_it()
    {
        Assert.Equal(
            Lines(
                "  Id: expected 8, found 7",
                "  Lines[0].Quantity: expected 3, found 2"),
            Differences(SameAsIntercepted("Anonymous")));
        Run(Registered.Value, "AnonymousIgnore");
        Assert.Equal("  expected { Id = 2, Name = Ada }, found { Id = 1, Name = Ada }", Differences(SameAsIntercepted("AnonymousBoth")));

        var registrations = GeneratedRegistrations(GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _));
        Assert.Contains("Register(new { Id = default(int), Name = default(string) }, new { Id = default(int), Name = default(string) }, static (actual, expected, options, differences) => differences.Equal(\"\", \"\", actual, expected));", registrations);
        Assert.Contains("Register(default(global::Sample.Order), new { Id = default(int), Lines = new[] { new { Sku = default(string), Quantity = default(int) } } }, static ", registrations);
    }

    [VerifyTest]
    public void Two_different_types_compare_through_the_comparer_registered_for_the_pair()
    {
        Assert.Equal(
            Lines(
                "  Lines[1].Quantity: expected 4, found 1",
                "  Note: expected \"gift\", found no member"),
            Differences(SameAsIntercepted("Pair")));
        Run(Registered.Value, "PairOptions");
        Run(Intercepted.Value, "PairOptions");
        Assert.Contains(
            "global::VerificationGlue.EquivalenceComparers.Register<global::Sample.Order, global::Sample.OrderView>(",
            GeneratedRegistrations(GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _)));
    }

    [VerifyTest]
    public void CheckEquivalent_records_the_differences_of_the_registered_comparer()
    {
        var scope = VerifyScope.Begin();
        Run(Registered.Value, "Check");

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Equal(
            Lines(
                "1 check failed",
                "",
                "CheckEquivalent failed: Invoice(\"London\") is not equivalent to Invoice(\"Paris\")",
                "  Customer.Address.City: expected \"Paris\", found \"London\"",
                $"  at Registered.cs:{LineOf("Check()")}"),
            failure.Message);
    }

    [VerifyTest]
    public void A_call_that_passes_its_line_gets_a_registered_comparer_and_no_interceptor()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Tag(\"a\") is not equivalent to new Tag(\"b\")",
                "  Name: expected \"b\", found \"a\""),
            SameAsIntercepted("PassesLine"));
        Assert.EndsWith("\n  at Registered.cs:42", Fail(Intercepted.Value, "PassesLine").Message);
    }

    [VerifyTest]
    public void Each_case_of_the_equivalence_specs_gives_the_same_outcome_through_the_registered_comparer()
    {
        // Private and CheckThree compare a private nested type, which the generated code cannot name,
        // so no comparer is registered for it. The options lambda of UnappliedOption names no member,
        // which the build reports as VG0010 and leaves out, and which the run time rejects.
        string[] differ = ["Private", "CheckThree", "UnappliedOption"];
        var intercepted = GeneratorHarness.Load((EquivalenceSpecs.Path, EquivalenceSpecs.Source));
        var registered = GeneratorHarness.LoadWithout(".Interceptors.g.cs", (EquivalenceSpecs.Path, EquivalenceSpecs.Source));

        var cases = intercepted.GetType("Sample.Cases")!.GetMethods(BindingFlags.Public | BindingFlags.Static).Select(method => method.Name).Except(differ).ToList();

        Assert.True(cases.Count > 80, $"{cases.Count} cases");
        Assert.Equal(cases.Select(name => name + ": " + Outcome(intercepted, name)), cases.Select(name => name + ": " + Outcome(registered, name)));
    }

    [VerifyTest]
    public void Inserting_a_line_above_a_call_leaves_the_registrations_cached()
    {
        var harness = new GeneratorDriverHarness(new VerificationGlueGenerator(), GeneratorHarness.References, GeneratorHarness.ParseOptions).WithSource(Path, Source);
        harness.Run();
        var before = GeneratedRegistrations(harness.LastRun);

        harness.WithSource(Path, Source.Replace("public static class Cases\n{", "public static class Cases\n{\n    // A line that moves each call down.\n", StringComparison.Ordinal));
        harness.Run();

        Assert.Contains(IncrementalStepRunReason.Modified, harness.StepReasons(VerificationGlueGenerator.CallsStep));
        Assert.Equal([IncrementalStepRunReason.Cached], harness.StepReasons(VerificationGlueGenerator.RegistrationsStep));
        Assert.Equal(before, GeneratedRegistrations(harness.LastRun));
    }

    /// <summary>
    /// The message of the registered comparer without its last line, after checking that the
    /// interceptor gives the same. The last line names the file: the interceptor writes its path from
    /// the project directory and <c>VerifySyntax</c> writes its name.
    /// </summary>
    private static string SameAsIntercepted(string method)
    {
        var registered = WithoutLocation(Fail(Registered.Value, method).Message);
        Assert.Equal(WithoutLocation(Fail(Intercepted.Value, method).Message), registered);
        return registered;
    }

    /// <summary>
    /// What a case does, without the lines that name its file: it passes, it throws, or it records
    /// failures in its scope. A case that takes an argument gets a tolerance that it exceeds.
    /// </summary>
    private static string Outcome(Assembly assembly, string name)
    {
        var method = assembly.GetType("Sample.Cases")!.GetMethod(name)!;
        var scope = VerifyScope.Begin();
        try
        {
            method.Invoke(null, method.GetParameters().Length == 0 ? null : [0.001m]);
        }
        catch (TargetInvocationException thrown)
        {
            var recorded = Recorded(scope);
            return "throws " + WithoutLocations(thrown.InnerException!.Message) + (recorded is null ? "" : " and records " + recorded);
        }

        return Recorded(scope) is { } failures ? "records " + failures : "passes";
    }

    /// <summary>The failures that closing the scope reports, without the lines that name their file, or null.</summary>
    private static string? Recorded(VerifyScope scope)
    {
        try
        {
            scope.Dispose();
            return null;
        }
        catch (VerifyException failure)
        {
            return WithoutLocations(failure.Message);
        }
    }

    private static string WithoutLocations(string message) =>
        string.Join("\n", message.Split('\n').Where(line => !line.StartsWith("  at ", StringComparison.Ordinal)));

    private static string GeneratedRegistrations(GeneratorDriverRunResult result) =>
        result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(RegistrationEmitter.HintName, StringComparison.Ordinal)).ToString();

    private static void Run(Assembly assembly, string method) => assembly.GetType("Sample.Cases")!.GetMethod(method)!.Invoke(null, null);

    private static VerifyException Fail(Assembly assembly, string method)
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => Run(assembly, method));
        return Assert.IsType<VerifyException>(thrown.InnerException);
    }

    private static string WithoutLocation(string message) => string.Join("\n", message.Split('\n')[..^1]);

    private static string Differences(string message) => string.Join("\n", message.Split('\n')[1..]);

    private static string Lines(params string[] lines) => string.Join("\n", lines);

    private static int LineOf(string method) =>
        Array.FindIndex(Source.Split('\n'), line => line.Contains($" {method}", StringComparison.Ordinal)) + 1;
}
