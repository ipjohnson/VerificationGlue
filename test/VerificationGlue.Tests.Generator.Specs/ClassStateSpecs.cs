using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The class state of docs/design/failure-record.md: a <c>partial</c> test class gets an explicit
/// <c>ITestClassState</c> implementation, and a class that is not <c>partial</c> gets a static method that reads
/// through <c>[UnsafeAccessor]</c>. The specs read the generated code and run it.
/// </summary>
public class ClassStateSpecs
{
    private const string Source = """
        using VerificationGlue.Data;
        using VerificationGlue.Tests;
        using static VerificationGlue.Tests.TrackSyntax;

        namespace Shop;

        public sealed class Cart { public int Items { get; set; } }

        public abstract class ShopBase<T>
        {
            private readonly int _base = 4;
            protected string Name = "base";
        }

        public partial class PartialTests(Cart cart) : ShopBase<int>
        {
            private static int s_count = 3;
            private readonly Cart _cart = new() { Items = 2 };
            private Hidden _hidden = new();
            private string? _missing;

            private int Auto { get; } = 5;

            public int Total => cart.Items;

            [VerifyTest]
            public void Runs() { }

            private sealed class Hidden { public int X = 1; }
        }

        public class PlainTests(Cart cart) : ShopBase<int>
        {
            private static int s_count = 3;
            private readonly Cart _cart = new() { Items = 2 };
            private Hidden _hidden = new();
            private string? _missing;

            private int Auto { get; } = 5;

            public int Total => cart.Items;

            [VerifyTest]
            public void Runs() { }

            private sealed class Hidden { public int X = 1; }
        }

        public partial class UncapturedTests(Cart cart)
        {
            private readonly Cart _kept = cart;

            [VerifyTest]
            public void Runs() { }
        }

        public class NoFieldTests
        {
            public int Total => 1;

            [VerifyTest]
            public void Runs() { }
        }

        public static class StaticTests
        {
            private static int s_runs = 1;

            [VerifyTest]
            public static void Runs() { }
        }

        public sealed class Receipt { public int Number { get; set; } }

        public sealed class Other
        {
            public static T Track<T>(T value) => value;
        }

        public sealed class Unseen { public int Number { get; set; } }

        public sealed class Coupon { public int Code { get; set; } }

        public sealed class Voucher { public int Code { get; set; } }

        public sealed class Parcel { public int Weight { get; set; } }

        public sealed class Crate { public int Slots { get; set; } }

        public sealed class Label { public string Text { get; set; } = ""; }

        public sealed class Missed { public int Number { get; set; } }

        public sealed class Ticket { public int Seats { get; set; } }

        public static class Lookalike
        {
            public static T A<T>() => default!;
        }

        public static class Helpers
        {
            public static T Some<T>() => Generate.A<T>();

            public static void Fill()
            {
                Generate.A<Parcel>();
                Generate.Many<Crate>(2);
                Generate.Populate(new Label());
                Generate.EachInvalid<Ticket>();
                Lookalike.A<Missed>();
            }
        }

        public class TrackTests
        {
            [VerifyTest]
            public void Runs()
            {
                Track(new Receipt());
                CaptureValue(new Coupon());
                TrackSyntax.DiffValue(new Voucher(), "before");
                Other.Track(new Unseen());
            }
        }
        """;

    /// <summary>Calls of each overload of CaptureValue and DiffValue, which a .NET 8 project compiles with C# 12.</summary>
    private const string KeyedCalls = """
        using VerificationGlue.Tests;
        using static VerificationGlue.Tests.TrackSyntax;

        namespace Shop;

        public sealed class Order { public int Total { get; set; } }

        public static class KeyedCalls
        {
            public static void Run(Order order)
            {
                CaptureValue(order);
                CaptureValue(order, "before");
                CaptureValue(order, 2);
                IReadOnlyList<ValueChange> unkeyed = DiffValue(order);
                IReadOnlyList<ValueChange> named = DiffValue(order, "before");
                IReadOnlyList<ValueChange> numbered = DiffValue(order, 2);
            }
        }
        """;

    private static readonly bool GenericAccessors = Type.GetType("System.Threading.Lock") is not null;

    private static readonly Lazy<Dictionary<string, string>> Sources = new(() => GeneratedSources(Source));

