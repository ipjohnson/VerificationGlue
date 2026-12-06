using System.Collections.Immutable;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Generator.Specs;

public class EquivalenceSpecs
{
    internal const string Path = "/repo/Project/Tests/Equivalence.cs";

    internal const string Source = """
        using System;
        using System.Collections.Generic;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public enum Status { Open, Paid }

        public sealed record Address(string City, string Street);

        public sealed record Customer(string Name, Address Address);

        public sealed record Invoice(int Id, Customer? Customer, Status Status);

        public sealed class Money : IEquatable<Money>
        {
            public Money(decimal amount, string currency) { Amount = amount; Currency = currency; }
            public decimal Amount { get; }
            public string Currency { get; }
            public bool Equals(Money? other) => other is not null && other.Amount == Amount && string.Equals(other.Currency, Currency, StringComparison.OrdinalIgnoreCase);
            public override bool Equals(object? obj) => Equals(obj as Money);
            public override int GetHashCode() => Amount.GetHashCode();
            public override string ToString() => $"{Amount} {Currency}";
        }

        public sealed class Line
        {
            public string Sku = "";
            public Money Price { get; set; } = new(0, "EUR");
        }

        public struct Point
        {
            public int X;
            public int Y;
        }

        public sealed class Shape
        {
            public Point Origin { get; set; }
            public Point? Anchor { get; set; }
        }

        public sealed class Node
        {
            public int Value { get; set; }
            public Node? Next { get; set; }
        }

        public sealed class Link
        {
            public Node? From { get; set; }
            public Node? To { get; set; }
        }

        public sealed class Folder
        {
            public string Name { get; set; } = "";
            public Folder? Parent { get; set; }
            public List<Folder> Children { get; set; } = [];

            public Folder Add(string name)
            {
                Children.Add(new Folder { Name = name, Parent = this });
                return this;
            }
        }

        public sealed class Wide
        {
            public int A, B, C, D, E, F, G, H, I, J, K, L;
        }

        public sealed class Batch
        {
            public int[] Counts { get; set; } = [];
            public IReadOnlyList<string> Names { get; set; } = [];
            public Point?[] Marks { get; set; } = [];
            public int[][] Grid { get; set; } = [];
        }

        public sealed record Route(string Code, List<Address> Stops);

        public sealed record Stock(Dictionary<string, int> Levels, HashSet<string> Tags);

        public sealed record Product(int Id, string Name);

        public sealed record OrderLine(int Id, string Sku, int Quantity, Product? Product = null);

        public sealed class Order
        {
            public int Id { get; set; }
            public List<OrderLine> Lines { get; set; } = [];
            public OrderLine[] Returns { get; set; } = [];
            public IReadOnlyList<OrderLine> Shipped { get; set; } = [];
            public Point?[] Marks { get; set; } = [];
        }

        public sealed class Depot
        {
            public Dictionary<string, Address> Sites { get; set; } = new();
            public HashSet<Address> Docks { get; set; } = [];
            public IDictionary<int, Point?> Marks { get; set; } = new Dictionary<int, Point?>();
            public ISet<Point> Corners { get; set; } = new HashSet<Point>();
        }

        public sealed record LineDto(string Sku, int Quantity, decimal Price);

        public sealed record LineView(string Sku, int Quantity);

        public sealed class TotalsDto
        {
            public decimal Net { get; set; }
            public decimal Tax { get; set; }
        }

        public sealed class OrderDto
        {
            public int Id { get; set; }
            public string Customer { get; set; } = "Ada";
            public decimal Total { get; set; }
            public double Weight { get; set; }
            public DateTime PlacedAt { get; set; }
            public DateTimeOffset? ShippedAt { get; set; }
            public TotalsDto Totals { get; set; } = new();
            public List<LineDto> Lines { get; set; } = [];
            public Dictionary<string, int> Stock { get; set; } = new();
            public HashSet<string> Tags { get; set; } = [];
            public string Internal { get; set; } = "kept";
        }

        public static partial class Cases
        {
            private static readonly DateTime Placed = new(2026, 11, 17, 9, 30, 0);

            private static OrderDto Dto() => new()
            {
                Id = 7,
                Total = 30.004m,
                Weight = 2.5,
                PlacedAt = Placed,
                Totals = new TotalsDto { Net = 25m, Tax = 5.004m },
                Lines = [new("A-1", 2, 10m), new("B-2", 1, 10m)],
                Stock = new() { ["A-1"] = 3 },
                Tags = ["gift"],
            };

            public static void CrossAnonymous() => VerifyEquivalent(Dto(), new { Id = 8, Customer = "Bo", Lines = new[] { new { Sku = "A-1", Quantity = 2 }, new { Sku = "B-2", Quantity = 3 } } });
            public static void CrossAnonymousPass() => VerifyEquivalent(Dto(), new { Id = 7, Customer = "Ada", Lines = new[] { new { Sku = "A-1", Quantity = 2 }, new { Sku = "B-2", Quantity = 1 } } });
            public static void CrossAnonymousList() => VerifyEquivalent(Dto(), new { Lines = System.Linq.Enumerable.ToList(new[] { new { Sku = "A-1" }, new { Sku = "B-2" } }) });
            public static void CrossNested() => VerifyEquivalent(Dto(), new { Totals = new { Net = 26m }, Stock = new Dictionary<string, long> { ["A-1"] = 4 }, Tags = new SortedSet<string> { "gift", "wrap" } });
            public static void CrossMissing() => VerifyEquivalent(Dto(), new { Id = 7, Email = "ada@example.com" });
            public static void CrossIgnoreMissing() => VerifyEquivalent(Dto(), new { Id = 7, Email = "ada@example.com" }, o => o.Ignore(x => x.Email));
            public static void CrossConverted() => VerifyEquivalent(Dto(), new { Id = 7L, Weight = 3 });
            public static void CrossNull() => VerifyEquivalent((OrderDto?)null, new { Id = 7 });
            public static void CrossStruct() => VerifyEquivalent(new Point { X = 1, Y = 2 }, new { X = 3, Y = 2 });
            public static void CrossRecords() => VerifyEquivalent(new List<LineDto> { new("A-1", 2, 10m), new("B-2", 1, 10m) }, new[] { new LineView("A-1", 2), new LineView("B-2", 4), new LineView("C-3", 1) });
            public static void CrossUnordered() => VerifyEquivalent(Dto(), new { Lines = new[] { new { Sku = "B-2" }, new { Sku = "C-3" } } }, o => o.Unordered(x => x.Lines));
            public static void CrossUnorderedPass() => VerifyEquivalent(Dto(), new { Lines = new[] { new { Sku = "B-2" }, new { Sku = "A-1" } } }, o => o.Unordered(x => x.Lines));
            public static void CrossIgnoreEach() => VerifyEquivalent(Dto(), new { Lines = new[] { new LineView("A-1", 5), new LineView("B-2", 6) } }, o => o.IgnoreEach(x => x.Lines, line => line.Quantity));
            public static void ConvertedNumbers() => VerifyEquivalent(1, 1L);
            public static void ConvertedList() => VerifyEquivalent(new List<Address> { London }, (IReadOnlyList<Address>)new[] { Paris });

            public static void ToleranceCross() => VerifyEquivalent(Dto(), new { Total = 30m, Weight = 2.0 }, o => o.Tolerance(x => x.Total, 0.01m).Tolerance(x => x.Weight, 0.25));
            public static void ToleranceCrossPass() => VerifyEquivalent(Dto(), new { Total = 30m, Weight = 2.4 }, o => o.Tolerance(x => x.Total, 0.01m).Tolerance(x => x.Weight, 0.25));
            public static void ToleranceSameType() => VerifyEquivalent(Dto(), new OrderDto { Id = 7, Total = 30m, Weight = 2.5, PlacedAt = Placed.AddSeconds(2), Totals = new TotalsDto { Net = 25m, Tax = 5m } }, o => o.Ignore(x => x.Lines).Ignore(x => x.Stock).Ignore(x => x.Tags).Tolerance(x => x.Total, 0.01m).Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1)).Tolerance(x => x.Totals.Tax, 0.01m));
            public static void ToleranceNested() => VerifyEquivalent(Dto(), new { Totals = new { Net = 25m, Tax = 5m } }, o => o.Tolerance(x => x.Totals.Tax, 0.001m));
            public static void ToleranceDates() => VerifyEquivalent(Dto(), new { PlacedAt = Placed.AddMilliseconds(400), ShippedAt = (DateTimeOffset?)new DateTimeOffset(Placed, TimeSpan.Zero) }, o => o.Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1)).Tolerance(x => x.ShippedAt, TimeSpan.FromSeconds(1)));
            public static void ToleranceDatesOutside() => VerifyEquivalent(Dto(), new { PlacedAt = Placed.AddSeconds(3) }, o => o.Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1)));

            public static void ToleranceFromLocal(decimal within) => VerifyEquivalent(Dto(), new { Total = 30m }, o => o.Tolerance(x => x.Total, within));

            public static void CheckCross() => CheckEquivalent(Dto(), new { Id = 8, Total = 31m }, o => o.Tolerance(x => x.Total, 0.5m));

            public static void VerifyCross() => VerifyEquivalent(Dto(), new { Id = 8, Total = 31m }, o => o.Tolerance(x => x.Total, 0.5m));

            public static void VerifyToleranceSameType() => VerifyEquivalent(Dto(), new OrderDto { Id = 7, Total = 31m, Weight = 2.5, PlacedAt = Placed }, o => o.Ignore(x => x.Totals).Ignore(x => x.Lines).Ignore(x => x.Stock).Ignore(x => x.Tags).Tolerance(x => x.Total, 0.5m));

            private static Invoice Invoice(string city, Status status = Status.Open) => new(7, new Customer("Ada", new Address(city, "High St")), status);

            public static void NestedRecords() => VerifyEquivalent(Invoice("London"), Invoice("Paris", Status.Paid));
            public static void NestedRecordsPass() => VerifyEquivalent(Invoice("London"), Invoice("London"));
            public static void NullMember() => VerifyEquivalent(new Invoice(7, null, Status.Open), Invoice("Paris"));
            public static void NullActual() => VerifyEquivalent<Invoice?>(null, Invoice("Paris"));
            public static void NullExpected() => VerifyEquivalent<Invoice?>(Invoice("Paris"), null);
            public static void BothNull() => VerifyEquivalent<Invoice?>(null, null);
            public static void EquatableMember() => VerifyEquivalent(new Line { Sku = "A", Price = new(40, "EUR") }, new Line { Sku = "B", Price = new(40, "GBP") });
            public static void EquatableMemberUsesEquals() => VerifyEquivalent(new Line { Sku = "A", Price = new(40, "eur") }, new Line { Sku = "A", Price = new(40, "EUR") });
            public static void Limit() => VerifyEquivalent(new Wide(), new Wide { A = 1, B = 1, C = 1, D = 1, E = 1, F = 1, G = 1, H = 1, I = 1, J = 1, K = 1, L = 1 });
            public static void OneMore() => VerifyEquivalent(new Wide(), new Wide { A = 1, B = 1, C = 1, D = 1, E = 1, F = 1, G = 1, H = 1, I = 1, J = 1, K = 1 });
            public static void Structs() => VerifyEquivalent(new Shape { Origin = new Point { X = 1 }, Anchor = new Point { Y = 2 } }, new Shape { Origin = new Point { X = 3 }, Anchor = new Point { Y = 4 } });
            public static void NullableStruct() => VerifyEquivalent(new Shape(), new Shape { Anchor = new Point() });
            public static void Primitive() => VerifyEquivalent(3, 4);
            public static void Private() => VerifyEquivalent(new Hidden(1), new Hidden(2));
            public static void OneItem() => VerifyEquivalent(new Batch { Counts = [1, 2, 3] }, new Batch { Counts = [1, 5, 3] });
            public static void Lengths() => VerifyEquivalent(new Batch { Counts = [1, 2], Names = ["Ann", "Bo"] }, new Batch { Counts = [1, 2, 3], Names = ["Ann", "Cy", "Di"] });
            public static void NullList() => VerifyEquivalent(new Batch { Counts = null! }, new Batch { Counts = [1] });
            public static void NullableItems() => VerifyEquivalent(new Batch { Marks = [new Point { X = 1 }, null] }, new Batch { Marks = [new Point { X = 2 }, new Point()] });
            public static void NestedArrays() => VerifyEquivalent(new Batch { Grid = [[1], [2, 3]] }, new Batch { Grid = [[1], [4, 3]] });
            public static void RecordList() => VerifyEquivalent(Route("Rue"), Route("Quai"));
            public static void RecordListPass() => VerifyEquivalent(Route("Rue"), Route("Rue"));
            public static void ListRoot() => VerifyEquivalent(new List<Address> { new("London", "High St") }, new List<Address> { new("Paris", "High St"), new("Rome", "Via") });
            public static void Dictionary() => VerifyEquivalent(new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["fragile"]), new Stock(new() { ["gift"] = 5, ["card"] = 2 }, ["fragile"]));
            public static void DictionaryPass() => VerifyEquivalent(new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["fragile", "gift"]), new Stock(new() { ["wrap"] = 1, ["gift"] = 3 }, ["gift", "fragile"]));
            public static void DictionaryRoot() => VerifyEquivalent(new Dictionary<string, int> { ["gift"] = 3, ["wrap"] = 1 }, new Dictionary<string, int> { ["gift"] = 5, ["card"] = 2 });
            public static void Set() => VerifyEquivalent(new Stock(new(), ["fragile", "gift"]), new Stock(new(), ["gift", "express"]));
            public static void KeyComparers() => VerifyEquivalent(
                new Stock(new(StringComparer.OrdinalIgnoreCase) { ["Gift"] = 3 }, new(StringComparer.OrdinalIgnoreCase) { "Fragile" }),
                new Stock(new(StringComparer.OrdinalIgnoreCase) { ["gift"] = 3 }, new(StringComparer.OrdinalIgnoreCase) { "fragile" }));
            public static void Depots() => VerifyEquivalent(
                new Depot { Sites = { ["home"] = London }, Docks = [London, Paris], Marks = { [1] = new Point { X = 1 }, [2] = null }, Corners = { new Point { X = 1 } } },
                new Depot { Sites = { ["home"] = new("Paris", "High St") }, Docks = [Paris, Rome], Marks = { [1] = new Point { X = 2 }, [2] = new Point() }, Corners = { new Point { X = 2 } } });
            public static void DepotsPass() => VerifyEquivalent(
                new Depot { Sites = { ["home"] = new("London", "High St") }, Docks = [new("Paris", "Quai"), London], Marks = { [2] = null, [1] = new Point { X = 1 } }, Corners = { new Point { Y = 1 }, new Point() } },
                new Depot { Sites = { ["home"] = London }, Docks = [London, Paris], Marks = { [1] = new Point { X = 1 }, [2] = null }, Corners = { new Point(), new Point { Y = 1 } } });
            public static void SameDictionary()
            {
                var levels = new Dictionary<string, int> { ["gift"] = 3 };
                var tags = new HashSet<string> { "fragile" };
                VerifyEquivalent(new Stock(levels, tags), new Stock(levels, tags));
            }

            public static void UnorderedPass() => VerifyEquivalent(new Batch { Counts = [1, 2, 2, 3], Names = ["Ann", "Bo"] }, new Batch { Counts = [2, 3, 1, 2], Names = ["Bo", "Ann"] }, o => o.Unordered(x => x.Counts).Unordered(x => x.Names));
            public static void UnorderedDuplicates() => VerifyEquivalent(new Batch { Counts = [1, 1, 2] }, new Batch { Counts = [1, 2, 2] }, o => o.Unordered(x => x.Counts));
            public static void UnorderedRecords() => VerifyEquivalent(Stops(Paris, London, London), Stops(London, Paris, Paris), o => o.Unordered(x => x.Stops));
            public static void UnorderedRecordsPass() => VerifyEquivalent(Stops(Paris, London, Paris), Stops(Paris, Paris, London), o => o.Unordered(x => x.Stops));
            public static void UnorderedRoot() => VerifyEquivalent(new List<Address> { London, Paris }, new List<Address> { Paris, Paris }, o => o.Unordered(x => x));
            public static void IgnoreNested() => VerifyEquivalent(Invoice("London"), Invoice("Paris", Status.Paid), o => o.Ignore(x => x.Customer!.Address.City));
            public static void IgnoreConditional() => VerifyEquivalent(Invoice("London"), Invoice("Paris"), o => o.Ignore(x => x.Customer?.Address.City));
            public static void IgnoreAll() => VerifyEquivalent(Invoice("London"), Invoice("Paris", Status.Paid), o => o.Ignore(x => x.Customer).Ignore(x => x.Status));
            public static void PrimitiveWithOptions() => VerifyEquivalent(3, 4, o => o);
            public static void UnappliedOption() => VerifyEquivalent(Invoice("London"), Invoice("Paris", Status.Paid), o => o.Ignore(x => x.Customer!.Name.Trim()).Ignore(x => x.Status));

            private static readonly Address London = new("London", "High St");
            private static readonly Address Paris = new("Paris", "Quai");
            private static readonly Address Rome = new("Rome", "Via");

            private static Route Stops(params Address[] stops) => new("R1", [.. stops]);


            private static Order Lines(params OrderLine[] lines) => new() { Lines = [.. lines] };

            public static void IgnoreEachList() => VerifyEquivalent(Lines(new(1, "A", 2), new(2, "B", 1)), Lines(new(10, "A", 2), new(20, "B", 3)), o => o.IgnoreEach(x => x.Lines, line => line.Id));
            public static void IgnoreEachListPass() => VerifyEquivalent(Lines(new(1, "A", 2), new(2, "B", 1)), Lines(new(10, "A", 2), new(20, "B", 1)), o => o.IgnoreEach(x => x.Lines, line => line.Id));
            public static void WithoutIgnoreEach() => VerifyEquivalent(Lines(new(1, "A", 2), new(2, "B", 1)), Lines(new(10, "A", 2), new(20, "B", 1)));
            public static void IgnoreEachArray() => VerifyEquivalent(new Order { Returns = [new(1, "A", 2)] }, new Order { Returns = [new(10, "B", 2)] }, o => o.IgnoreEach(x => x.Returns, line => line.Id));
            public static void IgnoreEachSiblings() => VerifyEquivalent(
                new Order { Lines = [new(1, "A", 2)], Returns = [new(1, "A", 2)], Shipped = [new(1, "A", 2)] },
                new Order { Lines = [new(10, "A", 2)], Returns = [new(10, "A", 2)], Shipped = [new(10, "A", 2)] },
                o => o.IgnoreEach(x => x.Lines, line => line.Id));

            public static void IgnoreEachSharedLines()
            {
                var actual = new OrderLine(1, "A", 2);
                var expected = new OrderLine(10, "A", 2);
                VerifyEquivalent(new Order { Lines = [actual], Shipped = [actual] }, new Order { Lines = [expected], Shipped = [expected] }, o => o.IgnoreEach(x => x.Lines, line => line.Id));
            }

            public static void IgnoreEachSharedLinesLast()
            {
                var actual = new OrderLine(1, "A", 2);
                var expected = new OrderLine(10, "A", 2);
                VerifyEquivalent(new Order { Lines = [actual], Shipped = [actual] }, new Order { Lines = [expected], Shipped = [expected] }, o => o.IgnoreEach(x => x.Shipped, line => line.Id));
            }

            public static void IgnoreEachUnorderedPass() => VerifyEquivalent(
                Lines(new(1, "A", 2), new(2, "B", 1), new(3, "B", 1)),
                Lines(new(20, "B", 1), new(10, "A", 2), new(30, "B", 1)),
                o => o.Unordered(x => x.Lines).IgnoreEach(x => x.Lines, line => line.Id));

            public static void IgnoreEachUnorderedDuplicates() => VerifyEquivalent(
                Lines(new(1, "A", 2), new(2, "A", 2), new(3, "B", 1)),
                Lines(new(4, "A", 2), new(5, "B", 1), new(6, "B", 1)),
                o => o.IgnoreEach(x => x.Lines, line => line.Id).Unordered(x => x.Lines));

            public static void IgnoreEachRoot() => VerifyEquivalent(new List<OrderLine> { new(1, "A", 2) }, new List<OrderLine> { new(2, "A", 3) }, o => o.IgnoreEach(x => x, line => line.Id));
            public static void IgnoreEachNested() => VerifyEquivalent(
                Lines(new OrderLine(1, "A", 2, new Product(1, "Pen"))),
                Lines(new OrderLine(1, "A", 2, new Product(2, "Ink"))),
                o => o.IgnoreEach(x => x.Lines, line => line.Product!.Id));

            public static void IgnoreEachNullableItems() => VerifyEquivalent(
                new Order { Marks = [new Point { X = 1, Y = 1 }, null] },
                new Order { Marks = [new Point { X = 2, Y = 2 }, null] },
                o => o.IgnoreEach(x => x.Marks, mark => mark?.X));

            public static void CheckIgnoreEach() => CheckEquivalent(Lines(new(1, "A", 2), new(2, "B", 1)), Lines(new(10, "A", 2), new(20, "B", 3)), o => o.IgnoreEach(x => x.Lines, line => line.Id));

            public static void VerifyIgnoreEach() => VerifyEquivalent(Lines(new(1, "A", 2), new(2, "B", 1)), Lines(new(10, "A", 2), new(20, "B", 3)), o => o.IgnoreEach(x => x.Lines, line => line.Id));

            private static Route Route(string street) => new("R1", [new Address("London", "High St"), new Address("Paris", street)]);

            public static void Cycle()
            {
                var actual = new Node { Value = 1 };
                actual.Next = actual;
                var expected = new Node { Value = 1 };
                expected.Next = expected;
                VerifyEquivalent(actual, expected);
            }

            private static Node Loop(int value)
            {
                var node = new Node { Value = value };
                node.Next = node;
                return node;
            }

            public static void ActualCycle() => VerifyEquivalent(Loop(1), new Node { Value = 1, Next = new Node { Value = 1 } });
            public static void ExpectedCycle() => VerifyEquivalent(new Node { Value = 1, Next = new Node { Value = 1 } }, Loop(1));
            public static void CycleDepths()
            {
                var expected = new Node { Value = 1 };
                expected.Next = new Node { Value = 1, Next = expected };
                VerifyEquivalent(new Node { Value = 1, Next = Loop(1) }, expected);
            }

            public static void SharedReference()
            {
                var shared = new Node { Value = 1 };
                VerifyEquivalent(new Link { From = shared, To = shared }, new Link { From = new Node { Value = 1 }, To = new Node { Value = 2 } });
            }

            public static void SharedReferencePass()
            {
                var shared = new Node { Value = 1 };
                VerifyEquivalent(new Link { From = shared, To = shared }, new Link { From = new Node { Value = 1 }, To = new Node { Value = 1 } });
            }

            public static void ParentLinks() => VerifyEquivalent(new Folder { Name = "root" }.Add("a").Add("b"), new Folder { Name = "root" }.Add("a").Add("c"));
            public static void ParentLinksPass() => VerifyEquivalent(new Folder { Name = "root" }.Add("a").Add("b"), new Folder { Name = "root" }.Add("a").Add("b"));
            public static void ParentLinksUnordered() => VerifyEquivalent(new Folder { Name = "root" }.Add("a").Add("b"), new Folder { Name = "root" }.Add("b").Add("a"), o => o.Unordered(x => x.Children));


            public static void CheckThree()
            {
                CheckEquivalent(Invoice("London"), Invoice("Paris"));
                CheckEquivalent(Invoice("London"), Invoice("London"));
                CheckEquivalent(new Hidden(1), new Hidden(2));
            }

            public static void CheckWithOptions() => CheckEquivalent(Invoice("London"), Invoice("Paris", Status.Paid), o => o.Ignore(x => x.Customer!.Address.City));


            private sealed record Hidden(int Value);
        }
        """;

