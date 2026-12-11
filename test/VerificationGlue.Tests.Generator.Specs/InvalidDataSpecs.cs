using System.Text.RegularExpressions;
using VerificationGlue.Data.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[InvalidData]</c>, run with the VerificationGlue.Data generator beside the test generator: one row for each
/// declared rule of the first parameter's type, keyed <c>#key("Path:Rule")</c>, breadth first by path, with the rows
/// past <c>MaxRows</c> skipped. <c>[assembly: InvalidDataDefaults]</c> sets the cap of a test that gives none, and
/// without it the cap is 50.
/// </summary>
public partial class InvalidDataSpecs
{
    private const string Types = """
        using System.ComponentModel.DataAnnotations;

        namespace Shop;

        public sealed class CreateOrder
        {
            [Required]
            public Customer? Customer { get; set; }

            [MinLength(1), MaxLength(10)]
            public List<OrderLine> Lines { get; set; } = [];

            [StringLength(200)]
            public string? Note { get; set; }
        }

        public sealed class Customer
        {
            [Required, StringLength(50)]
            public string Name { get; set; } = "";

            [Required, EmailAddress]
            public string Email { get; set; } = "";
        }

        public sealed class OrderLine
        {
            [Required, RegularExpression("^[A-Z]{3}-[0-9]{4}$")]
            public string Sku { get; set; } = "";

            [Range(1, 100)]
            public int Quantity { get; set; }
        }
        """;

    /// <summary>The keys of the rules of <c>CreateOrder</c>, breadth first: the first rule of each path, then the second.</summary>
    private static readonly string[] BreadthFirst =
    [
        "Customer:Required",
        "Lines:MinLength",
        "Note:StringLength",
        "Customer.Name:Required",
        "Customer.Email:Required",
        "Lines[0].Sku:Required",
        "Lines[0].Quantity:Range",
        "Lines:MaxLength",
        "Customer.Name:StringLength",
        "Customer.Email:EmailAddress",
        "Lines[0].Sku:RegularExpression",
    ];

    private static string Tests(string tests, string assembly = "") => $$"""
        using VerificationGlue.Data;
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        {{assembly}}

        namespace Shop;

        public partial class OrderTests
        {
            {{tests}}

            public static string Key(TestContext context) => context.Uid[(context.Uid.IndexOf("#key(\"", StringComparison.Ordinal) + 6)..^2];
        }
        """;

    private const string CaseAndValue = """
        [VerifyTest, InvalidData]
        public void Rejects(InvalidCase<CreateOrder> invalid, TestContext context)
        {
            invalid.Key.Should().Be(Key(context));
            invalid.Value.Should().NotBeNull();
        }

        [VerifyTest, InvalidData]
        public void Refuses(CreateOrder order, TestContext context)
        {
            var key = Key(context);
            if (key == "Customer:Required") (order.Customer is null).Should().BeTrue();
            if (key == "Note:StringLength") (order.Note!.Length > 200).Should().BeTrue();
            if (key == "Lines[0].Quantity:Range") (order.Lines[0].Quantity is < 1 or > 100).Should().BeTrue();
            if (key == "Lines:MinLength") order.Lines.Should().BeEmpty();
        }
        """;

    private static System.Reflection.Assembly Build(string tests, string assembly = "", string types = Types) =>
        Registrations.Assembly(
            [("/repo/Tests/Types.cs", types), ("/repo/Tests/OrderTests.cs", Tests(tests, assembly))],
            [new PlanGenerator(), new TestGenerator()]);

    private static readonly Lazy<System.Reflection.Assembly> Both = new(() => Build(CaseAndValue));

    [VerifyTest]
    public async Task An_InvalidCase_parameter_runs_one_row_per_declared_rule_keyed_by_path_and_rule()
    {
        var rows = Rows(Registrations.LoadSkips(Both.Value), "Shop.OrderTests.Rejects(");

        Assert.Equal(BreadthFirst, rows.Select(row => row.Key));
        foreach (var row in rows)
        {
            var (failures, skip) = await row.Run();
            Assert.Null(skip);
            Assert.Empty(failures);
        }
    }

    [VerifyTest]
    public async Task A_plain_parameter_runs_the_same_rows_with_the_value_of_each_case()
    {
        var tests = Registrations.LoadSkips(Both.Value);
        var rows = Rows(tests, "Shop.OrderTests.Refuses(");

        Assert.Equal(BreadthFirst, rows.Select(row => row.Key));
        foreach (var row in rows)
        {
            var (failures, skip) = await row.Run();
            Assert.Null(skip);
            Assert.Empty(failures);
        }
    }

    [VerifyTest]
    public void Each_row_shows_its_key_in_its_display_name()
    {
        var descriptors = Registrations.Descriptors(Both.Value);
        var names = descriptors.Select(descriptor => (string)descriptor.GetType().GetProperty("DisplayName")!.GetValue(descriptor)!).ToArray();

        Assert.Contains("Rejects(invalid: Lines[0].Quantity:Range)", names);
        Assert.Contains("Refuses(order: Lines[0].Quantity:Range)", names);
    }

