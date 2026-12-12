using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;

namespace VerificationGlue.Data.Specs;

public class GenerateSpecs
{
    private const long Seed = 81723;

    [VerifyTest]
    public void A_returns_a_value_its_plan_made_and_filled()
    {
        using var scope = Generate.Scope(Seed);

        var order = Generate.A<Order>();

        Assert.InRange(order.Id, 1, 10_000);
        Assert.InRange(order.Customer.FirstName.Length, 3, 8);
        Assert.EndsWith("@example.com", order.Customer.Email, StringComparison.Ordinal);
        Assert.InRange(order.Lines.Count, 1, 3);
        Assert.All(order.Lines, line => Assert.Same(order, line.Order));
        Assert.All(order.Lines, line => Assert.Equal(6, line.Sku.Length));
    }

    [VerifyTest]
    public void A_seed_gives_the_same_values()
    {
        Assert.Equal(Describe(OrderWithSeed(Seed)), Describe(OrderWithSeed(Seed)));
        Assert.NotEqual(Describe(OrderWithSeed(Seed)), Describe(OrderWithSeed(Seed + 1)));
    }

    [VerifyTest]
    public void A_value_of_another_type_drawn_before_leaves_a_value_as_it_was()
    {
        var alone = OrderWithSeed(Seed);

        string afterCustomer;
        using (Generate.Scope(Seed))
        {
            Generate.A<Customer>();
            afterCustomer = Describe(Generate.A<Order>());
        }

        Assert.Equal(Describe(alone), afterCustomer);
    }

    [VerifyTest]
    public void Each_value_draws_from_the_stream_keyed_by_its_type_and_index()
    {
        using var scope = Generate.Scope(Seed);

        var made = Generate.Many<Made>(2);

        Assert.Equal(
            [Expected("VerificationGlue.Data.Specs.Made", 0), Expected("VerificationGlue.Data.Specs.Made", 1)],
            made.Select(value => value.Number).ToArray());

        // The first draw of a value says whether swarm testing turns features off, and a 3 draws the set of them.
        static long Expected(string key, int index)
        {
            var source = new GenerateSource(GenerateSeed.ForValue(Seed, key, index));
            if (source.Int(0, 3) == 3)
            {
                source.Int(1, 31);
            }

            return source.Long(long.MinValue, long.MaxValue);
        }
    }

    [VerifyTest]
    public void Many_gives_the_values_that_as_many_calls_of_A_give()
    {
        List<Order> many;
        using (Generate.Scope(Seed))
        {
            many = Generate.Many<Order>(3);
        }

        List<Order> each;
        using (Generate.Scope(Seed))
        {
            each = [Generate.A<Order>(), Generate.A<Order>(), Generate.A<Order>()];
        }

        Assert.Equal(each.Select(Describe), many.Select(Describe));
        Assert.Equal(3, many.Select(Describe).Distinct().Count());
    }

    [VerifyTest]
    public void Many_of_none_is_empty_and_a_negative_count_throws()
    {
        Assert.Empty(Generate.Many<Order>(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Generate.Many<Order>(-1));
    }

    [VerifyTest]
    public void Populate_fills_the_settable_members_of_a_value_the_caller_made()
    {
        var customer = new Customer { FirstName = "Ava", Email = "ava@example.com" };

        var order = PopulatedWithSeed(customer, Seed);

        Assert.Same(customer, order.Customer);
        Assert.InRange(order.Id, 1, 10_000);
        Assert.InRange(order.Lines.Count, 1, 3);
        Assert.All(order.Lines, line => Assert.Same(order, line.Order));
        Assert.Equal(Describe(order), Describe(PopulatedWithSeed(customer, Seed)));
    }

    [VerifyTest]
    public void Populate_gives_its_plan_the_value_as_the_instance_being_filled()
    {
        var node = new Node(Generate.A<Node>().Context, inner: null);

        Generate.Populate(node);

        Assert.Same(node, node.Context.Instance);
        Assert.Null(node.Context.Parent);
        Assert.Equal(GenerateMemberKind.Root, node.Context.Member.Kind);
    }

    [VerifyTest]
    public void Populate_needs_a_value_and_a_plan_that_fills_one()
    {
        Assert.Throws<ArgumentNullException>(() => Generate.Populate<Order>(null!));

        var exception = Assert.Throws<NotSupportedException>(() => Generate.Populate(new Made()));

        Assert.Equal("The plan for VerificationGlue.Data.Specs.Made cannot fill a value it did not make. Override Populate in MadePlan.", exception.Message);
    }

    [VerifyTest]
    public void A_call_for_a_type_with_no_plan_names_the_type_the_call_and_the_attribute_that_asks_for_one()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => GenerateA<Unplanned>());