    private static readonly Lazy<Assembly> Assembly = new(() => GeneratorHarness.Load((Path, Source)));

    [VerifyTest]
    public void Nested_records_list_the_path_of_each_member_that_differs()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: Invoice(\"London\") is not equivalent to Invoice(\"Paris\", Status.Paid)",
                "  Customer.Address.City: expected \"Paris\", found \"London\"",
                "  Status: expected Paid, found Open",
                $"  at Tests/Equivalence.cs:{LineOf("NestedRecords()")}"),
            Fail("NestedRecords").Message);
    }

    [VerifyTest]
    public void Equivalent_values_pass()
    {
        Run("NestedRecordsPass");
        Run("BothNull");
        Run("EquatableMemberUsesEquals");
        Run("Cycle");
        Run("RecordListPass");
        Run("SameDictionary");
        Run("DictionaryPass");
    }

    [VerifyTest]
    public void An_array_member_names_the_index_of_the_item_that_differs()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Batch { Counts = [1, 2, 3] } is not equivalent to new Batch { Counts = [1, 5, 3] }",
                "  Counts[1]: expected 5, found 2",
                $"  at Tests/Equivalence.cs:{LineOf("OneItem()")}"),
            Fail("OneItem").Message);
    }

    [VerifyTest]
    public void Lists_of_different_lengths_give_the_counts_and_compare_the_shared_items()
    {
        Assert.Equal(
            "  Counts: expected 3 items, found 2 items\n  Names: expected 3 items, found 2 items\n  Names[1]: expected \"Cy\", found \"Bo\"",
            string.Join("\n", Fail("Lengths").Message.Split('\n')[1..4]));
        Assert.Equal("  Counts: expected [1], found null", Fail("NullList").Message.Split('\n')[1]);
    }

    [VerifyTest]
    public void A_list_of_records_walks_each_item()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: Route(\"Rue\") is not equivalent to Route(\"Quai\")",
                "  Stops[1].Street: expected \"Quai\", found \"Rue\"",
                $"  at Tests/Equivalence.cs:{LineOf("RecordList()")}"),
            Fail("RecordList").Message);
        Assert.Equal(
            "  expected 2 items, found 1 item\n  [0].City: expected \"Paris\", found \"London\"",
            string.Join("\n", Fail("ListRoot").Message.Split('\n')[1..3]));
    }

    [VerifyTest]
    public void Nullable_struct_items_and_nested_arrays_are_walked()
    {
        Assert.Equal(
            "  Marks[0].X: expected 2, found 1\n  Marks[1]: expected Sample.Point, found null",
            string.Join("\n", Fail("NullableItems").Message.Split('\n')[1..3]));
        Assert.Equal("  Grid[1][0]: expected 4, found 2", Fail("NestedArrays").Message.Split('\n')[1]);
    }

    [VerifyTest]
    public void A_dictionary_compares_by_key_and_lists_differing_missing_and_extra_entries()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Stock(new() { [\"gift\"] = 3, [\"wrap\"] = 1 }, [\"fragile\"]) is not equivalent to new Stock(new() { [\"gift\"] = 5, [\"card\"] = 2 }, [\"fragile\"])",
                "  Levels[\"gift\"]: expected 5, found 3",
                "  Levels: missing \"card\": 2",
                "  Levels: extra \"wrap\": 1",
                $"  at Tests/Equivalence.cs:{LineOf("Dictionary()")}"),
            Fail("Dictionary").Message);
        Assert.Equal(
            "  [\"gift\"]: expected 5, found 3\n  missing \"card\": 2\n  extra \"wrap\": 1",
            string.Join("\n", Fail("DictionaryRoot").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void A_set_compares_without_order_and_lists_missing_and_extra_items()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Stock(new(), [\"fragile\", \"gift\"]) is not equivalent to new Stock(new(), [\"gift\", \"express\"])",
                "  Tags: missing \"express\"",
                "  Tags: extra \"fragile\"",
                $"  at Tests/Equivalence.cs:{LineOf("Set()")}"),
            Fail("Set").Message);
    }

    [VerifyTest]
    public void Dictionaries_and_sets_use_their_own_comparers_for_keys_and_items_they_do_not_walk()
    {
        Run("KeyComparers");
    }

    [VerifyTest]
    public void Dictionary_values_and_set_items_of_walked_types_compare_member_by_member()
    {
        Run("DepotsPass");
        Assert.Equal(
            Lines(
                "  Sites[\"home\"].City: expected \"Paris\", found \"London\"",
                "  Docks: missing Address { City = Rome, Street = Via }",
                "  Docks: extra Address { City = London, Street = High St }",
                "  Marks[1].X: expected 2, found 1",
                "  Marks[2]: expected Sample.Point, found null",
                "  Corners: missing Sample.Point",
                "  Corners: extra Sample.Point"),
            string.Join("\n", Fail("Depots").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void Null_on_either_side_is_a_difference_at_that_path()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Invoice(7, null, Status.Open) is not equivalent to Invoice(\"Paris\")",
                "  Customer: expected Customer { Name = Ada, Address = Address { City = Paris, Street = High St } }, found null",
                $"  at Tests/Equivalence.cs:{LineOf("NullMember()")}"),
            Fail("NullMember").Message);
        Assert.Equal(
            "VerifyEquivalent failed: null is not equivalent to Invoice(\"Paris\")\n" +
            "  expected Invoice { Id = 7, Customer = Customer { Name = Ada, Address = Address { City = Paris, Street = High St } }, Status = Open }, found null",
            FirstLines(Fail("NullActual").Message, 2));
        Assert.Equal(
            "VerifyEquivalent failed: Invoice(\"Paris\") is not equivalent to null\n" +
            "  expected null, found Invoice { Id = 7, Customer = Customer { Name = Ada, Address = Address { City = Paris, Street = High St } }, Status = Open }",
            FirstLines(Fail("NullExpected").Message, 2));
    }

    [VerifyTest]
    public void An_IEquatable_member_compares_with_Equals()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Line { Sku = \"A\", Price = new(40, \"EUR\") } is not equivalent to new Line { Sku = \"B\", Price = new(40, \"GBP\") }",
                "  Sku: expected \"B\", found \"A\"",
                "  Price: expected 40 GBP, found 40 EUR",
                $"  at Tests/Equivalence.cs:{LineOf("EquatableMember()")}"),
            Fail("EquatableMember").Message);
    }

    [VerifyTest]
    public void The_message_lists_ten_differences_and_counts_the_rest()
    {
        var lines = Fail("Limit").Message.Split('\n');

        Assert.Equal(13, lines.Length);
        Assert.Equal("  A: expected 1, found 0", lines[1]);
        Assert.Equal("  J: expected 1, found 0", lines[10]);
        Assert.Equal("  and 2 more differences", lines[11]);
        Assert.Equal("  and 1 more difference", Fail("OneMore").Message.Split('\n')[11]);
    }

    [VerifyTest]
    public void Struct_members_are_walked()
    {
        Assert.Equal(
            "  Origin.X: expected 3, found 1\n  Anchor.Y: expected 4, found 2",
            string.Join("\n", Fail("Structs").Message.Split('\n')[1..3]));
        Assert.Equal("  Anchor: expected Sample.Point, found null", Fail("NullableStruct").Message.Split('\n')[1]);
    }

    [VerifyTest]
    public void A_type_with_no_comparer_compares_with_Equals_and_keeps_the_file_and_line()
    {
        Assert.Equal(
            Lines("VerifyEquivalent failed: 3 is not equivalent to 4", "  expected 4, found 3", $"  at Tests/Equivalence.cs:{LineOf("Primitive()")}"),
            Fail("Primitive").Message);
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Hidden(1) is not equivalent to new Hidden(2)",
                "  expected Hidden { Value = 2 }, found Hidden { Value = 1 }",
                $"  at Tests/Equivalence.cs:{LineOf("Private()")}"),
            Fail("Private").Message);
    }

    [VerifyTest]
    public void An_unordered_list_counts_duplicates_and_lists_missing_and_extra_items()
    {
        Run("UnorderedPass");
        Run("UnorderedRecordsPass");
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Batch { Counts = [1, 1, 2] } is not equivalent to new Batch { Counts = [1, 2, 2] }",
                "  Counts: missing 2",
                "  Counts: extra 1",
                $"  at Tests/Equivalence.cs:{LineOf("UnorderedDuplicates()")}"),
            Fail("UnorderedDuplicates").Message);
        Assert.Equal(
            "  Stops: missing Address { City = Paris, Street = Quai }\n  Stops: extra Address { City = London, Street = High St }",
            string.Join("\n", Fail("UnorderedRecords").Message.Split('\n')[1..3]));
        Assert.Equal(
            "  missing Address { City = Paris, Street = Quai }\n  extra Address { City = London, Street = High St }",
            string.Join("\n", Fail("UnorderedRoot").Message.Split('\n')[1..3]));
    }

    [VerifyTest]
    public void Ignore_skips_a_nested_member_and_only_that_member()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: Invoice(\"London\") is not equivalent to Invoice(\"Paris\", Status.Paid)",
                "  Status: expected Paid, found Open",
                $"  at Tests/Equivalence.cs:{LineOf("IgnoreNested()")}"),
            Fail("IgnoreNested").Message);
        Run("IgnoreConditional");
        Run("IgnoreAll");

        // The same Invoice and Address types still compare City in a call without the option.
        Assert.Contains("Customer.Address.City: expected \"Paris\", found \"London\"", Fail("NestedRecords").Message);
    }

    [VerifyTest]
    public void IgnoreEach_skips_the_member_on_each_item_of_a_list_and_compares_the_rest()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: Lines(new(1, \"A\", 2), new(2, \"B\", 1)) is not equivalent to Lines(new(10, \"A\", 2), new(20, \"B\", 3))",
                "  Lines[1].Quantity: expected 3, found 1",
                $"  at Tests/Equivalence.cs:{LineOf("IgnoreEachList()")}"),
            Fail("IgnoreEachList").Message);
        Run("IgnoreEachListPass");
        Assert.Equal(
            "  Lines[0].Id: expected 10, found 1\n  Lines[1].Id: expected 20, found 2",
            string.Join("\n", Fail("WithoutIgnoreEach").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void IgnoreEach_applies_to_an_array_the_value_itself_a_member_chain_and_nullable_struct_items()
    {
        Assert.Equal("  Returns[0].Sku: expected \"B\", found \"A\"", string.Join("\n", Fail("IgnoreEachArray").Message.Split('\n')[1..^1]));
        Assert.Equal("  [0].Quantity: expected 3, found 2", string.Join("\n", Fail("IgnoreEachRoot").Message.Split('\n')[1..^1]));
        Assert.Equal("  Lines[0].Product.Name: expected \"Ink\", found \"Pen\"", string.Join("\n", Fail("IgnoreEachNested").Message.Split('\n')[1..^1]));
        Assert.Equal("  Marks[0].Y: expected 2, found 1", string.Join("\n", Fail("IgnoreEachNullableItems").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void IgnoreEach_leaves_sibling_collections_of_the_same_item_type_comparing_the_member()
    {
        Assert.Equal(
            "  Returns[0].Id: expected 10, found 1\n  Shipped[0].Id: expected 10, found 1",
            string.Join("\n", Fail("IgnoreEachSiblings").Message.Split('\n')[1..^1]));

        // The same pair of lines in both lists still compares Id in the list without the option.
        Assert.Equal("  Shipped[0].Id: expected 10, found 1", string.Join("\n", Fail("IgnoreEachSharedLines").Message.Split('\n')[1..^1]));
        Assert.Equal("  Lines[0].Id: expected 10, found 1", string.Join("\n", Fail("IgnoreEachSharedLinesLast").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void IgnoreEach_with_Unordered_matches_items_without_the_member_and_counts_duplicates()
    {
        Run("IgnoreEachUnorderedPass");
        Assert.Equal(
            "  Lines: missing OrderLine { Id = 6, Sku = B, Quantity = 1, Product =  }\n  Lines: extra OrderLine { Id = 2, Sku = A, Quantity = 2, Product =  }",
            string.Join("\n", Fail("IgnoreEachUnorderedDuplicates").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void CheckEquivalent_and_VerifyEquivalent_apply_IgnoreEach()
    {
        var scope = VerifyScope.Begin();
        Run("CheckIgnoreEach");

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Equal(
            Lines(
                "1 check failed",
                "",
                "CheckEquivalent failed: Lines(new(1, \"A\", 2), new(2, \"B\", 1)) is not equivalent to Lines(new(10, \"A\", 2), new(20, \"B\", 3))",
                "  Lines[1].Quantity: expected 3, found 1",
                $"  at Tests/Equivalence.cs:{LineOf("CheckIgnoreEach()")}"),
            failure.Message);

        var thrown = Assert.Throws<TargetInvocationException>(() => Assembly.Value.GetType("Sample.Cases")!.GetMethod("VerifyIgnoreEach")!.Invoke(null, null));
        Assert.Equal("  Lines[1].Quantity: expected 3, found 1", string.Join("\n", thrown.InnerException!.Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void VG0010_reports_an_IgnoreEach_selector_at_the_lambda_that_is_wrong()
    {
        var diagnostics = Analyze(
            "VerifyEquivalent(order, order, o => o.IgnoreEach(x => x.Lines.Where(l => l.Id > 0), l => l.Id));",
            "VerifyEquivalent(order, order, o => o.IgnoreEach(x => x.Lines, l => l).IgnoreEach(x => x.Lines, l => l.Sku.Trim()).IgnoreEach(x => x.Lines, l => l.Sku.Length));",
            "VerifyEquivalent(order, order, o => o.IgnoreEach(x => x.Lines, l => l.Hidden).IgnoreEach(x => x.Tags, t => t.Length));",
            "VerifyEquivalent(stock, stock, o => o.IgnoreEach(x => x.Levels, e => e.Value).IgnoreEach(x => x.Tags, t => t.Length));",
            "VerifyEquivalent(order, order, o => o.Ignore(x => x.Lines[0].Id).Ignore(x => x.Lines.Select(l => l.Id)));");

        Assert.Equal(
            [
                "VG0010: The VerifyEquivalent option 'x => x.Lines.Where(l => l.Id > 0)' is not applied, because it is not a chain of member accesses on the lambda's parameter, such as 'x => x.Lines'",
                "VG0010: The VerifyEquivalent option 'l => l' is not applied, because IgnoreEach needs a member of each item, and the lambda names the item itself",
                "VG0010: The VerifyEquivalent option 'l => l.Sku.Trim()' is not applied, because it is not a chain of member accesses on the lambda's parameter, such as 'x => x.Lines'",
                "VG0010: The VerifyEquivalent option 'l => l.Sku.Length' is not applied, because the comparer compares 'Lines[*].Sku' with Equals, so it does not read 'Length'",
                "VG0010: The VerifyEquivalent option 'l => l.Hidden' is not applied, because 'Hidden' is not a public field or property that the comparer reads",
                "VG0010: The VerifyEquivalent option 't => t.Length' is not applied, because the comparer compares 'Tags[*]' with Equals, so it does not read 'Length'",
                "VG0010: The VerifyEquivalent option 'x => x.Levels' is not applied, because 'Levels' is not an array or a list that the comparer walks",
                "VG0010: The VerifyEquivalent option 'x => x.Tags' is not applied, because 'Tags' is not an array or a list that the comparer walks",
                "VG0010: The VerifyEquivalent option 'x => x.Lines[0].Id' is not applied, because it is not a chain of member accesses on the lambda's parameter, such as 'x => x.Lines'. To skip a member on each item, use IgnoreEach(x => x.Lines, item => item.Id)",
                "VG0010: The VerifyEquivalent option 'x => x.Lines.Select(l => l.Id)' is not applied, because it is not a chain of member accesses on the lambda's parameter, such as 'x => x.Lines'. To skip a member on each item, use IgnoreEach(x => x.Lines, item => item.Id)",
            ],
            diagnostics.Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
        Assert.All(diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity));
        Assert.Equal("l => l.Sku.Length", diagnostics[3].Location.SourceTree!.GetText().ToString(diagnostics[3].Location.SourceSpan));
    }

    [VerifyTest]
    public void An_option_that_VG0010_reports_is_left_out_and_the_others_apply()
    {
        Assert.Equal("  Customer.Address.City: expected \"Paris\", found \"London\"", string.Join("\n", Fail("UnappliedOption").Message.Split('\n')[1..^1]));
        Assert.Equal(
            Lines("VerifyEquivalent failed: 3 is not equivalent to 4", "  expected 4, found 3", $"  at Tests/Equivalence.cs:{LineOf("PrimitiveWithOptions()")}"),
            Fail("PrimitiveWithOptions").Message);
    }

    [VerifyTest]
    public void VG0010_reports_an_option_lambda_that_is_not_a_member_access()
    {
        var diagnostics = Analyze(
            "VerifyEquivalent(batch, batch, o => o.Unordered(x => x.Counts.Where(c => c > 0)).Ignore(x => x.Names[0]).Unordered(x => x.Names));",
            "VerifyEquivalent(invoice, invoice, o => o.Ignore(x => x.Customer!.Name.Trim()).Ignore(x => x.Customer!.Name.Length).Ignore(x => x));",
            "VerifyEquivalent(invoice, invoice, o => o.Unordered(x => x.Customer!.Name));",
            "VerifyEquivalent(invoice, invoice, options);",
            "VerifyEquivalent(batch, batch, o => o.Ignore(x => x.Hidden));",
            "VerifyEquivalent(stock, stock, o => o.Ignore(x => x.Levels.Count).Unordered(x => x.Tags));");

        Assert.Equal(
            [
                "VG0010: The VerifyEquivalent option 'x => x.Counts.Where(c => c > 0)' is not applied, because it is not a chain of member accesses on the lambda's parameter, such as 'x => x.Lines'",
                "VG0010: The VerifyEquivalent option 'x => x.Names[0]' is not applied, because it is not a chain of member accesses on the lambda's parameter, such as 'x => x.Lines'",
                "VG0010: The VerifyEquivalent option 'x => x.Customer!.Name.Trim()' is not applied, because it is not a chain of member accesses on the lambda's parameter, such as 'x => x.Lines'",
                "VG0010: The VerifyEquivalent option 'x => x.Customer!.Name.Length' is not applied, because the comparer compares 'Customer.Name' with Equals, so it does not read 'Length'",
                "VG0010: The VerifyEquivalent option 'x => x' is not applied, because Ignore needs a member, and the lambda names the value itself",
                "VG0010: The VerifyEquivalent option 'x => x.Customer!.Name' is not applied, because 'Customer.Name' is not an array or a list that the comparer walks",
                "VG0010: The VerifyEquivalent option 'options' is not applied, because it is not a lambda that calls Unordered, Ignore, IgnoreEach and Tolerance on its parameter",
                "VG0010: The VerifyEquivalent option 'x => x.Hidden' is not applied, because 'Hidden' is not a public field or property that the comparer reads",
                "VG0010: The VerifyEquivalent option 'x => x.Levels.Count' is not applied, because the comparer compares the items of 'Levels', so it does not read 'Count'",
                "VG0010: The VerifyEquivalent option 'x => x.Tags' is not applied, because 'Tags' is not an array or a list that the comparer walks",
            ],
            diagnostics.Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
        Assert.All(diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity));
        Assert.Equal("x => x.Counts.Where(c => c > 0)", diagnostics[0].Location.SourceTree!.GetText().ToString(diagnostics[0].Location.SourceSpan));
    }

    [VerifyTest]
    public void A_cycle_on_the_actual_side_only_is_a_difference_at_its_path()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: Loop(1) is not equivalent to new Node { Value = 1, Next = new Node { Value = 1 } }",
                "  Next: expected no cycle, found a cycle back to the root",
                $"  at Tests/Equivalence.cs:{LineOf("ActualCycle()")}"),
            Fail("ActualCycle").Message);
    }

    [VerifyTest]
    public void A_cycle_on_the_expected_side_only_is_a_difference_at_its_path()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: new Node { Value = 1, Next = new Node { Value = 1 } } is not equivalent to Loop(1)",
                "  Next: expected a cycle back to the root, found no cycle",
                $"  at Tests/Equivalence.cs:{LineOf("ExpectedCycle()")}"),
            Fail("ExpectedCycle").Message);
    }

    [VerifyTest]
    public void Cycles_back_to_different_depths_name_both_values()
    {
        Assert.Equal("  Next.Next: expected a cycle back to the root, found a cycle back to Next", string.Join("\n", Fail("CycleDepths").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void Cycles_back_to_the_same_depth_on_both_sides_are_equivalent()
    {
        Run("Cycle");
        Run("ParentLinksPass");
        Run("ParentLinksUnordered");
        Assert.Equal("  Children[1].Name: expected \"c\", found \"b\"", string.Join("\n", Fail("ParentLinks").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void A_shared_reference_that_is_not_a_cycle_compares_at_each_path()
    {
        Run("SharedReferencePass");
        Assert.Equal("  To.Value: expected 2, found 1", string.Join("\n", Fail("SharedReference").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void VG0011_reports_each_type_the_comparer_cannot_walk_at_the_call()
    {
        var diagnostics = Analyze(
            "VerifyEquivalent(session, session);",
            "VerifyEquivalent(new Secret(), new Secret());",
            "VerifyEquivalent(new Opaque(), new Opaque());",
            "VerifyEquivalent(invoice, invoice);");

        Assert.Equal(
            [
                "VG0011: VerifyEquivalent compares 'Token' by reference, because it has no public field or property and does not implement IEquatable<Token>",
                "VG0011: VerifyEquivalent compares 'Handle' with ValueType.Equals, because it has no public field or property and does not implement IEquatable<Handle>",
                "VG0011: VerifyEquivalent compares 'Tests.Secret' by reference, because the generated code cannot name it",
            ],
            diagnostics.Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
        Assert.All(diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal("VerifyEquivalent(session, session)", diagnostics[0].Location.SourceTree!.GetText().ToString(diagnostics[0].Location.SourceSpan));
    }

    [VerifyTest]
    public void CheckEquivalent_records_each_failure_in_the_scope_and_continues()
    {
        var scope = VerifyScope.Begin();
        Run("CheckThree");
        Run("CheckWithOptions");

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        var first = LineOf("CheckThree()") + 2;
        Assert.Equal(
            Lines(
                "3 checks failed",
                "",
                "CheckEquivalent failed: Invoice(\"London\") is not equivalent to Invoice(\"Paris\")",
                "  Customer.Address.City: expected \"Paris\", found \"London\"",
                $"  at Tests/Equivalence.cs:{first}",
                "",
                "CheckEquivalent failed: new Hidden(1) is not equivalent to new Hidden(2)",
                "  expected Hidden { Value = 2 }, found Hidden { Value = 1 }",
                $"  at Tests/Equivalence.cs:{first + 2}",
                "",
                "CheckEquivalent failed: Invoice(\"London\") is not equivalent to Invoice(\"Paris\", Status.Paid)",
                "  Status: expected Paid, found Open",
                $"  at Tests/Equivalence.cs:{LineOf("CheckWithOptions()")}"),
            failure.Message);
    }

    [VerifyTest]
    public Task CheckEquivalent_with_no_scope_throws_like_VerifyEquivalent() => OutsideTheRunnersScope(() =>
    {
        Assert.Equal(
            Lines(
                "CheckEquivalent failed: Invoice(\"London\") is not equivalent to Invoice(\"Paris\", Status.Paid)",
                "  Status: expected Paid, found Open",
                $"  at Tests/Equivalence.cs:{LineOf("CheckWithOptions()")}"),
            Fail("CheckWithOptions").Message);
        Assert.StartsWith("CheckEquivalent failed: Invoice(\"London\") is not equivalent to Invoice(\"Paris\")\n", Fail("CheckThree").Message);
    });

    [VerifyTest]
    public void VG0010_and_VG0011_name_CheckEquivalent_at_its_call()
    {
        var diagnostics = Analyze(
            "CheckEquivalent(invoice, invoice, o => o.Ignore(x => x.Customer!.Name.Length));",
            "CheckEquivalent(new Secret(), new Secret());");

        Assert.Equal(
            [
                "VG0010: The CheckEquivalent option 'x => x.Customer!.Name.Length' is not applied, because the comparer compares 'Customer.Name' with Equals, so it does not read 'Length'",
                "VG0011: CheckEquivalent compares 'Tests.Secret' by reference, because the generated code cannot name it",
            ],
            diagnostics.Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
    }

    [VerifyTest]
    public void VG0016_reports_a_call_whose_type_contains_a_type_parameter()
    {
        const string Fallback = "with Equals unless another call compares the closed type, because the generator cannot write a comparer for";
        var diagnostics = Analyze(
            "void Generic<T>(T actual, T expected) => VerifyEquivalent(actual, expected);",
            "void Explicit<T>(T actual, T expected) => VerifyEquivalent<T>(actual, expected);",
            "void Items<T>(List<T> actual, List<T> expected) => VerifyEquivalent(actual, expected);",
            "void Entries<TKey, TValue>(Dictionary<TKey, TValue> actual, Dictionary<TKey, TValue> expected) where TKey : notnull => VerifyEquivalent(actual, expected);",
            "void Checked<T>(T actual, T expected) => CheckEquivalent(actual, expected);",
            "void Pair<TActual, TExpected>(TActual actual, TExpected expected) => VerifyEquivalent(actual, expected);",
            "void CheckedPair<TActual, TExpected>(TActual actual, TExpected expected) => CheckEquivalent(actual, expected);",
            "void Mixed<T>(Invoice actual, T expected) => VerifyEquivalent(actual, expected);",
            "void Optioned<T>(T actual, T expected) => VerifyEquivalent(actual, expected, o => o);");

        Assert.Equal(
            [
                $"VG0016: VerifyEquivalent compares 'T' {Fallback} the type parameter 'T'",
                $"VG0016: VerifyEquivalent compares 'T' {Fallback} the type parameter 'T'",
                $"VG0016: VerifyEquivalent compares 'List<T>' {Fallback} the type parameter 'T'",
                $"VG0016: VerifyEquivalent compares 'Dictionary<TKey, TValue>' {Fallback} the type parameters 'TKey' and 'TValue'",
                $"VG0016: CheckEquivalent compares 'T' {Fallback} the type parameter 'T'",
                $"VG0016: VerifyEquivalent compares 'TActual' {Fallback} the type parameter 'TActual'",
                $"VG0016: VerifyEquivalent compares 'TExpected' {Fallback} the type parameter 'TExpected'",
                $"VG0016: CheckEquivalent compares 'TActual' {Fallback} the type parameter 'TActual'",
                $"VG0016: CheckEquivalent compares 'TExpected' {Fallback} the type parameter 'TExpected'",
                $"VG0016: VerifyEquivalent compares 'T' {Fallback} the type parameter 'T'",
                $"VG0016: VerifyEquivalent compares 'T' {Fallback} the type parameter 'T'",
            ],
            diagnostics.Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
        Assert.All(diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal("VerifyEquivalent(actual, expected)", diagnostics[0].Location.SourceTree!.GetText().ToString(diagnostics[0].Location.SourceSpan));
    }

    [VerifyTest]
    public void VG0016_does_not_report_a_call_with_concrete_types()
    {
        Assert.Empty(Analyze(
            "VerifyEquivalent(invoice, invoice);",
            "VerifyEquivalent<Invoice>(invoice, invoice);",
            "CheckEquivalent(invoice, invoice);",
            "VerifyEquivalent(invoice, new { Id = 1 });",
            "CheckEquivalent(invoice, new { Id = 1 });",
            "VerifyEquivalent(new List<Invoice> { invoice }, new List<Invoice> { invoice });",
            "void Generic<T>(T value) => VerifyEquivalent(invoice, invoice);"));
    }

    [VerifyTest]
    public void VG0016_reports_a_call_in_a_VerifyHelper_method_and_in_a_generic_class()
    {
        var diagnostics = GeneratorHarness.Analyze("""
            using VerificationGlue;
            using static VerificationGlue.VerifySyntax;

            public sealed record Invoice(int Id);

            public static class InvoiceChecks
            {
                [VerifyHelper]
                public static void CheckSame<T>(T actual, T expected) => VerifyEquivalent(actual, expected);

                public static void Run(Invoice invoice) => CheckSame(invoice, invoice);
            }

            public sealed class Fixture<TItem>
            {
                public void Compare(TItem[] actual, TItem[] expected) => CheckEquivalent(actual, expected);
            }
            """);

        Assert.Equal(
            [
                "VG0016: VerifyEquivalent compares 'T' with Equals unless another call compares the closed type, because the generator cannot write a comparer for the type parameter 'T'",
                "VG0016: CheckEquivalent compares 'TItem[]' with Equals unless another call compares the closed type, because the generator cannot write a comparer for the type parameter 'TItem'",
            ],
            diagnostics.Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
    }

    [VerifyTest]
    public void The_interceptor_calls_a_comparer_written_for_the_type()
    {
        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _);

        var interceptors = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Interceptors.g.cs", StringComparison.Ordinal)).ToString();
        var comparers = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(EquivalenceEmitter.HintName, StringComparison.Ordinal)).ToString();
        Assert.Contains("VerifyEquivalent_", interceptors);
        Assert.Contains("(global::Sample.Invoice actual, global::Sample.Invoice expected, string? actualExpression = null, string? expectedExpression = null, string? file = null, int line = 0)", interceptors);
        Assert.Contains("global::VerificationGlue.VerifyFailure.Equivalent(global::VerificationGlue.Generated.Equivalence.Differences_Invoice_", interceptors);
        Assert.Contains("public static void CheckEquivalent_", interceptors);
        Assert.Contains("global::VerificationGlue.VerifyFailure.CheckEquivalent(global::VerificationGlue.Generated.Equivalence.Differences_Invoice_", interceptors);
        Assert.Contains("global::VerificationGlue.VerifyFailure.CheckEquivalent(global::VerificationGlue.VerifyFailure.EqualsDifferences(actual, expected)", interceptors);
        Assert.Contains("differences.Equal(path, \"City\", actual.City, expected.City);", comparers);
        Assert.Contains("Compare_Address_", comparers);
        Assert.Equal(
            Regex.Count(comparers, @"if \(differences\.Settled\(path, actual, expected(, ""\w+"")?\)\)"),
            Regex.Count(comparers, @"differences\.Leave\(\);"));
        Assert.Matches(@"public static void Compare_(InvoiceOptions_\w+)\(global::Sample\.Invoice actual, global::Sample\.Invoice expected, [^\n]*\n\s*\{\n\s*if \(differences\.Settled\(path, actual, expected, ""\1""\)\)", comparers);
        Assert.Matches(@"if \(differences\.Settled\(path, actual, expected, ""OrderLineListOptions_\w+""\)\)", comparers);
        Assert.Contains("Compare_AddressList_", comparers);
        Assert.Contains("(global::System.Collections.Generic.IReadOnlyList<global::Sample.Address> actual, ", comparers);
        Assert.Contains("differences.ItemCount(path, actual.Length, expected.Length);", comparers);
        Assert.Contains("(global::System.Collections.Generic.IReadOnlyDictionary<string, int> actual, ", comparers);
        Assert.Contains("if (actual.TryGetValue(entry.Key, out var actualValue))", comparers);
        Assert.Contains("(global::System.Collections.Generic.IReadOnlySet<string> actual, ", comparers);
        Assert.Contains("if (!actual.Contains(item))", comparers);
        Assert.Contains("(global::System.Collections.Generic.ISet<global::Sample.Point> actual, ", comparers);
        Assert.Contains(
            "(global::Sample.Invoice actual, global::Sample.Invoice expected, global::System.Func<global::VerificationGlue.EquivalenceOptions<global::Sample.Invoice>, global::VerificationGlue.EquivalenceOptions<global::Sample.Invoice>> options, string? actualExpression = null",
            interceptors);
        Assert.Contains("<T>(T actual, T expected, global::System.Func<global::VerificationGlue.EquivalenceOptions<T>, global::VerificationGlue.EquivalenceOptions<T>> options, ", interceptors);
        Assert.Contains("Differences_InvoiceOptions_", interceptors);
        Assert.Contains("differences.Same(actual[other], expected[index], Compare_Address_", comparers);
        Assert.Contains("differences.Same(actual[other], expected[index]))", comparers);
        Assert.DoesNotContain("Reflection", comparers);
        Assert.DoesNotContain("GetType", comparers);
    }

    private static ImmutableArray<Diagnostic> Analyze(params string[] statements) =>
        GeneratorHarness.Analyze($$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using VerificationGlue;
            using static VerificationGlue.VerifySyntax;

            public sealed record Customer(string Name);
            public sealed record Invoice(int Id, Customer? Customer);
            public sealed record Stock(Dictionary<string, int> Levels, HashSet<string> Tags);
            public sealed class OrderLine
            {
                public int Id { get; set; }
                public string Sku { get; set; } = "";
                internal int Hidden { get; set; }
            }

            public sealed class Order
            {
                public Customer? Customer { get; set; }
                public List<OrderLine> Lines { get; set; } = [];
                public List<string> Tags { get; set; } = [];
            }

            public sealed class Batch
            {
                public int[] Counts { get; set; } = [];
                public IReadOnlyList<string> Names { get; set; } = [];
                internal int Hidden { get; set; }
            }

            public sealed class Token
            {
                private readonly string _value;
                public Token(string value) => _value = value;
            }

            public struct Handle
            {
                private int _value;
            }

            public sealed class Opaque
            {
                private readonly int _value = 1;
                public override bool Equals(object? obj) => obj is Opaque other && other._value == _value;
                public override int GetHashCode() => _value;
            }

            public sealed record Session(int Id, Token Token, Token Backup, Handle Handle);

            static class Tests
            {
                static void M(Batch batch, Invoice invoice, Stock stock, Session session, Order order, Func<EquivalenceOptions<Invoice>, EquivalenceOptions<Invoice>> options)
                {
                    {{string.Join("\n            ", statements)}}
                }

                private sealed class Secret
                {
                    public int Value;
                }
            }
            """);

    [VerifyTest]
    public void A_DTO_compared_with_an_anonymous_object_lists_each_difference_by_its_path()
    {
        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: Dto() is not equivalent to new { Id = 8, Customer = \"Bo\", Lines = new[] { new { Sku = \"A-1\", Quantity = 2 }, new { Sku = \"B-2\", Quantity = 3 } } }",
                "  Id: expected 8, found 7",
                "  Customer: expected \"Bo\", found \"Ada\"",
                "  Lines[1].Quantity: expected 3, found 1",
                $"  at Tests/Equivalence.cs:{LineOf("CrossAnonymous()")}"),
            Fail("CrossAnonymous").Message);
        Run("CrossAnonymousPass");
        Run("CrossAnonymousList");
    }

    [VerifyTest]
    public void Nested_objects_dictionaries_and_sets_of_two_types_compare_in_pairs()
    {
        Assert.Equal(
            Lines(
                "  Totals.Net: expected 26, found 25",
                "  Stock[\"A-1\"]: expected 4, found 3",
                "  Tags: missing \"wrap\""),
            string.Join("\n", Fail("CrossNested").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void A_member_that_only_the_expected_value_has_is_a_difference_unless_Ignore_names_it()
    {
        Assert.Equal("  Email: expected \"ada@example.com\", found no member", string.Join("\n", Fail("CrossMissing").Message.Split('\n')[1..^1]));
        Run("CrossIgnoreMissing");
    }

    [VerifyTest]
    public void Values_of_two_types_where_one_converts_to_the_other_compare_as_that_type()
    {
        Assert.Equal("  Weight: expected 3, found 2.5", string.Join("\n", Fail("CrossConverted").Message.Split('\n')[1..^1]));
        Run("ConvertedNumbers");
        Assert.Equal(
            "  [0].City: expected \"Paris\", found \"London\"\n  [0].Street: expected \"Quai\", found \"High St\"",
            string.Join("\n", Fail("ConvertedList").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void A_null_value_a_struct_and_lists_of_two_item_types_compare_against_another_type()
    {
        Assert.Equal("  expected { Id = 7 }, found null", string.Join("\n", Fail("CrossNull").Message.Split('\n')[1..^1]));
        Assert.Equal("  X: expected 3, found 1", string.Join("\n", Fail("CrossStruct").Message.Split('\n')[1..^1]));
        Assert.Equal("  expected 3 items, found 2 items\n  [1].Quantity: expected 4, found 1", string.Join("\n", Fail("CrossRecords").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void Unordered_and_IgnoreEach_apply_to_a_list_of_another_item_type()
    {
        Assert.Equal(
            "  Lines: missing { Sku = C-3 }\n  Lines: extra LineDto { Sku = A-1, Quantity = 2, Price = 10 }",
            string.Join("\n", Fail("CrossUnordered").Message.Split('\n')[1..^1]));
        Run("CrossUnorderedPass");
        Run("CrossIgnoreEach");
    }

    [VerifyTest]
    public void A_tolerance_lets_a_number_differ_by_up_to_its_value()
    {
        Assert.Equal("  Weight: expected 2 within 0.25, found 2.5", string.Join("\n", Fail("ToleranceCross").Message.Split('\n')[1..^1]));
        Run("ToleranceCrossPass");
        Assert.Equal("  Totals.Tax: expected 5 within 0.001, found 5.004", string.Join("\n", Fail("ToleranceNested").Message.Split('\n')[1..^1]));

        var fromLocal = Assembly.Value.GetType("Sample.Cases")!.GetMethod("ToleranceFromLocal")!;
        fromLocal.Invoke(null, [0.01m]);
        var thrown = Assert.Throws<TargetInvocationException>(() => fromLocal.Invoke(null, [0.001m]));
        Assert.Equal("  Total: expected 30 within 0.001, found 30.004", string.Join("\n", thrown.InnerException!.Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void A_tolerance_lets_a_date_differ_by_up_to_a_TimeSpan()
    {
        Assert.Equal(
            "  PlacedAt: expected 11/17/2026 09:30:02 within 00:00:01, found 11/17/2026 09:30:00",
            string.Join("\n", Fail("ToleranceSameType").Message.Split('\n')[1..^1]));
        Assert.Equal("  ShippedAt: expected 11/17/2026 09:30:00 +00:00, found null", string.Join("\n", Fail("ToleranceDates").Message.Split('\n')[1..^1]));
        Assert.Equal(
            "  PlacedAt: expected 11/17/2026 09:30:03 within 00:00:01, found 11/17/2026 09:30:00",
            string.Join("\n", Fail("ToleranceDatesOutside").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void CheckEquivalent_and_VerifyEquivalent_compare_two_types_with_a_tolerance()
    {
        var scope = VerifyScope.Begin();
        Run("CheckCross");
        var failure = Assert.Throws<VerifyException>(scope.Dispose);
        Assert.Equal(
            Lines(
                "1 check failed",
                "",
                "CheckEquivalent failed: Dto() is not equivalent to new { Id = 8, Total = 31m }",
                "  Id: expected 8, found 7",
                "  Total: expected 31 within 0.5, found 30.004",
                $"  at Tests/Equivalence.cs:{LineOf("CheckCross()")}"),
            failure.Message);

        Assert.Equal(
            Lines(
                "VerifyEquivalent failed: Dto() is not equivalent to new { Id = 8, Total = 31m }",
                "  Id: expected 8, found 7",
                "  Total: expected 31 within 0.5, found 30.004",
                $"  at Tests/Equivalence.cs:{LineOf("VerifyCross()")}"),
            Fail("VerifyCross").Message);
        Assert.Equal("  Total: expected 31 within 0.5, found 30.004", string.Join("\n", Fail("VerifyToleranceSameType").Message.Split('\n')[1..^1]));
    }

    [VerifyTest]
    public void VG0010_reports_a_Tolerance_that_names_no_number_or_date_and_a_member_the_actual_type_lacks()
    {
        var diagnostics = Analyze(
            "VerifyEquivalent(invoice, invoice, o => o.Tolerance(x => x.Customer!.Name, \"a\").Tolerance(x => x, invoice));",
            "VerifyEquivalent(invoice, new { Id = 1, Weight = 2.0 }, o => o.Tolerance(x => x.Weight, 0.5).Tolerance(x => x.Id, 1));",
            "VerifyEquivalent(order, order, o => o.Tolerance(x => x.Lines.Count, 1));",
            "VerifyEquivalent(invoice, new { Extra = new { A = 1 } }, o => o.Ignore(x => x.Extra.A));");

        Assert.Equal(
            [
                "VG0010: The VerifyEquivalent option 'x => x.Customer!.Name' is not applied, because 'Customer.Name' has type string, and Tolerance needs a number, a TimeSpan, a DateTime or a DateTimeOffset",
                "VG0010: The VerifyEquivalent option 'x => x' is not applied, because Tolerance needs a member, and the lambda names the value itself",
                "VG0010: The VerifyEquivalent option 'x => x.Weight' is not applied, because the actual value has no member 'Weight'",
                "VG0010: The VerifyEquivalent option 'x => x.Lines.Count' is not applied, because the comparer compares the items of 'Lines', so it does not read 'Count'",
                "VG0010: The VerifyEquivalent option 'x => x.Extra.A' is not applied, because the actual value has no member 'Extra'",
            ],
            diagnostics.Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
    }

    [VerifyTest]
    public void The_comparer_of_two_types_casts_an_anonymous_type_to_an_example_of_it()
    {
        var result = GeneratorHarness.Generate(GeneratorHarness.Compilation((Path, Source)), new VerificationGlueGenerator(), out _);

        var interceptors = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(".Interceptors.g.cs", StringComparison.Ordinal)).ToString();
        var comparers = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith(EquivalenceEmitter.HintName, StringComparison.Ordinal)).ToString();
        Assert.Contains("<TActual, TExpected>(in TActual actual, in TExpected expected, string? actualExpression = null, string? expectedExpression = null, string? file = null, int line = 0)", interceptors);
        Assert.Contains("((global::Sample.OrderDto)(object)actual, expected)", interceptors);
        Assert.Contains("(in global::System.Collections.Generic.List<global::Sample.LineDto> actual, in global::Sample.LineView[] expected, ", interceptors);
        Assert.Contains("(in int actual, in long expected, string? actualExpression = null, string? expectedExpression = null, string? file = null, int line = 0)", interceptors);
        Assert.Contains("global::VerificationGlue.VerifyFailure.EqualsDifferences<long>(actual, expected)", interceptors);
        Assert.Contains("var expected = As(expectedValue, static () => new { Id = default(int), Customer = default(string), Lines = new[] { new { Sku = default(string), Quantity = default(int) } } });", comparers);
        Assert.Contains("private static T As<T>(object value, global::System.Func<T> example) => (T)value;", comparers);
        Assert.Matches(@"public static global::System\.Collections\.Generic\.List<T> Of_List_\w+<T>\(T _0\) => default;", comparers);
        Assert.Contains("differences.NoMember(path, \"Email\", expected.Email);", comparers);
        Assert.Contains("differences.Near(path, \"Total\", (decimal)actual.Total, (decimal)expected.Total, (decimal)differences.Tolerance<decimal>(0));", comparers);
        Assert.Contains("differences.Near(path, \"ShippedAt\", (global::System.DateTimeOffset?)actual.ShippedAt, (global::System.DateTimeOffset?)expected.ShippedAt, (global::System.TimeSpan)differences.Tolerance<global::System.TimeSpan>(1));", comparers);
        Assert.Contains("differences.Equal<double>(path, \"Weight\", actual.Weight, expected.Weight);", comparers);
        Assert.Contains("differences.SamePair(actual[other], expected[index], Compare_", comparers);
        Assert.Contains("var differences = global::VerificationGlue.EquivalenceDifferences.Of(options);", comparers);
        Assert.Matches(@"public static global::VerificationGlue\.EquivalenceDifferences Differences_\w+_Options<TOptions>\(global::Sample\.OrderDto actual, TOptions expected, ", comparers);
        Assert.DoesNotContain("Reflection", comparers);
        Assert.DoesNotContain("GetType", comparers);
    }

    private static void Run(string method) => Assembly.Value.GetType("Sample.Cases")!.GetMethod(method)!.Invoke(null, null);

    // VerificationGlue.Tests runs each test inside a VerifyScope. The body runs without the
    // execution context, so it starts with no scope.
    private static Task OutsideTheRunnersScope(Action body)
    {
        using (ExecutionContext.SuppressFlow())
        {
            return Task.Run(body);
        }
    }

    private static VerifyException Fail(string method)
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => Run(method));
        return Assert.IsType<VerifyException>(thrown.InnerException);
    }

    private static string Lines(params string[] lines) => string.Join("\n", lines);

    private static string FirstLines(string text, int count) => string.Join("\n", text.Split('\n').Take(count));

    private static int LineOf(string method) =>
        Array.FindIndex(Source.Split('\n'), line => line.Contains($" {method}", StringComparison.Ordinal)) + 1;
}
