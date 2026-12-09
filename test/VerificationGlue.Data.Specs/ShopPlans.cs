using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;

namespace VerificationGlue.Data.Specs;

public sealed class Customer
{
    public required string FirstName { get; init; }
    public required string Email { get; init; }
}

public sealed class Order(Customer customer)
{
    public int Id { get; set; }
    public Customer Customer { get; } = customer;
    public List<OrderLine> Lines { get; set; } = [];
    public decimal Total { get; set; }
}

public sealed class OrderLine
{
    public string Sku { get; set; } = "";
    public Order? Order { get; set; }
}

/// <summary>Keeps the context its plan was given, so a spec can read it.</summary>
public sealed class Node(GenerateContext context, Node? inner)
{
    public GenerateContext Context { get; set; } = context;
    public Node? Inner { get; } = inner;
    public Node? Child { get; set; }
    public Node? Other { get; set; }
}

/// <summary>Its plan makes a new <see cref="Loop"/> for <see cref="Next"/> on every level.</summary>
public sealed class Loop
{
    public Loop? Next { get; set; }
}

/// <summary>Its plan overrides only <see cref="GeneratePlan{T}.Create"/>.</summary>
public sealed class Made
{
    public long Number { get; set; }
}

public sealed class Unplanned;

public sealed class Outer<T>
{
    public sealed class Inner<TInner>;
}

/// <summary>
/// The plans and member descriptions that the generator will write for these types, written by hand so the specs
/// prove the runtime before the generator exists.
/// </summary>
internal static class ShopPlans
{
    public static readonly GenerateMember CustomerFirstName = new("FirstName", typeof(string), GenerateMemberKind.Property, typeof(Customer), isRequired: true);
    public static readonly GenerateMember CustomerEmail = new("Email", typeof(string), GenerateMemberKind.Property, typeof(Customer), isRequired: true, attributes: () => [new EmailAddressAttribute()]);
    public static readonly GenerateMember OrderCustomer = new("customer", typeof(Customer), GenerateMemberKind.ConstructorParameter, typeof(Order));
    public static readonly GenerateMember OrderId = new("Id", typeof(int), GenerateMemberKind.Property, typeof(Order));
    public static readonly GenerateMember OrderLines = new("Lines", typeof(List<OrderLine>), GenerateMemberKind.Property, typeof(Order));
    public static readonly GenerateMember OrderTotal = new("Total", typeof(decimal), GenerateMemberKind.Property, typeof(Order));
    public static readonly GenerateMember OrderLineSku = new("Sku", typeof(string), GenerateMemberKind.Property, typeof(OrderLine));
    public static readonly GenerateMember OrderLineOrder = new("Order", typeof(Order), GenerateMemberKind.Property, typeof(OrderLine), isNullable: true);
    public static readonly GenerateMember NodeInner = new("inner", typeof(Node), GenerateMemberKind.ConstructorParameter, typeof(Node), isNullable: true);
    public static readonly GenerateMember NodeChild = new("Child", typeof(Node), GenerateMemberKind.Property, typeof(Node), isNullable: true);
    public static readonly GenerateMember NodeOther = new("Other", typeof(Node), GenerateMemberKind.Property, typeof(Node), isNullable: true);
    public static readonly GenerateMember LoopNext = new("Next", typeof(Loop), GenerateMemberKind.Property, typeof(Loop), isNullable: true);

    [ModuleInitializer]
    internal static void Register()
    {
        Plans<Customer>.Instance = CustomerPlan.Instance;
        Plans<Order>.Instance = OrderPlan.Instance;
        Plans<OrderLine>.Instance = new OrderLinePlan();
        Plans<Node>.Instance = new NodePlan();
        Plans<Loop>.Instance = new LoopPlan();
        Plans<Made>.Instance = new MadePlan();
    }

    private sealed class CustomerPlan : GeneratePlan<Customer>
    {
        public static readonly CustomerPlan Instance = new();

        public override Customer Create(GenerateContext context) => new()
        {
            FirstName = context.ForMember(CustomerFirstName).Source.String(3, 8, CharSet.Letters),
            Email = $"{context.ForMember(CustomerEmail).Source.String(3, 8, CharSet.Lowercase)}@example.com",
        };
    }

    private sealed class OrderPlan : GeneratePlan<Order>
    {
        public static readonly OrderPlan Instance = new();

        public override Order Create(GenerateContext context)
        {
            var order = new Order(context.Value(OrderCustomer, CustomerPlan.Instance));
            Populate(order, context);
            return order;
        }

        public override void Populate(Order instance, GenerateContext context)
        {
            instance.Id = context.ForMember(OrderId, instance).Source.Int(1, 10_000);
            var lines = context.ForMember(OrderLines, instance);
            instance.Lines = [.. Enumerable.Range(0, lines.Source.Count(1, 3)).Select(_ => lines.A<OrderLine>())];
            instance.Total = context.ForMember(OrderTotal, instance).Source.Decimal(0m, 1000m, 2);
        }
    }

    private sealed class OrderLinePlan : GeneratePlan<OrderLine>
    {
        public override OrderLine Create(GenerateContext context)
        {
            var line = new OrderLine();
            line.Sku = context.ForMember(OrderLineSku, line).Source.String(6, 6, CharSet.Digits);
            line.Order = Holder<Order>(context.ForMember(OrderLineOrder, line));
            return line;
        }

        private static T? Holder<T>(GenerateContext context) where T : class
        {
            for (var above = context.Parent; above is not null; above = above.Parent)
            {
                if (above.Instance is T holder)
                {
                    return holder;
                }
            }

            return null;
        }
    }

    private sealed class NodePlan : GeneratePlan<Node>
    {
        public override Node Create(GenerateContext context)
        {
            var inner = context.Depth == 0 ? context.Value(NodeInner, this) : null;
            var node = new Node(context, inner);
            if (context.Depth == 0)
            {
                Populate(node, context);
            }
            else if (context.Depth == 1 && context.Member == NodeChild)
            {
                node.Child = context.Value(NodeChild, this, node);
            }

            return node;
        }

        public override void Populate(Node instance, GenerateContext context)
        {
            instance.Context = context;
            instance.Child = context.Value(NodeChild, this, instance);
            instance.Other = context.ForMember(NodeOther, instance).A<Node>();
        }
    }

    private sealed class LoopPlan : GeneratePlan<Loop>
    {
        public override Loop Create(GenerateContext context)
        {
            var loop = new Loop();
            loop.Next = context.Value(LoopNext, this, loop);
            return loop;
        }
    }

    private sealed class MadePlan : GeneratePlan<Made>
    {
        public override Made Create(GenerateContext context) => new() { Number = context.Source.Long(long.MinValue, long.MaxValue) };
    }
}
