using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using VerificationGlue.Data;
using VerificationGlue.Data.Specs.Shapes;

[assembly: GenerateAs<IPayment, Card>]
[assembly: DoNotGenerate<Cart>(nameof(Cart.Loaded))]

namespace VerificationGlue.Data.Specs.Shapes
{
    public enum Status { Open, Paid, Shipped, Done = Shipped }

    [Flags]
    public enum Access { None = 0, Read = 1, Write = 2, Delete = 4 }

    public sealed class Cart(IReadOnlyList<Item> early)
    {
        public IReadOnlyList<Item> Early { get; } = early;
        public List<Item> Items { get; set; } = [];
        public int[] Numbers { get; set; } = [];
        public HashSet<int> Tags { get; set; } = [];
        public Dictionary<string, decimal> Prices { get; set; } = [];
        public List<Probe> Probes { get; set; } = [];
        public Dictionary<string, Probe> Lookup { get; set; } = [];
        public Status Status { get; set; }
        public Access Access { get; set; }
        public IShape Shape { get; set; } = null!;
        public Pet Pet { get; set; } = null!;
        public IPayment Payment { get; set; } = null!;

        [MinLength(7), MaxLength(9)]
        public List<int> SevenToNine { get; set; } = [];

        [Length(0, 0)]
        public List<int> None { get; set; } = [];

        public List<int> Loaded { get; set; } = [-1];

        [DoNotGenerate]
        public string Kept { get; set; } = "kept";
    }

    public sealed class Item
    {
        public string Sku { get; set; } = "";
        public Cart? Cart { get; set; }
    }

    public interface IBasket;

    public sealed class Basket : IBasket
    {
        public List<BasketLine> Lines { get; set; } = [];
    }

    public sealed class BasketLine
    {
        public string Sku { get; set; } = "";
        public IBasket? Basket { get; set; }
    }

    public abstract class Record
    {
        public long Id { get; set; }
    }

    public sealed class Invoice : Record
    {
        public List<InvoiceLine> Lines { get; set; } = [];
    }

    public sealed class InvoiceLine
    {
        public decimal Amount { get; set; }
        public Record? Owner { get; set; }
    }

    public sealed class Folder
    {
        public string Name { get; set; } = "";
        public Folder? Parent { get; set; }
        public List<Folder> Children { get; set; } = [];
        public required List<Folder> Pinned { get; init; }
    }

    public interface IShape;

    public sealed class Circle : IShape
    {
        public double Radius { get; set; }
    }

    public sealed class Square : IShape
    {
        public double Side { get; set; }
    }

    [JsonDerivedType(typeof(Dog))]
    [JsonDerivedType(typeof(Cat))]
    public abstract class Pet
    {
        public string Name { get; set; } = "";
    }

    public sealed class Dog : Pet;

    public sealed class Cat : Pet;

    public sealed class Bird : Pet;

    public interface IPayment;

    public sealed class Card : IPayment
    {
        public string Number { get; set; } = "";
    }

    public sealed class Cash : IPayment;
}

namespace VerificationGlue.Data.Specs
{
    /// <summary>The plans the generator writes for collections, enums, cycles, interfaces and the attributes that steer them, run on the JIT.</summary>
    public class ShapeSpecs
    {
        private const long Seed = 81723;

        [VerifyTest]
        public void Each_collection_gets_1_to_5_items_and_the_length_attributes_change_the_count()
        {
            using var scope = Generate.Scope(Seed);

            var carts = Generate.Many<Cart>(200);

            Assert.All(carts, cart => Assert.InRange(cart.Items.Count, 1, 5));
            Assert.All(carts, cart => Assert.InRange(cart.Early.Count, 1, 5));
            Assert.All(carts, cart => Assert.InRange(cart.Numbers.Length, 1, 5));
            Assert.All(carts, cart => Assert.InRange(cart.Prices.Count, 1, 5));
            Assert.All(carts, cart => Assert.InRange(cart.SevenToNine.Count, 7, 9));
            Assert.All(carts, cart => Assert.Empty(cart.None));
            Assert.Equal(5, carts.Select(cart => cart.Items.Count).Distinct().Count());
            Assert.All(carts.SelectMany(cart => cart.Items), item => Assert.NotEmpty(item.Sku));
        }

