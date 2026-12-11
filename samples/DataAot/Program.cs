using System.ComponentModel.DataAnnotations;
using VerificationGlue.Data;

[assembly: GenerateType(typeof(Invoice))]
[assembly: GenerateAs<IPayment, Card>]
[assembly: DoNotGenerate<Order>(nameof(Order.Loaded))]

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

Check(order.Customer.Name.Split(' ') is [{ Length: > 0 }, { Length: > 0 }], "a required init member of a type that the plan of Order reaches, a full name because Customer is a person");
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
Check(orders.All(each => each.Customer.Referrer?.Referrer is null) && orders.Any(each => each.Customer.Referrer is not null), "a member of the type that holds it is made one level down and stops at the second visit");

var customer = new Customer { Name = "Ava" };
var kept = new Order(customer, 3, new Probe(order.Origin.Context)) { Id = order.Id };
Generate.Populate(kept);
Check(ReferenceEquals(kept.Customer, customer) && kept.Number == 3 && kept.Id == order.Id && kept.Total != 0m, "Populate fills the settable members only");

var overridden = Generate.A<Order>(o => o
    .Where(t => t.Customer.Name).Is("Ada Lovelace")
    .Where(t => t.Number).Is(7)
    .Where(t => t.Lines[0].Sku).Is("AB-12345")
    .Where(t => t.Tags).Count(2));
Check(
    overridden.Customer.Name == "Ada Lovelace" && overridden.Number == 7 && overridden.Lines[0].Sku == "AB-12345" && overridden.Tags.Length == 2,
    "Where reads each path from its text, and the plan applies it to an init member, a constructor parameter, an item and a count");

Check(orders.All(each => each.Lines.Count is >= 1 and <= 5 && each.Lines.All(line => ReferenceEquals(line.Order, each))), "a list of 1 to 5 items whose back reference points at the order");
Check(orders.All(each => each.Tags.Length is >= 1 and <= 5 && each.Prices.Count is >= 1 and <= 5), "an array and a dictionary of 1 to 5 items");
Check(orders.Select(each => each.Status).Distinct().Count() == 3, "each declared value of an enum");
Check(orders.Any(each => each.Access is Access.Read) && orders.Any(each => each.Access is (Access.Read | Access.Write)), "a [Flags] enum and its combinations");
Check(orders.Select(each => each.Shape.GetType()).Distinct().Count() == 2, "an interface member from the types that implement it");
Check(orders.All(each => each.Payment is Card), "[assembly: GenerateAs] pins the type of an interface");
Check(orders.All(each => each.Loaded.Count == 0 && each.Kept == "kept"), "[DoNotGenerate] and [assembly: DoNotGenerate] leave a member alone");
Check(Generate.A<List<Line>>().Count is >= 1 and <= 5, "a plan for a list that a call names");
Check(orders.All(each => each.Total is >= 1m and <= 1000m && decimal.Round(each.Total, 2) == each.Total), "Total is money by its name");
Check(orders.All(each => each.Lines.All(line => line.Sku.Length == 8 && line.Sku[2] == '-')), "Sku is a stock keeping unit by its name");
Check(orders.All(each => each.Reference.Length == 9 && each.Reference[2] == '-'), "Reference is a reference by its name");
Check(orders.All(each => each.Note is null || each.Note.EndsWith('.')), "Note is lorem sentences by its name");
Check(orders.All(each => each.Number is >= 1 and <= 99_999), "number is a number from 1 to 99999 by its name");

List<Employee> employees;
List<Place> places;
using (Generate.Scope(81723))
{
    employees = Generate.Many<Employee>(200);
    places = Generate.Many<Place>(200);
}

var english = new EnglishData();
Check(
    employees.All(each => each.Name.Split(' ') is [var first, var last] &&
        (each.Email.StartsWith(Local(first), StringComparison.Ordinal) || each.Email.Contains(Local(last), StringComparison.Ordinal)) &&
        each.Email.Contains(".example.", StringComparison.Ordinal)),
    "Email is built from Name at a company domain, by the person shape");
