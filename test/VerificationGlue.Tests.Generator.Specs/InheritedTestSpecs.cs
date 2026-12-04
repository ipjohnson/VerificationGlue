using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A <c>[VerifyTest]</c> method of a base class runs once for each concrete class that inherits it, on an instance
/// of that class. The test ID and the test's class name the concrete class, and the class attributes come from the
/// concrete class out to its bases.
/// </summary>
public class InheritedTestSpecs
{
    private const string Contract = """
        using VerificationGlue.Tests;
        using static VerificationGlue.VerifySyntax;

        namespace Shop;

        public abstract partial class OrderStoreContract
        {
            protected abstract string Store { get; }

            [VerifyTest]
            public void Saves_an_order() => Verify(Store == "memory");

            [VerifyTest]
            [Row(2)]
            public void Totals(int quantity) => Verify(quantity == 2);
        }

        public partial class MemoryOrderStoreTests : OrderStoreContract
        {
            protected override string Store => "memory";
        }

        public partial class SqlOrderStoreTests : OrderStoreContract
        {
            protected override string Store => "sql";
        }
        """;

    [VerifyTest]
    public void Two_classes_derived_from_one_abstract_base_each_register_its_tests_under_their_own_ids()
    {
        Assert.Equal(
            [
                ("Shop.MemoryOrderStoreTests.Saves_an_order()", "Saves_an_order"),
                ("Shop.MemoryOrderStoreTests.Totals(System.Int32)#row(System.Int32:2)", "Totals(quantity: 2)"),
                ("Shop.SqlOrderStoreTests.Saves_an_order()", "Saves_an_order"),
                ("Shop.SqlOrderStoreTests.Totals(System.Int32)#row(System.Int32:2)", "Totals(quantity: 2)"),
            ],
            Registrations.Names(Contract).Order());
    }

    [VerifyTest]
    public async Task Each_inherited_test_runs_on_an_instance_of_its_own_class()
    {
        var tests = Registrations.Load(Contract, rewrite: false, new TestGenerator());

        Assert.Empty(await tests["Shop.MemoryOrderStoreTests.Saves_an_order()"]());
        Assert.Equal("VerifyException", Assert.Single(await tests["Shop.SqlOrderStoreTests.Saves_an_order()"]()).GetType().Name);
        Assert.Empty(await tests["Shop.SqlOrderStoreTests.Totals(System.Int32)#row(System.Int32:2)"]());
    }

    [VerifyTest]
    public void The_test_class_is_the_derived_class()
    {
        var assembly = Registrations.Assembly(Contract);
        var descriptors = Descriptors(assembly);

        Assert.Equal(
            ["Shop.MemoryOrderStoreTests", "Shop.MemoryOrderStoreTests", "Shop.SqlOrderStoreTests", "Shop.SqlOrderStoreTests"],
            descriptors.Select(descriptor => ((Type)Property(descriptor, "TestClass")).FullName).Order());
        Assert.All(descriptors, descriptor => Assert.Equal("/repo/Tests/OrderTests.cs", Property(descriptor, "FilePath")));
    }

    [VerifyTest]
    public void The_attributes_of_the_derived_class_apply_to_its_inherited_tests_and_win_over_the_base()
    {
        const string Source = """
            using VerificationGlue.Tests;

            namespace Shop;

            [Trait("suite", "contract")]
            [Retry(1)]
            [TimeLimit(5000)]
            public abstract class OrderStoreContract
            {
                [VerifyTest]
                public void Saves_an_order() { }
            }

            [Trait("store", "memory")]
            [Retry(3)]
            public sealed class MemoryOrderStoreTests : OrderStoreContract;

            [TimeLimit(2000)]
            public sealed class SqlOrderStoreTests : OrderStoreContract;
            """;

        const string Memory = "Shop.MemoryOrderStoreTests.Saves_an_order()";
        const string Sql = "Shop.SqlOrderStoreTests.Saves_an_order()";
        Assert.Equal([(Memory, "suite=contract, store=memory"), (Sql, "suite=contract")], Registrations.Traits(Source).Order());
        Assert.Equal([(Memory, 3, 0, 0), (Sql, 1, 0, 0)], Registrations.Attempts(Source).Order());
        Assert.Equal(
            [(Memory, 5000, "Shop.OrderStoreContract"), (Sql, 2000, "Shop.SqlOrderStoreTests")],
            Registrations.TimeLimits(Source).Order());
    }

    [VerifyTest]
    public void A_class_row_of_the_derived_class_applies_to_its_inherited_tests()
    {
        var names = Registrations.Names("""
            using VerificationGlue.Tests;
            using static VerificationGlue.VerifySyntax;

            namespace Shop;

            public abstract class OrderStoreContract(string database)
            {
                [VerifyTest]
                public void Saves_an_order() => Verify(database.Length > 0);
            }

            [Row("SqlServer")]
            public sealed class SqlOrderStoreTests(string database) : OrderStoreContract(database);
            """);

        Assert.Equal(
            [("Shop.SqlOrderStoreTests.Saves_an_order()#class-row(System.String:\"SqlServer\")", "Saves_an_order [database: \"SqlServer\"]")],
            names);
    }

