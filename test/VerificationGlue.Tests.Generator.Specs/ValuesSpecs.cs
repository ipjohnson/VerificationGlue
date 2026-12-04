namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[Values]</c> on a test's parameters registers one test for each combination of their values. A combination
/// has the test ID and the display name of a <c>[Row]</c> with the same values.
/// </summary>
public class ValuesSpecs
{
    private const string Method = "Shop.MoneyTests.Converts(System.Int32,System.String,VerificationGlue.Tests.TestContext)";

    private static string Source(string parameters, string attributes = "") => $$"""
        using VerificationGlue.Tests;
        using static VerificationGlue.VerifySyntax;

        namespace Shop;

        public enum Speed { Slow, Fast, Quick = Fast }

        public partial class MoneyTests
        {
            [VerifyTest]
            {{attributes}}
            public void Converts({{parameters}}) => Verify(context.DisplayName.StartsWith("Converts(", StringComparison.Ordinal));
        }
        """;

    [VerifyTest]
    public async Task Two_parameters_with_two_values_each_give_four_tests_with_ids_from_the_values()
    {
        var source = Source("[Values(1, 100)] int amount, [Values(\"EUR\", \"USD\")] string currency, TestContext context");
        var names = Registrations.Names(source);

        Assert.Equal(
            [
                (Method + "#row(System.Int32:1,System.String:\"EUR\")", "Converts(amount: 1, currency: \"EUR\")"),
                (Method + "#row(System.Int32:1,System.String:\"USD\")", "Converts(amount: 1, currency: \"USD\")"),
                (Method + "#row(System.Int32:100,System.String:\"EUR\")", "Converts(amount: 100, currency: \"EUR\")"),
                (Method + "#row(System.Int32:100,System.String:\"USD\")", "Converts(amount: 100, currency: \"USD\")"),
            ],
            names);
        foreach (var test in Registrations.Load(source, rewrite: false, new TestGenerator()).Values)
        {
            Assert.Empty(await test());
        }
    }

    [VerifyTest]
    public void A_combination_has_the_id_and_the_name_of_the_same_row()
    {
        var combined = Registrations.Names(Source("[Values(1, 100)] int amount, [Values(\"EUR\", \"USD\")] string currency, TestContext context"));
        var rows = Registrations.Names(Source(
            "int amount, string currency, TestContext context",
            "[Row(1, \"EUR\")] [Row(1, \"USD\")] [Row(100, \"EUR\")] [Row(100, \"USD\")]"));

        Assert.Equal(rows, combined);
    }

    [VerifyTest]
    public void Reordered_and_added_values_keep_the_ids_of_the_other_combinations()
    {
        var before = Registrations.Names(Source("[Values(1, 100)] int amount, [Values(\"EUR\", \"USD\")] string currency, TestContext context"));
        var after = Registrations.Names(Source("[Values(5, 100, 1)] int amount, [Values(\"USD\", \"EUR\")] string currency, TestContext context"));

        Assert.Equal(6, after.Length);
        Assert.All(before, combination => Assert.Contains(combination, after));
    }

    [VerifyTest]
    public void Values_convert_to_the_parameter_type()
    {
        var names = Registrations.Names(Source("[Values(1, 2)] long amount, [Values(null, \"EUR\")] string? currency, TestContext context"));

        Assert.Equal(
            [
                "Shop.MoneyTests.Converts(System.Int64,System.String,VerificationGlue.Tests.TestContext)#row(System.Int64:1,null)",
                "Shop.MoneyTests.Converts(System.Int64,System.String,VerificationGlue.Tests.TestContext)#row(System.Int64:1,System.String:\"EUR\")",
                "Shop.MoneyTests.Converts(System.Int64,System.String,VerificationGlue.Tests.TestContext)#row(System.Int64:2,null)",
                "Shop.MoneyTests.Converts(System.Int64,System.String,VerificationGlue.Tests.TestContext)#row(System.Int64:2,System.String:\"EUR\")",
            ],
            names.Select(name => name.Uid));
    }

    [VerifyTest]
    public async Task A_bool_or_an_enum_with_no_values_takes_each_value_and_a_nullable_one_adds_null()
    {
        var source = Source("[Values] bool express, [Values] Speed? speed, TestContext context");
        var names = Registrations.Names(source);

        Assert.Equal(
            [
                "Converts(express: false, speed: Speed.Slow)",
                "Converts(express: false, speed: Speed.Fast)",
                "Converts(express: false, speed: null)",
                "Converts(express: true, speed: Speed.Slow)",
                "Converts(express: true, speed: Speed.Fast)",
                "Converts(express: true, speed: null)",
            ],
            names.Select(name => name.DisplayName));
        Assert.Equal(
            "Shop.MoneyTests.Converts(System.Boolean,System.Nullable<Shop.Speed>,VerificationGlue.Tests.TestContext)#row(System.Boolean:true,Shop.Speed:1)",
            names[4].Uid);
        Assert.Equal(
            names.Select(name => name.Uid),
            Registrations.Names(Source("bool express, Speed? speed, TestContext context", "[Row(false, Speed.Slow)] [Row(false, Speed.Fast)] [Row(false, null)] [Row(true, Speed.Slow)] [Row(true, Speed.Fast)] [Row(true, null)]"))
                .Select(name => name.Uid));
        foreach (var test in Registrations.Load(source, rewrite: false, new TestGenerator()).Values)
        {
            Assert.Empty(await test());
        }
    }

    [VerifyTest]
    public void A_combination_equal_to_a_row_is_an_identical_row()
    {
        var names = Registrations.Names(Source(
            "[Values(1, 100)] int amount, [Values(\"EUR\")] string currency, TestContext context",
            "[Row(100, \"EUR\")] [Row(7, \"GBP\")]"));

        Assert.Equal(
            [
                Method + "#row(System.Int32:100,System.String:\"EUR\")",
                Method + "#row(System.Int32:7,System.String:\"GBP\")",
                Method + "#row(System.Int32:1,System.String:\"EUR\")",
                Method + "#row(System.Int32:100,System.String:\"EUR\")#2",
            ],
            names.Select(name => name.Uid));
    }

    [VerifyTest]
    public void A_value_that_does_not_fit_registers_no_combination()
    {
        var names = Registrations.Names(Source(
            "[Values(1, 100)] int amount, [Values(\"EUR\", 5)] string currency, TestContext context",
            "[Row(7, \"GBP\")]"));

        Assert.Equal([Method + "#row(System.Int32:7,System.String:\"GBP\")"], names.Select(name => name.Uid));
    }
}
