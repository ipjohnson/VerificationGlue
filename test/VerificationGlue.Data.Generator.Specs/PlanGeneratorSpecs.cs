using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // GeneratorSnapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of the plans the generator writes, one input for each decision of "What the plan decides" in
/// docs/design/generated-data.md. Each spec also compiles the output against VerificationGlue.Data.
/// </summary>
public class PlanGeneratorSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void A_plan_passes_the_constructor_then_fills_init_required_and_settable_members_and_fields()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Customer
            {
                public required string Name { get; init; }
                public string? Email { get; set; }
            }

            public sealed class Order(Customer customer, int number)
            {
                public Customer Customer { get; } = customer;
                public int Number { get; } = number;
                public required Guid Id { get; init; }
                public string Reference { get; init; } = "";
                public required string? Coupon { get; set; }
                public decimal Total { get; set; }
                public DateTime? Shipped { get; set; }
                public string? Note { get; set; }
                public bool Paid;
                public int Internal { get; private set; }
                public readonly int Fixed;
                public static int Count { get; set; }
            }

            public static class Calls
            {
                public static Order Make() => Generate.A<Order>();
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_constructor_with_the_most_parameters_wins_and_a_tie_goes_to_more_parameters_that_are_not_plain_values()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Address
            {
                public string Street { get; set; } = "";
            }

            public sealed class Shipment
            {
                public Shipment() { }
                public Shipment(int weight, string carrier) { }
                public Shipment(Address from, Address to) { }
                public Shipment(Shipment copy) { }
                private Shipment(int a, int b, int c) { }
                public Shipment(int a, out int b) { b = a; }
            }

            public sealed class Copyable
            {
                public Copyable() { }
                public Copyable(Copyable other) => Value = other.Value;
                public int Value { get; set; }
            }

            public static class Calls
            {
                public static List<Shipment> Make() => Generate.Many<Shipment>(2);

                public static Copyable Copy() => Generate.A<Copyable>();
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_record_a_struct_and_an_inherited_member_get_plans()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public record Line(string Sku, int Quantity)
            {
                public decimal Price { get; init; }
            }

            public struct Point
            {
                public Point(int x) { X = x; }
                public int X { get; set; }
                public int Y;
            }

            public class Entity
            {
                public long Id { get; set; }
                public virtual string Label { get; set; } = "";
            }

            public sealed class Product : Entity
            {
                public string Name { get; set; } = "";
                public override string Label { get; set; } = "";
                public Point? Spot { get; set; }
                public Point Origin { get; init; }
                public char Grade { get; set; }
                public byte Small { get; set; }
                public sbyte Signed { get; set; }
                public short Short { get; set; }
                public ushort UShort { get; set; }
                public uint UInt { get; set; }
                public ulong ULong { get; set; }
                public float Single { get; set; }
                public double Double { get; set; }
                public DateTimeOffset At { get; set; }
                public TimeSpan Took { get; set; }
                public DateOnly Day { get; set; }
                public TimeOnly Time { get; set; }
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Line>();
                    Generate.A<Product>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void GenerateType_Populate_and_a_call_with_using_static_name_types_and_a_generic_helper_names_none()
    {
        var (harness, run) = Run("""
            [assembly: GenerateType(typeof(Shop.Invoice))]

            namespace Shop;

            using static VerificationGlue.Data.Generate;

            public sealed class Invoice
            {
                public int Number { get; set; }
            }

            public sealed class Basket
            {
                public int Items { get; set; }
            }

            public sealed class Wallet
            {
                public decimal Balance { get; set; }
            }

            public sealed class Unused
            {
                public int Value { get; set; }
            }

            public static class Calls
            {
                public static T Make<T>() => Generate.A<T>();

                public static void Fill(Basket basket)
                {
                    Generate.Populate(basket);
                    A<Wallet>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_type_with_a_plan_written_by_hand_keeps_it_and_a_member_of_that_type_asks_Plans()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Money
            {
                public decimal Amount { get; set; }
            }

            internal sealed class MoneyPlan : GeneratePlan<Money>
            {
                public override Money Create(GenerateContext context) => new() { Amount = 1m };
            }

            public sealed class Price
            {
                public Money Value { get; set; } = new();
                public Money? Discount { get; set; }
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Price>();
                    Generate.A<Money>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_member_whose_type_reaches_the_type_that_holds_it_stops_at_the_second_visit()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Category
            {
                public string Name { get; set; } = "";
                public Category? Parent { get; set; }
                public Category Root { get; set; } = null!;
                public Category? Main { get; init; }
                public Category Other { get; init; } = null!;
                public Tag? Tag { get; set; }
            }

            public sealed class Tag
            {
                public Category? Owner { get; set; }
            }

            public sealed class Employee(Employee? manager)
            {
                public Employee? Manager { get; } = manager;
            }

            public sealed record Node(Node? Parent, string Name);

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Category>();
                    Generate.A<Employee>();
                    Generate.A<Node>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_member_with_no_plain_draw_and_no_plan_is_left_alone_and_a_value_the_plan_cannot_make_leaves_the_type_without_a_plan()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public interface IShape;

            public abstract class Animal;

            public enum Color { Red, Blue }

            public sealed class Drawing
            {
                public Drawing(IShape? shape, Color color, System.Threading.CancellationToken token) { }
                public List<int> Points { get; set; } = [];
                public Animal? Pet { get; set; }
                public Uri? Link { get; set; }
                public Color Fill { get; set; }
                public object? Tag { get; set; }
                public int Width { get; set; }
            }

            public sealed class Locked
            {
                private Locked() { }
                public int Value { get; set; }
            }

            public sealed class Needs(IShape shape)
            {
                public IShape Shape { get; } = shape;
            }

            public sealed class Holder
            {
                public Needs? Needs { get; set; }
                public Locked Locked { get; set; } = null!;
                public Locked? Maybe { get; set; }
                public int Count { get; set; }
            }

            public sealed class Strict
            {
                public required Needs Needs { get; init; }
            }

            public sealed class Wraps(Strict? strict, Locked locked)
            {
                public Strict? Strict { get; } = strict;
                public Locked Locked { get; } = locked;
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Drawing>();
                    Generate.A<Holder>();
                    Generate.A<Strict>();
                    Generate.A<Wraps>();
                    Generate.A<Locked>();
                    Generate.A<IShape>();
                    Generate.A<Animal>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void Attributes_are_written_as_new_expressions_and_made_when_read()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public enum Level { Low, High }

            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class TagAttribute(string name, Level level, Type type, params int[] values) : Attribute
            {
                public double Weight { get; set; }
                public string? Note;
                public string Name { get; } = name;
                public Level Level { get; } = level;
                public Type Type { get; } = type;
                public int[] Values { get; } = values;
            }

            public sealed class Account
            {
                [Required, StringLength(20, MinimumLength = 3), Tag("user \"one\"", Level.High, typeof(List<>), 1, 2, Weight = 0.5, Note = null)]
                public string UserName { get; set; } = "";

                [Range(1, 100)]
                public int Age { get; set; }

                [Tag("plain", (Level)7, typeof(Dictionary<string, int[]>))]
                public long Number;
            }

            public sealed record Login([EmailAddress] string Email, [property: Required] string? Name);

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Account>();
                    Generate.A<Login>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void Keywords_and_names_that_flatten_alike_are_written_so_they_compile()
    {
        var (harness, run) = Run("""
            namespace Shop
            {
                public sealed class Outer<T>
                {
                    public sealed class Inner<TInner>
                    {
                        public T? First { get; set; }
                        public TInner? Second { get; set; }
                    }
                }

                public sealed class Keywords(int @class)
                {
                    public int Class { get; } = @class;
                    public string? @event { get; set; }
                    public int @int;
                }

                public sealed class A_B
                {
                    public int Value { get; set; }
                }

                public static class Calls
                {
                    public static void Make()
                    {
                        Generate.A<Outer<int>.Inner<string>>();
                        Generate.A<Keywords>();
                        Generate.A<A_B>();
                        Generate.A<A.B>();
                    }
                }
            }

            namespace Shop.A
            {
                public sealed class B
                {
                    public int Value { get; set; }
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void Arrays_lists_sets_and_dictionaries_get_1_to_5_items_and_the_length_attributes_change_the_count()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Line
            {
                public string Sku { get; set; } = "";
            }

            public sealed class Basket(IReadOnlyList<Line> lines)
            {
                public IReadOnlyList<Line> Lines { get; } = lines;
                public required string[] Codes { get; init; }
                public int[] Numbers { get; set; } = [];
                public List<int> Counts { get; set; } = [];
                public IEnumerable<Guid> Ids { get; set; } = [];
                public IList<string> Notes { get; set; } = [];
                public ICollection<long> Totals { get; set; } = [];
                public IReadOnlyCollection<char> Grades { get; set; } = [];
                public HashSet<int> Tags { get; set; } = [];
                public ISet<string> Labels { get; set; } = new HashSet<string>();
                public IReadOnlySet<short> Small { get; set; } = new HashSet<short>();
                public Dictionary<string, decimal> Prices { get; set; } = [];
                public IDictionary<int, Line> ByNumber { get; set; } = new Dictionary<int, Line>();
                public IReadOnlyDictionary<string, List<Line>?> Groups { get; set; } = new Dictionary<string, List<Line>?>();
                public List<List<int>> Grid { get; set; } = [];
                public List<string?> Maybe { get; set; } = [];
                public List<int>? Optional { get; set; }
                public int[,] Matrix { get; set; } = new int[0, 0];
                public List<Uri> Links { get; set; } = [];

                [MinLength(2)]
                public List<int> AtLeastTwo { get; set; } = [];

                [MaxLength(3)]
                public List<int> AtMostThree { get; set; } = [];

                [MinLength(7), MaxLength(9)]
                public int[] SevenToNine { get; set; } = [];

                [Length(0, 2)]
                public List<int> UpToTwo { get; set; } = [];

                [MinLength(10)]
                public List<int> AtLeastTen { get; set; } = [];
            }

            public static class Calls
            {
                public static Basket Make() => Generate.A<Basket>();
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_enum_gets_each_distinct_declared_value_and_a_Flags_enum_also_gets_combinations()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public enum Status { Open, Paid, Shipped, Done = Shipped, Lost = -1 }

            public enum Big : long { Least = long.MinValue, Most = long.MaxValue }

            public enum Huge : ulong { Zero, Top = ulong.MaxValue }

            public enum Empty { }

            [Flags]
            public enum Access : byte { None = 0, Read = 1, Write = 2, @class = 4 }

            public sealed class Ticket(Status status)
            {
                public Status Status { get; } = status;
                public Status? Previous { get; set; }
                public Big Big { get; set; }
                public Huge Huge { get; set; }
                public Empty Empty { get; set; }
                public Access Access { get; set; }
                public DayOfWeek Day { get; set; }
                public List<Status> History { get; set; } = [];
                public Dictionary<Status, int> Counts { get; set; } = [];
            }

            public static class Calls
            {
                public static Ticket Make() => Generate.A<Ticket>();
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_member_whose_type_is_an_ancestor_points_back_to_it_and_other_cycles_stop_with_null_or_an_empty_collection()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public interface IOrder;

            public sealed class Order : IOrder
            {
                public int Id { get; set; }
                public List<OrderLine> Lines { get; set; } = [];
                public Customer Customer { get; set; } = null!;
            }

            public sealed class OrderLine
            {
                public string Sku { get; set; } = "";
                public Order? Order { get; set; }
                public IOrder? Placed { get; set; }
            }

            public sealed class Customer(Order? first)
            {
                public Order? First { get; } = first;
                public required Order Latest { get; init; }
                public Order[] Orders { get; init; } = [];
            }

            public sealed class Category
            {
                public Category? Parent { get; set; }
                public List<Category> Children { get; set; } = [];
                public required Dictionary<string, Category> ByName { get; init; }
            }

            public struct Cell
            {
                public Grid? Grid { get; set; }
            }

            public sealed class Grid
            {
                public Cell Cell { get; set; }
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Order>();
                    Generate.A<Category>();
                    Generate.A<Grid>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_interface_or_abstract_member_picks_among_its_JsonDerivedType_types_or_the_types_that_implement_it()
    {
        var (harness, run) = Run("""
            using System.Text.Json.Serialization;

            namespace Shop;

            public interface IShape
            {
                double Area { get; }
            }

            public sealed class Circle : IShape
            {
                public double Radius { get; set; }
                public double Area => Radius * Radius * 3.14;
            }

            public sealed record Square(double Side) : IShape
            {
                public double Area => Side * Side;
            }

            public abstract class ShapeBase : IShape
            {
                public abstract double Area { get; }
            }

            public sealed class Triangle : ShapeBase
            {
                public double Base { get; set; }
                public override double Area => Base;
            }

            file sealed class Local : IShape
            {
                public double Area => 0;
            }

            public sealed class Generic<T> : IShape
            {
                public double Area => 0;
            }

            [JsonDerivedType(typeof(Dog), "dog")]
            [JsonDerivedType(typeof(Cat), "cat")]
            public abstract class Animal
            {
                public string Name { get; set; } = "";
            }

            public sealed class Dog : Animal;

            public sealed class Cat : Animal;

            public sealed class Bird : Animal;

            public interface INothing;

            public interface IMoney;

            public sealed class Money : IMoney;

            internal sealed class MoneyPlan : GeneratePlan<Money>
            {
                public override Money Create(GenerateContext context) => new();
            }

            public sealed class Drawing(IShape main)
            {
                public IShape Main { get; } = main;
                public List<IShape> Shapes { get; set; } = [];
                public Animal? Pet { get; set; }
                public ShapeBase? Base { get; set; }
                public INothing? Nothing { get; set; }
                public IMoney? Money { get; set; }
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Drawing>();
                    Generate.A<IShape>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_types_that_implement_an_interface_are_read_from_the_assembly_that_declares_it()
    {
        var library = CSharpCompilation.Create(
            "Library",
            [CSharpSyntaxTree.ParseText("""
                namespace Library;

                public interface IClock;

                public sealed class SystemClock : IClock
                {
                    public long Ticks { get; set; }
                }

                internal sealed class HiddenClock : IClock;
                """)],
            PlatformReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        Assert.True(library.Emit(image).Success);

        var (harness, _) = Run("""
            namespace Shop;

            public sealed class FakeClock : Library.IClock;

            public sealed class Timer
            {
                public Library.IClock Clock { get; set; } = null!;
            }

            public static class Calls
            {
                public static Timer Make() => Generate.A<Timer>();
            }
            """);
        harness.WithReference("Library", MetadataReference.CreateFromImage(image.ToArray()));

        var plans = Plans(harness.Run());

        Assert.Contains("0 => context.Create(Library_SystemClock_Plan.Instance),", plans, StringComparison.Ordinal);
        Assert.Contains("_ => context.Create(Shop_FakeClock_Plan.Instance),", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("HiddenClock", plans, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void GenerateAs_pins_the_type_that_makes_an_interface_an_abstract_class_or_a_class()
    {
        var (harness, run) = Run("""
            [assembly: GenerateAs<Shop.IShape, Shop.Circle>]
            [assembly: GenerateAs<Shop.Animal, Shop.Dog>]
            [assembly: GenerateAs<Shop.Animal, Shop.Cat>]
            [assembly: GenerateAs<Shop.Pet, Shop.Cat>]
            [assembly: GenerateAs<Shop.Square, Shop.Square>]

            namespace Shop;

            public interface IShape;

            public sealed class Circle : IShape
            {
                public double Radius { get; set; }
            }

            public sealed class Square : IShape;

            public abstract class Animal;

            public class Pet : Animal;

            public sealed class Dog : Pet;

            public sealed class Cat : Pet;

            public sealed class Home
            {
                public IShape Shape { get; set; } = null!;
                public Animal Animal { get; set; } = null!;
                public Pet Pet { get; set; } = null!;
                public Square Square { get; set; } = null!;
            }

            public static class Calls
            {
                public static Home Make() => Generate.A<Home>();
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void DoNotGenerate_leaves_a_member_alone_and_gives_a_value_the_plan_must_pass_its_default()
    {
        var (harness, run) = Run("""
            [assembly: DoNotGenerate<Shop.User>(nameof(Shop.User.Orders))]
            [assembly: DoNotGenerate<Shop.Entity>(nameof(Shop.Entity.Audit))]
            [assembly: DoNotGenerate<Shop.Account>("owner")]

            namespace Shop;

            public sealed class Order
            {
                public int Id { get; set; }
            }

            public sealed class Log
            {
                public string Text { get; set; } = "";
            }

            public class Entity
            {
                public Log Audit { get; set; } = new();
                public long Id { get; set; }
            }

            public sealed class User : Entity
            {
                public List<Order> Orders { get; set; } = [];
                public string Name { get; set; } = "";

                [DoNotGenerate]
                public string? Secret { get; set; }

                [DoNotGenerate]
                public required string Token { get; init; }

                [DoNotGenerate]
                public int Field;
            }

            public sealed record Account([DoNotGenerate] Log Log, [property: DoNotGenerate] Order Order, User Owner, int Number);

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<User>();
                    Generate.A<Account>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_call_for_a_collection_an_enum_or_a_plain_type_gets_a_plan_that_makes_the_value()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public enum Color { Red, Blue }

            public sealed class Order
            {
                public int Id { get; set; }
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<int>();
                    Generate.A<int?>();
                    Generate.A<string?>();
                    Generate.A<Color>();
                    Generate.Many<List<Order>>(2);
                    Generate.A<Dictionary<string, int[]>>();
                    Generate.A<object>();
                }
            }
            """);

        GeneratorSnapshot.Match<PlanGeneratorSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_edit_of_GenerateAs_or_DoNotGenerate_in_another_file_writes_the_plans_again()
    {
        var (harness, _) = Run("""
            [assembly: GenerateType(typeof(Shop.Home))]

            namespace Shop;

            public interface IShape;

            public sealed class Circle : IShape;

            public sealed class Square : IShape;

            public sealed class Home
            {
                public IShape Shape { get; set; } = null!;
                public int Rooms { get; set; }
            }
            """);
        Assert.Contains("_ => context.Create(Shop_Square_Plan.Instance),", Plans(harness.Run()), StringComparison.Ordinal);

        harness.WithSource("Pins.cs", "[assembly: VerificationGlue.Data.GenerateAs<Shop.IShape, Shop.Circle>]");
        var pinned = Plans(harness.Run());
        Assert.Contains("Create(GenerateContext context) => context.Create(Shop_Circle_Plan.Instance);", pinned, StringComparison.Ordinal);
        Assert.Contains("Member_Rooms", pinned, StringComparison.Ordinal);

        harness.WithSource("Pins.cs", "[assembly: VerificationGlue.Data.DoNotGenerate<Shop.Home>(\"Rooms\")]");
        Assert.DoesNotContain("Member_Rooms", Plans(harness.Run()), StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_compilation_with_no_call_gets_no_file()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed record Order(int Id, string Customer);

            public static class Calls
            {
                public static int A<T>() => 0;

                public static int Make() => A<Order>();
            }
            """);

        Assert.Null(run.Results.Single().Exception);
        Assert.Empty(run.Diagnostics);
        Assert.Empty(run.GeneratedTrees);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_edit_that_leaves_the_plans_as_they_were_does_not_write_the_file_again()
    {
        var (harness, _) = Run("""
            namespace Shop;

            public sealed class Order
            {
                public int Id { get; set; }
            }

            public static class Calls
            {
                public static Order Make() => Generate.A<Order>();
            }
            """);

        harness.WithSource("Other.cs", "namespace Shop; public static class Other { public static int Value => 2; }");
        harness.Run();

        Assert.Equal([IncrementalStepRunReason.Cached], harness.StepReasons(PlanGenerator.PlansStep));
        Assert.Equal([IncrementalStepRunReason.Cached], harness.StepReasons("SourceOutput"));
    }

    [VerifyTest]
    public void An_edit_of_a_planned_type_in_another_file_writes_its_plan_again()
    {
        var (harness, _) = Run("""
            namespace Shop;

            public static class Calls
            {
                public static Order Make() => Generate.A<Order>();
            }
            """);
        harness.WithSource("Order.cs", "namespace Shop; public sealed class Order { public int Id { get; set; } }");
        Assert.DoesNotContain("Member_Total", Plans(harness.Run()), StringComparison.Ordinal);

        harness.WithSource("Order.cs", "namespace Shop; public sealed class Order { public int Id { get; set; } public decimal Total { get; set; } }");

        Assert.Contains("Member_Total", Plans(harness.Run()), StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_first_parameter_of_an_InvalidData_test_gets_a_plan()
    {
        var (harness, run) = Run("""
            namespace VerificationGlue.Tests
            {
                [AttributeUsage(AttributeTargets.Method)]
                public sealed class InvalidDataAttribute : Attribute { }
            }

            namespace Shop
            {
                public sealed class Ticket { [Range(1, 9)] public int Seats { get; set; } }

                public sealed class Pass { [Required] public string? Holder { get; set; } }

                public sealed class Unused { [Range(1, 9)] public int Seats { get; set; } }

                public class TicketTests
                {
                    [VerificationGlue.Tests.InvalidData]
                    public void Rejects(InvalidCase<Ticket> invalid) { }

                    [VerificationGlue.Tests.InvalidData]
                    public void Refuses(Pass pass) { }

                    public void Ignores(Unused unused) { }
                }
            }
            """);

        var plans = Plans(run);
        Assert.Contains("GeneratePlan<global::Shop.Ticket>", plans, StringComparison.Ordinal);
        Assert.Contains("GeneratePlan<global::Shop.Pass>", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("Shop.Unused", plans, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    private static string Plans(GeneratorDriverRunResult run) =>
        run.Results.Single().GeneratedSources.Single().SourceText.ToString();

    private static (GeneratorDriverHarness Harness, GeneratorDriverRunResult Run) Run(string source)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", Usings + source)
            .WithSource("Other.cs", "namespace Shop; public static class Other { public static int Value => 1; }");
        return (harness, harness.Run());
    }
}