    private static readonly Lazy<Assembly> Built = new(() => Registrations.Assembly(Source));

    [VerifyTest]
    public void A_partial_class_reads_its_own_members_directly()
    {
        var text = Sources.Value["Shop.PartialTests.State.g.cs"];

        Assert.Contains("partial class PartialTests : global::VerificationGlue.Tests.ITestClassState", text);
        Assert.Contains("void global::VerificationGlue.Tests.ITestClassState.WriteState(global::VerificationGlue.Tests.TestClassState state)", text);
        Assert.Contains("""state.Field("_cart", this._cart);""", text);
        Assert.Contains("""state.Field("_hidden", this._hidden);""", text);
        Assert.Contains("""state.Field("Auto", this.Auto);""", text);
        Assert.Contains("""state.Field("Name", this.Name);""", text);
        Assert.Contains("""state.Field("cart", cart);""", text);
        Assert.Contains("""state.Shared("s_count", global::Shop.PartialTests.s_count);""", text);
        Assert.DoesNotContain("writeState:", Sources.Value["Shop.PartialTests.Tests.g.cs"]);
    }

    [VerifyTest]
    public void A_partial_class_reads_a_private_member_of_a_generic_base_through_an_accessor()
    {
        var text = Sources.Value["Shop.PartialTests.State.g.cs"];

        if (GenericAccessors)
        {
            Assert.Contains("""state.Field("_base", __VerificationGlueState.Read0<int>.Read(this));""", text);
            Assert.Contains("public static extern ref int Read(global::Shop.ShopBase<T> owner);", text);
        }
        else
        {
            Assert.Contains("""state.NotRead("_base");""", text);
        }
    }

    [VerifyTest]
    public void A_class_that_is_not_partial_reads_through_accessors_and_names_what_it_cannot_read()
    {
        var text = Sources.Value["Shop.PlainTests.State.g.cs"];

        Assert.Contains("internal static class ClassState_Shop_PlainTests", text);
        Assert.Contains("""[global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.Field, Name = "_cart")]""", text);
        Assert.Contains("""[global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.Method, Name = "get_Auto")]""", text);
        Assert.Contains("""[global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.StaticField, Name = "s_count")]""", text);
        Assert.Contains("""state.NotRead("cart");""", text);
        Assert.Contains("""state.NotRead("_hidden");""", text);
        var registration = Sources.Value["Shop.PlainTests.Tests.g.cs"];
        Assert.Contains("writesState: true", registration);
        Assert.Contains("global::VerificationGlue.Tests.Generated.ClassState_Shop_PlainTests.Write(instance, state)", registration);
    }

    [VerifyTest]
    public void A_parameter_that_no_member_body_names_is_not_state()
    {
        var text = Sources.Value["Shop.UncapturedTests.State.g.cs"];

        Assert.Contains("""state.Field("_kept", this._kept);""", text);
        Assert.DoesNotContain("\"cart\"", text);
    }

    [VerifyTest]
    public void A_class_with_no_fields_and_a_static_class_get_no_state()
    {
        Assert.False(Sources.Value.ContainsKey("Shop.NoFieldTests.State.g.cs"));
        Assert.False(Sources.Value.ContainsKey("Shop.StaticTests.State.g.cs"));
        Assert.DoesNotContain("writesState:", Sources.Value["Shop.NoFieldTests.Tests.g.cs"]);
        Assert.DoesNotContain("WriteState(", Sources.Value["Shop.NoFieldTests.Tests.g.cs"]);
    }

    [VerifyTest]
    public void The_generated_state_of_a_partial_class_writes_each_member()
    {
        var instance = New("Shop.PartialTests");
        var state = NewState();
        Built.Value.GetType("VerificationGlue.Tests.ITestClassState", throwOnError: true)!.GetMethod("WriteState")!.Invoke(instance, [state]);

        Assert.Equal(
            [.. GenericAccessors ? new[] { "_base" } : [], "Name", "_cart", "_hidden", "Auto", "cart", "s_count (shared)"],
            Shown(state));
        Assert.Equal(["_missing"], Defaults(state));
    }

