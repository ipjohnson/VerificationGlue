namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[Row]</c> on a test class gives the constructor's first parameters, and every test of the class runs once for
/// each class row. The class row's segment follows the method part of the ID and comes before a row's segment.
/// </summary>
public class ClassRowSpecs
{
    private const string Saves = "Shop.OrderStoreTests.Saves_an_order(VerificationGlue.Tests.TestContext)";
    private const string Totals = "Shop.OrderStoreTests.Totals(System.Int32,VerificationGlue.Tests.TestContext)";

    private static string Source(string classRows, string members = "") => $$"""
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        namespace Shop;

        {{classRows}}
        public partial class OrderStoreTests(string database)
        {
            [VerifyTest]
            public void Saves_an_order(TestContext context) =>
                context.DisplayName.Should().Be("Saves_an_order [database: \"" + database + "\"]");

            [VerifyTest]
            [Row(2)]
            public void Totals(int quantity, TestContext context) =>
                context.DisplayName.Should().Be("Totals(quantity: 2) [database: \"" + database + "\"]");
        {{members}}
        }
        """;

    [VerifyTest]
    public async Task Two_class_rows_and_two_tests_give_four_tests_with_ids_from_the_class_row()
    {
        var source = Source("[Row(\"SqlServer\")] [Row(\"Postgres\")]");

        Assert.Equal(
            [
                (Saves + "#class-row(System.String:\"SqlServer\")", "Saves_an_order [database: \"SqlServer\"]"),
                (Saves + "#class-row(System.String:\"Postgres\")", "Saves_an_order [database: \"Postgres\"]"),
                (Totals + "#class-row(System.String:\"SqlServer\")#row(System.Int32:2)", "Totals(quantity: 2) [database: \"SqlServer\"]"),
                (Totals + "#class-row(System.String:\"Postgres\")#row(System.Int32:2)", "Totals(quantity: 2) [database: \"Postgres\"]"),
            ],
            Registrations.Names(source));
        var tests = Registrations.Load(source, new TestGenerator());
        Assert.Equal(4, tests.Count);
        foreach (var test in tests.Values)
        {
            Assert.Empty(await test());
        }
    }

    [VerifyTest]
    public void Reordered_and_added_class_rows_keep_the_ids_of_the_others()
    {
        var before = Registrations.Names(Source("[Row(\"SqlServer\")] [Row(\"Postgres\")]"));
        var after = Registrations.Names(Source("[Row(\"Sqlite\")] [Row(\"Postgres\")] [Row(\"SqlServer\")]"));

        Assert.Equal(6, after.Length);
        Assert.All(before, test => Assert.Contains(test, after));
    }

    [VerifyTest]
    public void Identical_class_rows_are_numbered_after_the_class_segment()
    {
        var names = Registrations.Names(Source("[Row(\"SqlServer\")] [Row(\"SqlServer\")]"));

        Assert.Equal(
            [
                Saves + "#class-row(System.String:\"SqlServer\")",
                Saves + "#class-row(System.String:\"SqlServer\")#2",
                Totals + "#class-row(System.String:\"SqlServer\")#row(System.Int32:2)",
                Totals + "#class-row(System.String:\"SqlServer\")#2#row(System.Int32:2)",
            ],
            names.Select(name => name.Uid));
    }

    [VerifyTest]
    public void A_class_row_that_does_not_fit_registers_no_test_of_that_class_row()
    {
        var names = Registrations.Names(Source("[Row(\"SqlServer\")] [Row(5)]"));

        Assert.Equal(
            [Saves + "#class-row(System.String:\"SqlServer\")", Totals + "#class-row(System.String:\"SqlServer\")#row(System.Int32:2)"],
            names.Select(name => name.Uid));
    }

    [VerifyTest]
    public void A_class_rows_display_name_replaces_its_values_in_the_brackets()
    {
        var names = Registrations.Names(Source("[Row(\"SqlServer\", DisplayName = \"SQL Server\")]"));

        Assert.Equal(["Saves_an_order [SQL Server]", "Totals(quantity: 2) [SQL Server]"], names.Select(name => name.DisplayName));
    }