        Assert.StartsWith("Generate.A<VerificationGlue.Data.Specs.Unplanned>() at GenerateSpecs.cs:", exception.Message, StringComparison.Ordinal);
        Assert.Contains(" found no plan for VerificationGlue.Data.Specs.Unplanned. ", exception.Message, StringComparison.Ordinal);
        Assert.Contains("[assembly: GenerateType(typeof(VerificationGlue.Data.Specs.Unplanned))]", exception.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Many_and_Populate_for_a_type_with_no_plan_throw_the_same_way()
    {
        var many = Assert.Throws<InvalidOperationException>(() => GenerateMany<Unplanned>(0));
        var populate = Assert.Throws<InvalidOperationException>(() => GeneratePopulate(new Unplanned()));

        Assert.StartsWith("Generate.Many<VerificationGlue.Data.Specs.Unplanned>(0) at GenerateSpecs.cs:", many.Message, StringComparison.Ordinal);
        Assert.StartsWith("Generate.Populate<VerificationGlue.Data.Specs.Unplanned>() at GenerateSpecs.cs:", populate.Message, StringComparison.Ordinal);
        Assert.Contains("[assembly: GenerateType(typeof(VerificationGlue.Data.Specs.Unplanned))]", many.Message, StringComparison.Ordinal);
        Assert.Contains("[assembly: GenerateType(typeof(VerificationGlue.Data.Specs.Unplanned))]", populate.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_message_writes_the_type_as_CSharp_writes_it()
    {
        Assert.Contains("typeof(System.Collections.Generic.List<VerificationGlue.Data.Specs.Unplanned>)", NoPlan(() => GenerateA<List<Unplanned>>()), StringComparison.Ordinal);
        Assert.Contains("typeof(VerificationGlue.Data.Specs.Unplanned[])", NoPlan(() => GenerateA<Unplanned[]>()), StringComparison.Ordinal);
        Assert.Contains("typeof(System.Int32[,])", NoPlan(() => GenerateA<int[,]>()), StringComparison.Ordinal);
        Assert.Contains(
            "typeof(VerificationGlue.Data.Specs.Outer<System.Int32>.Inner<System.String>)",
            NoPlan(() => GenerateA<Outer<int>.Inner<string>>()),
            StringComparison.Ordinal);
        Assert.Contains(
            "typeof(System.Collections.Generic.Dictionary<System.String, System.Collections.Generic.List<System.Int32>>)",
            NoPlan(() => GenerateA<Dictionary<string, List<int>>>()),
            StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_call_with_no_file_leaves_the_place_out_of_the_message()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => GenerateA<Unplanned>(file: ""));

        Assert.StartsWith("Generate.A<VerificationGlue.Data.Specs.Unplanned>() found no plan", exception.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_plan_set_later_is_found_by_the_next_call()
    {
        Assert.Throws<InvalidOperationException>(() => Generate.A<LateType>());

        Plans<LateType>.Instance = new LatePlan();

        Assert.NotNull(Generate.A<LateType>());
        Assert.IsType<LatePlan>(Plans<LateType>.Instance);
    }

    [VerifyTest]
    public void The_attribute_that_asks_for_a_plan_keeps_its_type()
    {
        Assert.Equal(typeof(Order), new GenerateTypeAttribute(typeof(Order)).Type);
        Assert.Throws<ArgumentNullException>(() => new GenerateTypeAttribute(null!));
        Assert.Equal(AttributeTargets.Assembly, typeof(GenerateTypeAttribute).GetCustomAttributes(typeof(AttributeUsageAttribute), false).Cast<AttributeUsageAttribute>().Single().ValidOn);
    }

    [VerifyTest]
    public void A_member_makes_its_attributes_once_when_they_are_first_read()
    {
        var made = 0;
        var member = new GenerateMember("Email", typeof(string), GenerateMemberKind.Property, typeof(Customer), attributes: () =>
        {
            made++;
            return [new EmailAddressAttribute(), new RequiredAttribute()];
        });

        Assert.Equal(0, made);
        var first = member.Attributes;
        var second = member.Attributes;

        Assert.Equal(1, made);
        Assert.Same(first, second);
        Assert.Equal([typeof(EmailAddressAttribute), typeof(RequiredAttribute)], first.Select(attribute => attribute.GetType()));
        Assert.Empty(new GenerateMember("Id", typeof(int), GenerateMemberKind.Property).Attributes);
        Assert.IsType<EmailAddressAttribute>(Assert.Single(ShopPlans.CustomerEmail.Attributes));
    }

    [VerifyTest]
    public void A_member_keeps_what_it_was_given()
    {
        var member = new GenerateMember("Order", typeof(Order), GenerateMemberKind.Property, typeof(OrderLine), isNullable: true, isRequired: true);

        Assert.Equal("Order", member.Name);
        Assert.Equal(typeof(Order), member.Type);
        Assert.Equal(GenerateMemberKind.Property, member.Kind);
        Assert.Equal(typeof(OrderLine), member.DeclaringType);
        Assert.True(member.IsNullable);
        Assert.True(member.IsRequired);
        Assert.Throws<ArgumentNullException>(() => new GenerateMember(null!, typeof(int), GenerateMemberKind.Field));
        Assert.Throws<ArgumentNullException>(() => new GenerateMember("Id", null!, GenerateMemberKind.Field));
    }

    private static Order OrderWithSeed(long seed)
    {
        using var scope = Generate.Scope(seed);
        return Generate.A<Order>();
    }

    private static Order PopulatedWithSeed(Customer customer, long seed)
    {
        var order = new Order(customer);
        using var scope = Generate.Scope(seed);
        Generate.Populate(order);
        return order;
    }

    private static string Describe(Order order) =>
        $"{order.Customer.FirstName} {order.Customer.Email}|{order.Id}|{order.Total}|{string.Join(",", order.Lines.Select(line => line.Sku))}";

    private static string NoPlan(Action call) => Assert.Throws<InvalidOperationException>(call).Message;

    // A call in a generic method names no type, so the generator writes no plan for the types these pass.
    private static T GenerateA<T>([CallerFilePath] string file = "", [CallerLineNumber] int line = 0) => Generate.A<T>(file: file, line: line);

    private static List<T> GenerateMany<T>(int count, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) => Generate.Many<T>(count, file, line);

    private static void GeneratePopulate<T>(T instance, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : class => Generate.Populate(instance, file, line);

    public sealed class LateType;

    private sealed class LatePlan : GeneratePlan<LateType>
    {
        public override LateType Create(GenerateContext context) => new();
    }
}
