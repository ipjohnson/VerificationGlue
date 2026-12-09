using System.Runtime.CompilerServices;

namespace DataEngine;

/// <summary>The fluent overrides of the design. The runtime never calls a selector. It reads the path from the selector's text.</summary>
public sealed class Overrides<T>
{
    internal Dictionary<string, Func<ChoiceSource, object?>> Values { get; } = new(StringComparer.Ordinal);

    public Member<T, TValue> Where<TValue>(Func<T, TValue> member, [CallerArgumentExpression(nameof(member))] string text = "") =>
        new(this, MemberPath.FromSelector(text));
}

public sealed class Member<T, TValue>(Overrides<T> owner, string path)
{
    public string Path => path;

    public Overrides<T> Is(TValue value)
    {
        owner.Values[path] = _ => value;
        return owner;
    }

    public Overrides<T> Uses(Func<ChoiceSource, TValue> make)
    {
        owner.Values[path] = source => make(source);
        return owner;
    }
}

public static class MemberPath
{
    /// <summary>Turns <c>t => t.Customer.Email</c> into <c>Customer.Email</c>, and <c>t => t.Lines[0].Price</c> into <c>Lines[0].Price</c>.</summary>
    public static string FromSelector(string text)
    {
        var arrow = text.IndexOf("=>", StringComparison.Ordinal);
        if (arrow < 0)
        {
            throw new ArgumentException($"The selector {text} is not a lambda.", nameof(text));
        }

        var parameter = text[..arrow].Trim().Trim('(', ')').Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
        var body = string.Concat(text[(arrow + 2)..].Where(c => !char.IsWhiteSpace(c)));
        if (parameter.Length == 0 || !body.StartsWith(parameter + ".", StringComparison.Ordinal))
        {
            throw new ArgumentException($"The selector {text} does not start at its parameter.", nameof(text));
        }

        var path = body[(parameter.Length + 1)..];
        var inIndex = false;
        foreach (var c in path)
        {
            var allowed = inIndex ? char.IsAsciiDigit(c) || c == ']' : char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '[';
            if (!allowed)
            {
                throw new ArgumentException($"The selector {text} is not a member path.", nameof(text));
            }

            inIndex = c == '[' || (inIndex && c != ']');
        }

        return path;
    }
}

public sealed class Customer
{
    public required string FirstName { get; init; }

    public required string Email { get; init; }
}

public sealed class OrderLine
{
    public string Sku { get; set; } = "";

    public decimal Price { get; set; }
}

/// <summary><see cref="Total"/> is set only through the constructor, so an override must reach the plan before construction.</summary>
public sealed class Order(Customer customer, decimal total)
{
    public Customer Customer { get; } = customer;

    public decimal Total { get; } = total;

    public List<OrderLine> Lines { get; set; } = [];
}

/// <summary>The static generic slot of the design, filled by a module initializer.</summary>
public static class Plans<T>
{
    internal static Func<ChoiceSource, Overrides<T>, T>? Instance;
}

public static class Generate
{
    public static T A<T>(ChoiceSource source, Action<Overrides<T>>? overrides = null)
    {
        var values = new Overrides<T>();
        overrides?.Invoke(values);
        return (Plans<T>.Instance ?? throw new InvalidOperationException($"No plan for {typeof(T)}."))(source, values);
    }
}

/// <summary>A hand-written plan in the shape the generator would write: direct calls, and each override looked up by path.</summary>
internal static class OrderPlan
{
    private static readonly string[] Names = ["Ava", "Liam", "Noah", "Mia"];

    [ModuleInitializer]
    internal static void Register() => Plans<Order>.Instance = Create;

    private static Order Create(ChoiceSource source, Overrides<Order> overrides)
    {
        TValue Value<TValue>(string path, Func<TValue> make) =>
            overrides.Values.TryGetValue(path, out var value) ? (TValue)value(source)! : make();

        var firstName = Value("Customer.FirstName", () => Names[source.Int(0, Names.Length - 1)]);
        var customer = new Customer
        {
            FirstName = firstName,
            Email = Value("Customer.Email", () => firstName.ToLowerInvariant() + "@example.com"),
        };
        var total = Value("Total", () => source.Int(0, 50_000) / 100m);
        var order = new Order(customer, total);
        var count = source.Int(1, 3);
        for (var i = 0; i < count; i++)
        {
            var prefix = $"Lines[{i}].";
            order.Lines.Add(new OrderLine
            {
                Sku = Value(prefix + "Sku", () => "OL-" + source.Int(10_000, 99_999)),
                Price = Value(prefix + "Price", () => source.Int(1, 10_000) / 100m),
            });
        }

        return order;
    }
}