Check(employees.All(each => each.TerminatedOn is null || each.TerminatedOn >= each.HiredOn), "TerminatedOn is at or after HiredOn, by the range shape");
Check(employees.Count(each => each.TerminatedOn is null) > 100, "a nullable end of a range is mostly null");
Check(
    places.All(each => Enumerable.Range(0, english.UsStates.Count).Any(i =>
        english.UsStates.Field(i, 1) == each.State &&
        string.CompareOrdinal(each.PostalCode[..3], english.UsStates.Field(i, 2)) >= 0 &&
        string.CompareOrdinal(each.PostalCode[..3], english.UsStates.Field(i, 3)) <= 0)),
    "the postal code of an address is one of its state's, by the address shape");

List<Receipt> receipts;
using (Generate.Scope(81723))
{
    receipts = Generate.Many<Receipt>(50);
}

Check(
    receipts.All(each => each.Code.StartsWith("R-", StringComparison.Ordinal) && each.Lines == each.Items.Count && each.Lines > 0),
    "a generator on a member makes its value, and a generator on a type changes the value that Default<T>() gives");

Check(Make<Invoice>().Number != 0, "[assembly: GenerateType] asks for the plan of a type a generic helper makes");
try
{
    Make<Unlisted>();
    failures.Add("a type that only a generic helper names has no plan: nothing was thrown");
}
catch (InvalidOperationException exception) when (exception.Message.Contains("[assembly: GenerateType(typeof(Unlisted))]", StringComparison.Ordinal))
{
}

List<Place> germanPlaces;
using (Generate.Scope(81723, culture: "de-DE"))
{
    germanPlaces = Generate.Many<Place>(100);
}

var german = Locales.For("de-DE");
Check(german.GetType().FullName == "VerificationGlue.Data.Locale.De.GermanData", "the registration puts the German pack of a referenced VerificationGlue.Data.Locale.De in Locales");
Check(
    germanPlaces.All(each =>
        each.PostalCode.Length == 5 &&
        each.Street[(each.Street.LastIndexOf(' ') + 1)..].All(char.IsAsciiDigit) &&
        Enumerable.Range(0, german.UsStates.Count).Any(i => german.UsStates.Field(i, 1) == each.State)),
    "a value made under de-DE reads the German pack: a street with the house number last, a German state and a five-digit postal code");

foreach (var failure in failures)
{
    Console.Error.WriteLine("DataAot failed: " + failure);
}

Console.WriteLine(failures.Count == 0 ? "DataAot passed." : $"DataAot: {failures.Count} checks failed.");
return failures.Count == 0 ? 0 : 1;

static T Make<T>() => Generate.A<T>();

static string Local(string name) => new(name.ToLowerInvariant().Where(char.IsAsciiLetterLower).ToArray());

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

    public List<Line> Lines { get; set; } = [];
    public int[] Tags { get; set; } = [];
    public Dictionary<string, decimal> Prices { get; set; } = [];
    public Status Status { get; set; }
    public Access Access { get; set; }
    public IShape Shape { get; set; } = null!;
    public IPayment Payment { get; set; } = null!;
    public List<int> Loaded { get; set; } = [];

    [DoNotGenerate]
    public string Kept { get; set; } = "kept";
}

public sealed class Employee
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public DateOnly HiredOn { get; set; }
    public DateOnly? TerminatedOn { get; set; }
}

public sealed class Place
{
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string PostalCode { get; set; } = "";
}

public sealed class Line
{
    public string Sku { get; set; } = "";
    public Order? Order { get; set; }
}

public enum Status { Open, Paid, Shipped }

[Flags]
public enum Access { None = 0, Read = 1, Write = 2 }

public interface IShape;

public sealed class Circle : IShape
{
    public double Radius { get; set; }
}

public sealed class Square : IShape
{
    public double Side { get; set; }
}

public interface IPayment;

public sealed class Card : IPayment
{
    public string Number { get; set; } = "";
}

public sealed class Cash : IPayment;

public struct Size
{
    public int Width { get; set; }
    public int Height;
}

public sealed class ReceiptCodeGenerator : IGenerator<string>
{
    public string Generate(GenerateContext context) => $"R-{context.Source.Int(100, 999)}";
}

public sealed class ReceiptGenerator : IGenerator<Receipt>
{
    public Receipt Generate(GenerateContext context)
    {
        var receipt = context.Default<Receipt>();
        receipt.Lines = receipt.Items.Count;
        return receipt;
    }
}

[GenerateWith<ReceiptGenerator>]
public sealed class Receipt
{
    [GenerateWith<ReceiptCodeGenerator>]
    public string Code { get; set; } = "";

    public List<int> Items { get; set; } = [];

    [DoNotGenerate]
    public int Lines { get; set; }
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