    [VerifyTest]
    public async Task MaxRows_runs_the_first_rule_of_as_many_paths_and_skips_the_rest_naming_MaxRows()
    {
        var rows = Rows(Registrations.LoadSkips(Build("[VerifyTest, InvalidData(MaxRows = 3)] public void Rejects(InvalidCase<CreateOrder> invalid) { }")), "Shop.OrderTests.Rejects(");

        Assert.Equal(BreadthFirst, rows.Select(row => row.Key));
        var outcomes = new List<(string Key, string? Skip)>();
        foreach (var row in rows)
        {
            var (failures, skip) = await row.Run();
            Assert.Empty(failures);
            outcomes.Add((row.Key, skip));
        }

        var ran = outcomes.Where(outcome => outcome.Skip is null).Select(outcome => outcome.Key).ToArray();
        Assert.Equal(["Customer:Required", "Lines:MinLength", "Note:StringLength"], ran);
        Assert.Equal(3, ran.Select(key => key[..key.LastIndexOf(':')]).Distinct().Count());
        Assert.All(
            outcomes.Skip(3),
            outcome => Assert.Equal(
                $"[InvalidData(MaxRows = 3)] runs the first 3 of the 11 rules, breadth first by path, because MaxRows is 3. This rule is number {outcomes.IndexOf(outcome) + 1}. Raise MaxRows to run it.",
                outcome.Skip));
    }

    [VerifyTest]
    public async Task The_rows_that_run_do_not_depend_on_the_seed()
    {
        var assembly = Build("[VerifyTest, InvalidData(MaxRows = 3)] public void Rejects(CreateOrder order) { }");
        var seed = assembly.GetType("VerificationGlue.Tests.TestRun", throwOnError: true)!.GetProperty("Seed")!;

        var runs = new List<string[]>();
        foreach (var each in new[] { 1L, 81723L, 2_000_000_011L })
        {
            seed.SetValue(null, each);
            var outcomes = new List<string>();
            foreach (var row in Rows(Registrations.LoadSkips(assembly), "Shop.OrderTests.Rejects("))
            {
                var (failures, skip) = await row.Run();
                Assert.Empty(failures);
                outcomes.Add(row.Key + (skip is null ? " ran" : " skipped"));
            }

            runs.Add([.. outcomes]);
        }

        Assert.Equal(["Customer:Required ran", "Lines:MinLength ran", "Note:StringLength ran"], runs[0].Take(3));
        Assert.Equal(runs[0], runs[1]);
        Assert.Equal(runs[0], runs[2]);
    }

    [VerifyTest]
    public async Task The_assembly_default_caps_a_test_that_gives_no_MaxRows()
    {
        var assembly = Build(
            """
            [VerifyTest, InvalidData] public void Rejects(InvalidCase<CreateOrder> invalid) { }

            [VerifyTest, InvalidData(MaxRows = 7)] public void Refuses(InvalidCase<CreateOrder> invalid) { }
            """,
            "[assembly: InvalidDataDefaults(MaxRows = 5)]");
        var tests = Registrations.LoadSkips(assembly);

        Assert.Equal(5, await Ran(Rows(tests, "Shop.OrderTests.Rejects(")));
        Assert.Equal(7, await Ran(Rows(tests, "Shop.OrderTests.Refuses(")));
    }

    [VerifyTest]
    public async Task Without_an_assembly_default_the_cap_is_50()
    {
        var members = string.Concat(Enumerable.Range(1, 55).Select(i => $"[Required] public string? Field{i:00} {{ get; set; }}\n"));
        var assembly = Build(
            "[VerifyTest, InvalidData] public void Rejects(InvalidCase<Wide> invalid) { }",
            types: "using System.ComponentModel.DataAnnotations;\n\nnamespace Shop;\n\npublic sealed class Wide\n{\n" + members + "}\n");
        var rows = Rows(Registrations.LoadSkips(assembly), "Shop.OrderTests.Rejects(");

        Assert.Equal(55, rows.Count);
        Assert.Equal(50, await Ran(rows));
    }

    private static async Task<int> Ran(IReadOnlyList<(string Key, Func<Task<(IReadOnlyList<Exception> Failures, string? SkipReason)>> Run)> rows)
    {
        var ran = 0;
        foreach (var row in rows)
        {
            var (failures, skip) = await row.Run();
            Assert.Empty(failures);
            ran += skip is null ? 1 : 0;
        }

        return ran;
    }

    /// <summary>The rows of the tests whose ID starts with <paramref name="prefix"/>, in registration order, each with its key.</summary>
    private static List<(string Key, Func<Task<(IReadOnlyList<Exception> Failures, string? SkipReason)>> Run)> Rows(
        Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string? SkipReason)>>> tests,
        string prefix) =>
        tests
            .Where(test => test.Key.StartsWith(prefix, StringComparison.Ordinal))
            .Select(test => (KeyPattern().Match(test.Key) is { Success: true } match ? match.Groups[1].Value : throw new InvalidOperationException("No key in " + test.Key), test.Value))
            .ToList();

    [GeneratedRegex("""#key\("(.*)"\)$""")]
    private static partial Regex KeyPattern();
}