    [VerifyTest]
    public async Task A_concrete_base_runs_its_tests_and_a_derived_class_runs_them_again_through_the_base_method()
    {
        var tests = Registrations.Load("""
            using VerificationGlue.Tests;
            using static VerificationGlue.VerifySyntax;

            namespace Shop;

            public class OrderTests
            {
                [VerifyTest]
                public virtual void Overridden() => Verify(GetType() == typeof(OrderTests));

                [VerifyTest]
                public void Hidden() { }
            }

            public sealed class MemoryOrderTests : OrderTests
            {
                public override void Overridden() { }

                public new void Hidden() => throw new System.InvalidOperationException("the hiding method ran");
            }
            """, rewrite: false, new TestGenerator());

        Assert.Equal(
            ["Shop.MemoryOrderTests.Hidden()", "Shop.MemoryOrderTests.Overridden()", "Shop.OrderTests.Hidden()", "Shop.OrderTests.Overridden()"],
            tests.Keys.Order(StringComparer.Ordinal));
        foreach (var test in tests.Values)
        {
            Assert.Empty(await test());
        }
    }

    [VerifyTest]
    public void An_override_with_VerifyTest_registers_one_test_for_the_derived_class()
    {
        var names = Registrations.Names("""
            using VerificationGlue.Tests;

            namespace Shop;

            public abstract class OrderTests
            {
                [VerifyTest]
                public virtual void Saves_an_order() { }
            }

            public sealed class MemoryOrderTests : OrderTests
            {
                [VerifyTest]
                public override void Saves_an_order() { }
            }
            """);

        Assert.Equal([("Shop.MemoryOrderTests.Saves_an_order()", "Saves_an_order")], names);
    }

    [VerifyTest]
    public void A_partial_class_that_names_the_base_twice_registers_each_test_once()
    {
        var names = Registrations.Names("""
            using VerificationGlue.Tests;

            namespace Shop;

            public abstract class OrderTests
            {
                [VerifyTest]
                public void Saves_an_order() { }
            }

            public partial class MemoryOrderTests : OrderTests;

            public partial class MemoryOrderTests : OrderTests;
            """);

        Assert.Equal([("Shop.MemoryOrderTests.Saves_an_order()", "Saves_an_order")], names);
    }

    [VerifyTest]
    public void A_static_test_of_a_base_class_runs_only_in_the_class_that_declares_it()
    {
        var names = Registrations.Names("""
            using VerificationGlue.Tests;

            namespace Shop;

            public abstract class OrderTests
            {
                [VerifyTest]
                public static void Shared() { }
            }

            public sealed class MemoryOrderTests : OrderTests;
            """);

        Assert.Equal([("Shop.OrderTests.Shared()", "Shared")], names);
    }

    [VerifyTest]
    public async Task A_base_class_in_another_assembly_runs_its_tests_in_the_derived_class()
    {
        var contract = CompileContract();
        var tests = Registrations.Load(
            [("/repo/Tests/MemoryOrderStoreTests.cs", """
                namespace Shop;

                public sealed class MemoryOrderStoreTests : Contracts.OrderStoreContract
                {
                    protected override string Store => "memory";
                }
                """)],
            [contract],
            [],
            new TestGenerator());

        Assert.Equal(["Shop.MemoryOrderStoreTests.Saves_an_order()"], tests.Keys);
        Assert.Empty(await tests["Shop.MemoryOrderStoreTests.Saves_an_order()"]());
    }

    private static Library CompileContract()
    {
        var compilation = CSharpCompilation.Create(
            "Contracts",
            [CSharpSyntaxTree.ParseText("""
                using VerificationGlue.Tests;

                namespace Contracts;

                public abstract class OrderStoreContract
                {
                    protected abstract string Store { get; }

                    [VerifyTest]
                    public void Saves_an_order()
                    {
                        if (Store != "memory")
                        {
                            throw new System.InvalidOperationException(Store);
                        }
                    }
                }
                """)],
            [.. VerificationGlue.Generators.Testing.PlatformReferences.All, MetadataReference.CreateFromFile(typeof(VerifyTestAttribute).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        return new Library("Contracts", stream.ToArray(), null);
    }

    private static object[] Descriptors(System.Reflection.Assembly assembly) =>
        [.. ((System.Collections.IEnumerable)assembly.GetType("VerificationGlue.Tests.TestRegistry", throwOnError: true)!.GetProperty("Tests")!.GetValue(null)!).Cast<object>()];

    private static object Property(object instance, string name) => instance.GetType().GetProperty(name)!.GetValue(instance)!;
}
