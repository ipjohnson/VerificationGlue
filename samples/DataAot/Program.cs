using System.ComponentModel.DataAnnotations;
using VerificationGlue.Data;

[assembly: GenerateType(typeof(Invoice))]

Plans<Probe>.Instance = new ProbePlan();

var failures = new List<string>();

void Check(bool condition, string what)
{
    if (!condition)
    {
        failures.Add(what);
    }
}

Order order;
using (Generate.Scope(81723))
{
    order = Generate.A<Order>();
}

Check(order.Customer.Name.Length is >= 1 and <= 20, "a required init member of a type that the plan of Order reaches");
Check(order.Id != Guid.Empty, "a required member");
Check(order.Reference.Length > 0, "an init member");
Check(order.Note is null || order.Note.Length > 0, "a nullable member");
Check(order.Total != 0m, "a settable member");
Check(order.Size.Width != 0 || order.Size.Height != 0, "a struct with a settable member and a field");
Check(order.Origin.Context.Member is { Name: "origin", Kind: GenerateMemberKind.ConstructorParameter } && order.Origin.Context.Instance is null, "the descriptor of a constructor parameter");
Check(order.Contact.Context.Path == "Contact" && ReferenceEquals(order.Contact.Context.Instance, order), "the context of a settable member");
Check(
    order.Contact.Context.Member.Attributes is [EmailAddressAttribute, StringLengthAttribute { MaximumLength: 40 }],
    "the attributes of a member, made from their descriptor");

using (Generate.Scope(81723))
{
    Check(Describe(Generate.A<Order>()) == Describe(order), "the same seed gives the same order");
}

List<Order> orders;
using (Generate.Scope(81723))
{
    orders = Generate.Many<Order>(400);
}

Check(orders.All(each => each.Customer is not null && each.Contact is not null), "a member that is not nullable is never null");
Check(orders.Count(each => each.Note is null) is >= 20 and <= 70, "a nullable member is null about one time in ten");
Check(orders.All(each => each.Customer.Referrer is null), "a member whose type is being made above it stops at the second visit");

var customer = new Customer { Name = "Ava" };
var kept = new Order(customer, 3, new Probe(order.Origin.Context)) { Id = order.Id };
Generate.Populate(kept);
Check(ReferenceEquals(kept.Customer, customer) && kept.Number == 3 && kept.Id == order.Id && kept.Total != 0m, "Populate fills the settable members only");

Check(Make<Invoice>().Number != 0, "[assembly: GenerateType] asks for the plan of a type a generic helper makes");
try
{
    Make<Unlisted>();
    failures.Add("a type that only a generic helper names has no plan: nothing was thrown");
}
catch (InvalidOperationException exception) when (exception.Message.Contains("[assembly: GenerateType(typeof(Unlisted))]", StringComparison.Ordinal))
{
}

foreach (var failure in failures)
{
    Console.Error.WriteLine("DataAot failed: " + failure);
}

Console.WriteLine(failures.Count == 0 ? "DataAot passed." : $"DataAot: {failures.Count} checks failed.");
return failures.Count == 0 ? 0 : 1;

static T Make<T>() => Generate.A<T>();

static string Describe(Order order) =>
    $"{order.Customer.Name}|{order.Number}|{order.Id}|{order.Reference}|{order.Note}|{order.Total}|{order.Paid}|{order.Size.Width},{order.Size.Height}";

public sealed class Customer
{
    public required string Name { get; init; }
    public Customer? Referrer { get; set; }
}

public sealed class Order(Customer customer, int number, Probe origin)
{
    public Customer Customer { get; } = customer;
    public int Number { get; } = number;
    public Probe Origin { get; } = origin;
    public required Guid Id { get; init; }
    public string Reference { get; init; } = "";
    public string? Note { get; set; }
    public decimal Total { get; set; }
    public bool Paid;
    public Size Size { get; set; }

    [EmailAddress, StringLength(40)]
    public Probe Contact { get; set; } = null!;
}

public struct Size
{
    public int Width { get; set; }
    public int Height;
}

public sealed class Invoice
{
    public long Number { get; set; }
}

public sealed class Unlisted
{
    public int Value { get; set; }
}

/// <summary>Keeps the context its plan was given, so the sample can read the descriptor of the member it fills.</summary>
public sealed class Probe(GenerateContext context)
{
    public GenerateContext Context { get; } = context;
}

/// <summary>A type with a plan written in the compilation gets no generated plan.</summary>
internal sealed class ProbePlan : GeneratePlan<Probe>
{
    public override Probe Create(GenerateContext context) => new(context);
}
