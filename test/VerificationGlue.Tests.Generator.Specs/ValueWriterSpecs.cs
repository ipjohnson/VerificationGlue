using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The JSON writers of docs/design/failure-record.md: one generated writer for each type of a test's
/// parameters and its class's fields, and for the types of their members, with the rules for the writers.
/// </summary>
public class ValueWriterSpecs
{
    private const string Source = """
        using System.Text.Json;
        using VerificationGlue;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;

        [assembly: DoNotWrite<Shop.Account>(nameof(Shop.Account.History))]
        [assembly: Redact<Shop.Account>(nameof(Shop.Account.Pin))]

        namespace Shop;

        public interface IClock { DateTime Now { get; } }

        public sealed class Customer
        {
            public string Name { get; set; } = "";

            public Order? Last { get; set; }

            [Redact]
            public string Password { get; set; } = "";

            [DoNotWrite]
            public string Loaded => throw new InvalidOperationException("read");
        }

        public sealed class Line
        {
            public string Sku = "";
            public int Quantity;
        }

        public class Order
        {
            public int Id { get; set; }

            public Customer? Customer { get; set; }

            public List<Line> Lines { get; } = new();

            public decimal Discount { get; set; }

            public string? Note { get; set; }

            public int Broken => throw new InvalidOperationException("broken");

            public Money Total { get; set; }
        }

        public sealed class RushOrder : Order
        {
            public int Hours { get; set; }
        }

        public readonly record struct Money(decimal Amount, string Currency);

        [ValueWriter]
        public sealed class MoneyWriter : IValueWriter<Money>
        {
            public void Write(Utf8JsonWriter writer, Money value, ValueWriteContext context) =>
                writer.WriteStringValue(value.Amount + " " + value.Currency);
        }

        public sealed class Account
        {
            public string Owner { get; set; } = "";
            public string Pin { get; set; } = "";
            public List<int> History { get; } = new() { 1 };
        }

        public sealed class Node
        {
            public int Value { get; set; }
            public Node? Next { get; set; }
        }

        public sealed class Level1 { public Level2? Next { get; set; } }
        public sealed class Level2 { public Level3? Next { get; set; } }
        public sealed class Level3 { public Level4? Next { get; set; } }
        public sealed class Level4 { public Level5? Next { get; set; } }
        public sealed class Level5 { public Level6? Next { get; set; } }
        public sealed class Level6 { public Level7? Next { get; set; } }
        public sealed class Level7 { public Level8? Next { get; set; } }
        public sealed class Level8 { public Level9? Next { get; set; } }
        public sealed class Level9 { public int Value { get; set; } }

        public sealed class Unused { public int Value { get; set; } }

        public sealed class Codes : List<int> { }

        public sealed class Tags : IReadOnlyCollection<string>
        {
            private readonly List<string> _tags = new() { "new", "sale" };

            public int Count => _tags.Count;

            public IEnumerator<string> GetEnumerator() => _tags.GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public sealed class Shelf
        {
            public Codes Codes { get; } = new() { 1, 2 };

            public Tags Tags { get; } = new();

            public HashSet<int> Set { get; } = new() { 3 };

            public IReadOnlyCollection<string> Names { get; } = new HashSet<string> { "a" };

            public Task<int> Done { get; } = Task.FromResult(5);

            public Task<int> Zero { get; } = Task.FromResult(0);

            public ValueTask<string> Ready { get; } = new("x");

            public Task<int> Waiting { get; } = new TaskCompletionSource<int>().Task;
        }

        public partial class OrderTests
        {
            private RushOrder? _rush;
            private static Account? Shared;
            private Level1? _levels;
            private Shelf? _shelf;

            [VerifyTest]
            public void Ships(Order order, [Mock] IClock clock, Node node) { }

            public static Order NewOrder(int lines = 1, int noteLength = 0)
            {
                var order = new Order { Id = 7, Customer = new Customer { Name = "Ada", Password = "secret" }, Total = new Money(27m, "EUR") };
                for (var index = 0; index < lines; index++)
                {
                    order.Lines.Add(new Line { Sku = "A-" + (index + 1), Quantity = 2 });
                }

                order.Note = noteLength == 0 ? null : new string('x', noteLength);
                return order;
            }

            public static Order Cycle()
            {
                var order = NewOrder();
                order.Customer!.Last = order;
                return order;
            }

            public static Node Chain(int length)
            {
                var first = new Node { Value = 1 };
                var last = first;
                for (var value = 2; value <= length; value++)
                {
                    last.Next = new Node { Value = value };
                    last = last.Next;
                }

                return first;
            }

            public static Order Rush() => new RushOrder { Id = 8, Hours = 4 };

            public static Account NewAccount() => new() { Owner = "Bo", Pin = "1234" };

            public static Shelf NewShelf() => new();
        }
        """;

    private static readonly Lazy<System.Reflection.Assembly> Built = new(() =>
    {
        var assembly = Registrations.Assembly(Source);
        System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        return assembly;
    });

    [VerifyTest]
    public void A_nested_object_is_written_with_its_members_in_declaration_order()
    {
        Assert.Equal(
            """{"Id":7,"Customer":{"Name":"Ada","Password":"<redacted>"},"Lines":[{"Sku":"A-1","Quantity":2}],"Broken":{"$threw":"InvalidOperationException"},"Total":"27 EUR"}""",
            Json("NewOrder", 1, 0));
    }

    [VerifyTest]
    public void An_object_written_before_is_written_as_a_reference_to_its_path()
    {
        var json = ValueWriters.ToJson(Make("Cycle"), path: "order");

        Assert.Contains("""
            "Customer":{"Name":"Ada","Last":{"$ref":"order"},"Password":"<redacted>"}
            """, json);
    }