        [VerifyTest]
        public void A_set_and_a_dictionary_draw_again_for_an_item_they_already_hold()
        {
            using var scope = Generate.Scope(Seed);

            var carts = Generate.Many<Cart>(200);

            Assert.All(carts, cart => Assert.InRange(cart.Tags.Count, 1, 5));
            Assert.Equal(5, carts.Select(cart => cart.Tags.Count).Distinct().Count());
        }

        [VerifyTest]
        public void An_item_has_the_member_name_the_index_in_its_path_and_a_dictionary_value_is_under_its_pair()
        {
            using var scope = Generate.Scope(Seed);

            var cart = Generate.A<Cart>();

            var last = cart.Probes.Count - 1;
            var item = cart.Probes[last].Context;
            Assert.Equal($"Probes[{last}]", item.Path);
            Assert.Equal(GenerateMemberKind.Element, item.Member.Kind);
            Assert.Equal("Probes", item.Member.Name);
            Assert.Equal(typeof(Probe), item.Member.Type);
            Assert.Equal(typeof(Cart), item.Member.DeclaringType);
            Assert.Null(item.Instance);
            Assert.Same(cart, item.Parent!.Instance);

            var value = cart.Lookup.Values.First().Context;
            Assert.Equal("Lookup[0].Value", value.Path);
            Assert.Equal(typeof(KeyValuePair<string, Probe>), value.Member.DeclaringType);
            Assert.Equal(GenerateMemberKind.Element, value.Parent!.Member.Kind);
        }

        [VerifyTest]
        public void An_enum_gets_each_declared_value_and_a_Flags_enum_also_gets_combinations()
        {
            using var scope = Generate.Scope(Seed);

            var carts = Generate.Many<Cart>(200);

            Assert.Equal([Status.Open, Status.Paid, Status.Shipped], carts.Select(cart => cart.Status).Distinct().Order());
            Assert.Contains(carts, cart => cart.Access is Access.Read);
            Assert.Contains(carts, cart => cart.Access is (Access.Read | Access.Write) or (Access.Read | Access.Delete) or (Access.Write | Access.Delete));
            Assert.All(carts, cart => Assert.Equal(cart.Access, cart.Access & (Access.Read | Access.Write | Access.Delete)));
        }

        [VerifyTest]
        public void A_member_whose_type_is_an_ancestor_points_back_to_it_once_the_ancestor_is_constructed()
        {
            using var scope = Generate.Scope(Seed);

            var carts = Generate.Many<Cart>(20);

            Assert.All(carts, cart => Assert.All(cart.Items, item => Assert.Same(cart, item.Cart)));
            Assert.All(carts, cart => Assert.All(cart.Early, item => Assert.Null(item.Cart)));
        }

        [VerifyTest]
        public void A_back_reference_declared_as_an_interface_points_at_the_ancestor_that_implements_it()
        {
            using var scope = Generate.Scope(Seed);

            var baskets = Generate.Many<Basket>(20);

            Assert.All(baskets, basket => Assert.All(basket.Lines, line => Assert.Same(basket, line.Basket)));
            Assert.All(baskets, basket => Assert.NotEmpty(basket.Lines));
        }

        [VerifyTest]
        public void A_back_reference_declared_as_an_abstract_class_points_at_the_ancestor_that_derives_from_it()
        {
            using var scope = Generate.Scope(Seed);

            var invoices = Generate.Many<Invoice>(20);

            Assert.All(invoices, invoice => Assert.All(invoice.Lines, line => Assert.Same(invoice, line.Owner)));
            Assert.All(invoices, invoice => Assert.NotEmpty(invoice.Lines));
        }

        [VerifyTest]
        public void A_value_made_with_no_ancestor_makes_one_and_the_cycle_stops_at_the_second_visit()
        {
            using var scope = Generate.Scope(Seed);

            var items = Generate.Many<Item>(100);

            Assert.InRange(items.Count(item => item.Cart is null), 1, 25);
            Assert.All(items.Where(item => item.Cart is not null), item => Assert.Empty(item.Cart!.Items));
            Assert.All(items.Where(item => item.Cart is not null), item => Assert.Empty(item.Cart!.Early));
        }