    [VerifyTest]
    public void A_method_rows_display_name_is_followed_by_the_class_row()
    {
        var names = Registrations.Names($$"""
            using VerificationGlue.Tests;

            namespace Shop;

            [Row("SqlServer")]
            public partial class OrderStoreTests(string database)
            {
                [VerifyTest]
                [Row(2, DisplayName = "a small order")]
                public void Totals(int quantity) { }
            }
            """);

        Assert.Equal(["a small order [database: \"SqlServer\"]"], names.Select(name => name.DisplayName));
    }

    [VerifyTest]
    public async Task A_class_rows_skip_skips_each_of_its_tests_and_its_traits_add_to_them()
    {
        var source = Source("[Row(\"SqlServer\", Traits = new[] { \"Provider=Sql\" }, Categories = [\"Database\"])] [Row(\"Postgres\", Skip = \"no server\")]");

        Assert.Equal(
            [
                (Saves + "#class-row(System.String:\"SqlServer\")", "Provider=Sql, Category=Database"),
                (Saves + "#class-row(System.String:\"Postgres\")", ""),
                (Totals + "#class-row(System.String:\"SqlServer\")#row(System.Int32:2)", "Provider=Sql, Category=Database"),
                (Totals + "#class-row(System.String:\"Postgres\")#row(System.Int32:2)", ""),
            ],
            Registrations.Traits(source));
        foreach (var (uid, run) in Registrations.LoadSkips(source))
        {
            var (failures, skipReason) = await run();
            Assert.Empty(failures);
            Assert.Equal(uid.Contains("Postgres", StringComparison.Ordinal) ? "no server" : null, skipReason);
        }
    }

    [VerifyTest]
    public async Task Each_class_row_has_a_class_scope_of_its_own_and_a_static_test_runs_in_each()
    {
        var source = Source(
            "[Row(\"SqlServer\")] [Row(\"Postgres\")]",
            """
                [VerifyTest]
                public void Stores_in_the_class_scope(TestContext context)
                {
                    var scope = context.Scope.Parent!;
                    scope.Uid.Should().Be("Shop.OrderStoreTests#class-row(System.String:\"" + database + "\")");
                    if (scope.TryGetValue<string>(out var stored))
                    {
                        stored.Should().Be(database);
                    }

                    scope.SetValue(database);
                }

                [VerifyTest]
                public static void Runs_once_for_each_class_row(TestContext context) =>
                    context.Scope.Parent!.Uid.Should().Be(context.Uid.Replace(".Runs_once_for_each_class_row(VerificationGlue.Tests.TestContext)", "", StringComparison.Ordinal));
            """);
        var tests = Registrations.Load(source, new TestGenerator());

        Assert.Equal(
            [
                "Shop.OrderStoreTests.Runs_once_for_each_class_row(VerificationGlue.Tests.TestContext)#class-row(System.String:\"Postgres\")",
                "Shop.OrderStoreTests.Runs_once_for_each_class_row(VerificationGlue.Tests.TestContext)#class-row(System.String:\"SqlServer\")",
            ],
            tests.Keys.Where(uid => uid.Contains("Runs_once", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        foreach (var uid in tests.Keys.Where(uid => !uid.Contains("#row(", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            Assert.Empty(await tests[uid]());
        }
    }

    [VerifyTest]
    public void A_class_row_gives_the_first_constructor_parameters_and_the_rest_resolve_as_usual()
    {
        var names = Registrations.Names("""
            using VerificationGlue.Tests;

            namespace Shop;

            [Row("SqlServer")]
            public partial class OrderStoreTests(string database, CancellationToken cancellationToken)
            {
                [VerifyTest]
                public void Saves_an_order() { }
            }
            """);

        Assert.Equal([("Shop.OrderStoreTests.Saves_an_order()#class-row(System.String:\"SqlServer\")", "Saves_an_order [database: \"SqlServer\"]")], names);
    }

    [VerifyTest]
    public async Task A_static_test_before_an_instance_test_keeps_the_constructor_of_the_class()
    {
        var tests = Registrations.Load("""
            using VerificationGlue.Fluent;
            using VerificationGlue.Tests;

            namespace Shop;

            public partial class OrderStoreTests(TestContext context)
            {
                [VerifyTest]
                public static void Runs_without_an_instance() { }

                [VerifyTest]
                public void Runs_on_an_instance() => context.Uid.Should().Be("Shop.OrderStoreTests.Runs_on_an_instance()");
            }
            """, new TestGenerator());

        foreach (var test in tests.Values)
        {
            Assert.Empty(await test());
        }
    }
}