    [VerifyTest]
    public void An_object_past_the_depth_limit_is_cut_with_its_type()
    {
        Assert.Equal(
            """{"Value":1,"Next":{"Value":2,"Next":{"Value":3,"Next":{"$cut":"depth","$type":"Shop.Node"}}}}""",
            Json("Chain", 5));
        Assert.EndsWith(
            """{"Value":8,"Next":{"$cut":"depth","$type":"Shop.Node"}}}}}}}}}""",
            ValueWriters.ToJson(Make("Chain", 10), ValueWriteLimits.File));
    }

    [VerifyTest]
    public void A_collection_and_a_string_past_their_limits_say_how_much_was_cut()
    {
        var json = Json("NewOrder", 12, 205);

        Assert.Contains("""{"Sku":"A-10","Quantity":2},{"$cut":2}]""", json);
        Assert.Contains("\"Note\":\"" + new string('x', 200) + "... 5 more characters\"", json);
    }

    [VerifyTest]
    public void The_writer_of_the_run_time_type_comes_before_the_declared_type()
    {
        Assert.Equal("""{"Id":8,"Lines":[],"Broken":{"$threw":"InvalidOperationException"},"Hours":4}""", Json("Rush"));
    }

    [VerifyTest]
    public void A_collection_is_an_array_and_a_completed_task_has_its_result()
    {
        Assert.Equal(
            """{"Codes":[1,2],"Tags":["new","sale"],"Set":[3],"Names":["a"],"Done":{"Status":"RanToCompletion","Result":5},"Zero":{"Status":"RanToCompletion","Result":0},"Ready":{"Status":"RanToCompletion","Result":"x"},"Waiting":{"Status":"WaitingForActivation"}}""",
            Json("NewShelf"));
    }

    [VerifyTest]
    public void A_collection_of_the_users_own_gets_no_object_writer()
    {
        var text = Generated(Source);

        Assert.DoesNotContain("AddGenerated<global::Shop.Codes>", text);
        Assert.Contains("context.WriteItems(writer, ((global::System.Collections.Generic.IReadOnlyCollection<string>)value), ((global::System.Collections.Generic.IReadOnlyCollection<string>)value).Count);", text);
        Assert.Contains("context.WriteTask(writer, value);", text);
    }

    [VerifyTest]
    public void Assembly_attributes_leave_out_and_redact_members_of_a_type()
    {
        Assert.Equal("""{"Owner":"Bo","Pin":"<redacted>"}""", Json("NewAccount"));
    }

    [VerifyTest]
    public void Parameters_and_fields_get_writers_to_the_depth_limit_and_not_past_the_users_code()
    {
        var text = Generated(Source);

        var written = System.Text.RegularExpressions.Regex.Matches(text, @"AddGenerated<global::([\w.]+)>")
            .Select(match => match.Groups[1].Value)
            .ToArray();
        Assert.Equal(
            [
                "Shop.Account", "Shop.Customer", "Shop.Level1", "Shop.Level2", "Shop.Level3", "Shop.Level4", "Shop.Level5", "Shop.Level6",
                "Shop.Level7", "Shop.Level8", "Shop.Line", "Shop.Money", "Shop.Node", "Shop.Order", "Shop.RushOrder", "Shop.Shelf", "Shop.Tags",
            ],
            written);
        Assert.Contains("global::VerificationGlue.ValueWriters.Add<global::Shop.Money>(new global::Shop.MoneyWriter());", text);
        Assert.DoesNotContain("System.Reflection", text);
        Assert.DoesNotContain("typeof(", text);
        Assert.DoesNotContain("GetType()", text);
    }

    [VerifyTest]
    public void A_property_is_read_through_the_context_and_a_redacted_member_is_not_read()
    {
        var text = Generated(Source);

        Assert.Contains("""context.WriteMember(writer, "Name", value, static owner => owner.Name);""", text);
        Assert.Contains("""context.WriteMember(writer, "Sku", value.Sku);""", text);
        Assert.Contains("""context.WriteRedacted(writer, "Password");""", text);
        Assert.DoesNotContain("owner.Password", text);
        Assert.DoesNotContain("Loaded", text);
    }

    [VerifyTest]
    public void The_preprocessor_symbol_turns_the_writers_off()
    {
        Assert.DoesNotContain("AddGenerated<", Generated(Source, TestGenerator.NoValueWritersSymbol));
    }

    private static object Make(string factory, params object[] arguments)
    {
        var tests = Built.Value.GetType("Shop.OrderTests", throwOnError: true)!;
        var method = tests.GetMethod(factory)!;
        var all = method.GetParameters().Select((parameter, index) => index < arguments.Length ? arguments[index] : parameter.DefaultValue).ToArray();
        return method.Invoke(null, all)!;
    }

    private static string Json(string factory, params object[] arguments) => ValueWriters.ToJson(Make(factory, arguments));

    private static string Generated(string source, params string[] symbols)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        var options = GeneratorHarness.ParseOptions.WithPreprocessorSymbols(symbols);
        compilation = compilation.RemoveAllSyntaxTrees().AddSyntaxTrees(
            compilation.SyntaxTrees.Select(tree => CSharpSyntaxTree.ParseText(tree.GetText(), options, tree.FilePath)));
        var result = GeneratorHarness.Driver(rewrite: false, new TestGenerator()).RunGenerators(compilation).GetRunResult();
        return string.Join("\n", result.Results.SelectMany(run => run.GeneratedSources)
            .Where(generated => generated.HintName == "VerificationGlue.Tests.ValueWriters.g.cs")
            .Select(generated => generated.SourceText.ToString()));
    }
}