    [VerifyTest]
    public void The_generated_state_of_a_class_that_is_not_partial_writes_each_member_it_can_read()
    {
        var instance = New("Shop.PlainTests");
        var state = NewState();
        Built.Value.GetType("VerificationGlue.Tests.Generated.ClassState_Shop_PlainTests", throwOnError: true)!.GetMethod("Write")!.Invoke(null, [instance, state]);

        // Name is protected, so code outside the class reads it through an accessor as it does _base.
        Assert.Equal([.. GenericAccessors ? new[] { "_base", "Name" } : [], "_cart", "Auto", "s_count (shared)"], Shown(state));
        Assert.Equal(["_missing"], Defaults(state));
        Assert.Equal([.. GenericAccessors ? Array.Empty<string>() : ["_base", "Name"], "_hidden", "cart"], (IEnumerable<string>)Member(state, "NotReadable"));
    }

    [VerifyTest]
    public void The_type_argument_of_a_Track_CaptureValue_or_DiffValue_call_gets_a_writer()
    {
        var text = Sources.Value["VerificationGlue.Tests.ValueWriters.g.cs"];

        Assert.Contains("AddGenerated<global::Shop.Receipt>", text);
        Assert.Contains("AddGenerated<global::Shop.Coupon>", text);
        Assert.Contains("AddGenerated<global::Shop.Voucher>", text);
        Assert.DoesNotContain("Shop.Unseen", text);
    }

    [VerifyTest]
    public void The_type_argument_of_a_Generate_A_Many_Populate_or_EachInvalid_call_gets_a_writer()
    {
        var text = Sources.Value["VerificationGlue.Tests.ValueWriters.g.cs"];

        Assert.Contains("AddGenerated<global::Shop.Parcel>", text);
        Assert.Contains("AddGenerated<global::Shop.Crate>", text);
        Assert.Contains("AddGenerated<global::Shop.Label>", text);
        Assert.Contains("AddGenerated<global::Shop.Ticket>", text);
        Assert.DoesNotContain("Shop.Missed", text);
    }

    [VerifyTest]
    [Row(LanguageVersion.CSharp12)]
    [Row(LanguageVersion.Latest)]
    public void A_string_or_int_key_binds_to_the_keyed_overload(LanguageVersion version)
    {
        // One compilation has one language version, so the runtime files compile on their own at the latest version.
        var runtime = GeneratorHarness.Compilation([]);
        var tree = CSharpSyntaxTree.ParseText(KeyedCalls, GeneratorHarness.ParseOptions.WithLanguageVersion(version), "/repo/Tests/KeyedCalls.cs");
        var compilation = CSharpCompilation.Create(
            "KeyedCalls",
            [tree, CSharpSyntaxTree.ParseText("global using System.Collections.Generic;", GeneratorHarness.ParseOptions.WithLanguageVersion(version))],
            [.. runtime.References, runtime.ToMetadataReference()],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).ToList();
        Assert.Empty(errors);

        var model = compilation.GetSemanticModel(tree);
        var calls = tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(call => ((IMethodSymbol)model.GetSymbolInfo(call).Symbol!).TypeArguments.Length)
            .ToList();
        Assert.Equal([1, 2, 2, 1, 2, 2], calls);
    }

    private static object New(string typeName)
    {
        var assembly = Built.Value;
        var cart = Activator.CreateInstance(assembly.GetType("Shop.Cart", throwOnError: true)!)!;
        return Activator.CreateInstance(assembly.GetType(typeName, throwOnError: true)!, [cart])!;
    }

    private static object NewState() =>
        Activator.CreateInstance(Built.Value.GetType("VerificationGlue.Tests.TestClassState", throwOnError: true)!, nonPublic: true)!;

    private static object Member(object state, string name) =>
        state.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(state)!;

    private static string[] Shown(object state) =>
        ((System.Collections.IEnumerable)Member(state, "Members")).Cast<object>()
            .Select(member => (string)member.GetType().GetProperty("Name")!.GetValue(member)! + ((bool)member.GetType().GetProperty("IsShared")!.GetValue(member)! ? " (shared)" : ""))
            .ToArray();

    private static string[] Defaults(object state) => ((IEnumerable<string>)Member(state, "Defaults")).ToArray();

    private static Dictionary<string, string> GeneratedSources(string source)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        var result = GeneratorHarness.Driver(new TestGenerator()).RunGenerators(compilation).GetRunResult();
        return result.Results.SelectMany(run => run.GeneratedSources).ToDictionary(generated => generated.HintName, generated => generated.SourceText.ToString());
    }
}