        [VerifyTest]
        public void A_cycle_of_the_same_type_is_made_one_level_down_and_stops_with_null_or_an_empty_collection()
        {
            using var scope = Generate.Scope(Seed);

            var folders = Generate.Many<Folder>(20);
            var below = folders.SelectMany(folder => folder.Children.Concat(folder.Pinned).Append(folder.Parent).OfType<Folder>()).ToList();

            Assert.Contains(folders, folder => folder.Parent is not null);
            Assert.All(folders, folder => Assert.NotEmpty(folder.Children));
            Assert.All(folders, folder => Assert.NotEmpty(folder.Pinned));
            Assert.All(below, folder => Assert.Null(folder.Parent));
            Assert.All(below, folder => Assert.Empty(folder.Children));
            Assert.All(below, folder => Assert.Empty(folder.Pinned));
            Assert.All(folders.Concat(below), folder => Assert.NotEmpty(folder.Name));
        }

        [VerifyTest]
        public void An_interface_picks_among_the_types_that_implement_it_and_JsonDerivedType_limits_an_abstract_class()
        {
            using var scope = Generate.Scope(Seed);

            var carts = Generate.Many<Cart>(100);

            Assert.Equal([typeof(Circle), typeof(Square)], carts.Select(cart => cart.Shape.GetType()).Distinct().OrderBy(type => type.Name));
            Assert.Equal([typeof(Cat), typeof(Dog)], carts.Select(cart => cart.Pet.GetType()).Distinct().OrderBy(type => type.Name));
            Assert.All(carts, cart => Assert.NotEmpty(cart.Pet.Name));
        }

        [VerifyTest]
        public void GenerateAs_pins_the_type_and_a_Generate_call_for_an_interface_uses_the_same_plan()
        {
            using var scope = Generate.Scope(Seed);

            Assert.All(Generate.Many<Cart>(20), cart => Assert.NotEmpty(Assert.IsType<Card>(cart.Payment).Number));
            Assert.IsType<Card>(Generate.A<IPayment>());
            Assert.Contains(Generate.Many<IShape>(20), shape => shape is Circle);
        }

        [VerifyTest]
        public void DoNotGenerate_on_a_member_or_the_assembly_leaves_the_member_as_the_type_set_it()
        {
            var cart = Generate.A<Cart>();

            Assert.Equal("kept", cart.Kept);
            Assert.Equal([-1], cart.Loaded);
        }

        [VerifyTest]
        public void A_call_for_a_collection_or_an_enum_makes_it_from_its_own_plan()
        {
            using var scope = Generate.Scope(Seed);

            var lists = Generate.Many<List<Item>>(50);
            var statuses = Generate.Many<Status>(50);

            Assert.All(lists, list => Assert.InRange(list.Count, 1, 5));
            Assert.Equal("[0]", Generate.A<List<Probe>>()[0].Context.Path);
            Assert.Equal(3, statuses.Distinct().Count());
        }

        [VerifyTest]
        public void A_seed_gives_the_same_collections_and_choices()
        {
            Assert.Equal(Describe(CartWithSeed(Seed)), Describe(CartWithSeed(Seed)));
            Assert.NotEqual(Describe(CartWithSeed(Seed)), Describe(CartWithSeed(Seed + 1)));
        }

        private static Cart CartWithSeed(long seed)
        {
            using var scope = Generate.Scope(seed);
            return Generate.A<Cart>();
        }

        private static string Describe(Cart cart) =>
            $"{string.Join(",", cart.Items.Select(item => item.Sku))}|{string.Join(",", cart.Numbers)}|{string.Join(",", cart.Tags)}|" +
            $"{string.Join(",", cart.Prices.Select(pair => $"{pair.Key}={pair.Value}"))}|{cart.Status}|{cart.Access}|{cart.Shape.GetType().Name}|{cart.Pet.GetType().Name}";
    }
}
