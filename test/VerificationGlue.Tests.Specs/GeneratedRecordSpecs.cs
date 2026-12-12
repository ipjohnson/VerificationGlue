using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The generated values in the failure record, from "The failure record" in docs/design/generated-data.md, run on the
/// fixture's GeneratedRecordTests.cs with <c>--vg-seed 81723</c>: a <c>[Generate]</c> parameter is marked and shows its
/// value as it was generated, each <c>Generate</c> call is in the <c>generated</c> section, the <c>data</c> line names
/// the seed, and the rerun line passes <c>--vg-seed</c>. The JSON file adds how each value was made.
/// </summary>
public class GeneratedRecordSpecs
{
    /// <summary>The fixture's tests that GeneratedRecordSpecs runs. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Fails_with_generated_values",
        "Fails_with_a_fixed_seed",
        "Fails_each_attempt_with_the_same_values",
        "Fails_after_filling_a_value",
        "Passes_with_generated_values",
        "Fails_with_an_invalid_value",
        "Fails_with_an_invalid_parameter",
        "Fails_for_a_broken_range(invalid: Seats:Range)",
        "Fails_for_a_broken_range(invalid: Email:EmailAddress)",
        "Fails_for_the_most_seats(pair: Typical)",
        "Fails_for_the_most_seats(pair: Seats:Minimum)",
        "Fails_for_the_most_seats(pair: Seats:Maximum)",
    ];

    private const string File = "test/VerificationGlue.Tests.Fixture/GeneratedRecordTests.cs";

    private static readonly XNamespace Trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    private static readonly Lazy<RecordRun> Seeded = new(
        () =>
        {
            var run = RecordRun.Start("--vg-filter", "trait:Feature=GeneratedRecord", "--vg-seed", "81723");
            AppDomain.CurrentDomain.ProcessExit += (_, _) => run.Dispose();
            return run;
        },
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public void A_generated_parameter_is_marked_and_shows_the_value_it_was_given()
    {
        var run = Seeded.Value;

        Assert.Contains(run.Lines("Fails_with_generated_values"), line => line.StartsWith("  params    buyer (generated) =", StringComparison.Ordinal));
        Assert.DoesNotContain("changed", run.Text("Fails_with_generated_values"));
        var buyer = Assert.Single(run.Records("Fails_with_generated_values")[0].GetProperty("params").EnumerateArray(), parameter => parameter.GetProperty("name").GetString() == "buyer");
        Assert.NotEqual("changed", buyer.GetProperty("value").GetProperty("Name").GetString());
    }

    [Fact]
    public void Each_Generate_call_is_in_the_generated_section_with_its_file_and_line()
    {
        var lines = Seeded.Value.Lines("Fails_with_generated_values");

        var parcel = lines.FindIndex(line => Regex.IsMatch(line, @"^  generated Generate\.A<Fixture\.Satchel>\(overrides\) at GeneratedRecordTests\.cs:\d+ ="));
        Assert.True(parcel > lines.FindIndex(line => line.StartsWith("  params ", StringComparison.Ordinal)), string.Join("\n", lines));
        var value = string.Join("\n", lines.Skip(parcel).TakeWhile((line, i) => i == 0 || line.StartsWith("              ", StringComparison.Ordinal)));
        Assert.Contains("\"Weight\": 7", value);
        Assert.Matches("\"Email\": \"[^\"]+@", value);
    }

    [Fact]
    public void The_data_line_names_the_seed_and_the_rerun_line_passes_the_run_seed()
    {
        var lines = Seeded.Value.Lines("Fails_with_generated_values");

        var data = Assert.Single(lines, line => line.StartsWith("  data      ", StringComparison.Ordinal));
        Assert.Matches(@"^  data      seed -?\d+ from run seed 81723, en, VerificationGlue\.Data \d+\.\d+\.\d+", data);
        var rerun = Assert.Single(lines, line => line.StartsWith("  rerun     ", StringComparison.Ordinal));
        Assert.EndsWith(" --vg-seed 81723", rerun);
        Assert.Equal(lines.IndexOf(rerun) - 1, lines.IndexOf(data));
    }

    [Fact]
    public void The_rerun_line_gives_the_same_values_in_another_run()
    {
        var first = Seeded.Value;
        var uid = first.Records("Fails_with_generated_values")[0].GetProperty("test").GetProperty("uid").GetString()!;

        using var again = RecordRun.Start("--filter-uid", uid, "--vg-seed", "81723");

        Assert.Equal(first.Text("Fails_with_generated_values"), again.Text("Fails_with_generated_values"));
    }

    [Fact]
    public void A_fixed_seed_is_named_and_the_rerun_line_needs_no_seed()
    {
        var lines = Seeded.Value.Lines("Fails_with_a_fixed_seed");

        Assert.Contains(lines, line => line.StartsWith("  data      seed 81723 from [Seed], en, VerificationGlue.Data ", StringComparison.Ordinal));
        Assert.DoesNotContain("--vg-seed", Assert.Single(lines, line => line.StartsWith("  rerun     ", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_filled_value_shows_as_it_is_now()
    {
        var lines = Seeded.Value.Lines("Fails_after_filling_a_value");

        Assert.Contains(lines, line => Regex.IsMatch(line, @"^  generated Generate\.Populate<Fixture\.Satchel>\(\) at GeneratedRecordTests\.cs:\d+, as it is now ="));
        var entry = Seeded.Value.Records("Fails_after_filling_a_value")[0].GetProperty("generated")[0];
        Assert.Equal("changed", entry.GetProperty("value").GetProperty("Email").GetString());
        Assert.True(entry.GetProperty("filled").GetBoolean());
        Assert.False(entry.TryGetProperty("members", out _));
        Assert.True(entry.GetProperty("choices").GetArrayLength() > 0);
    }

    [Fact]
    public void The_file_holds_the_seed_overrides_rule_of_each_member_and_choices_of_each_value()
    {
        var record = Seeded.Value.Records("Fails_with_generated_values")[0];

        var parcel = record.GetProperty("generated")[0];
        Assert.Equal("Generate.A<Fixture.Satchel>(overrides)", parcel.GetProperty("call").GetString());
        Assert.Equal(File, parcel.GetProperty("file").GetString());
        Assert.Equal("Satchel", parcel.GetProperty("type").GetString());
        Assert.Equal(7, parcel.GetProperty("value").GetProperty("Weight").GetInt32());
        Assert.True(parcel.TryGetProperty("seed", out _));
        Assert.Equal(["Weight"], parcel.GetProperty("overridden").EnumerateArray().Select(path => path.GetString()));
        var email = Assert.Single(parcel.GetProperty("members").EnumerateArray(), member => member.GetProperty("path").GetString() == "Email");
        Assert.Equal("email", email.GetProperty("pattern").GetString());
        Assert.False(string.IsNullOrEmpty(email.GetProperty("reason").GetString()));
        Assert.True(parcel.GetProperty("choices").GetArrayLength() > 0);

        var buyer = Assert.Single(record.GetProperty("params").EnumerateArray(), parameter => parameter.GetProperty("name").GetString() == "buyer");
        Assert.True(buyer.GetProperty("generated").GetBoolean());
        Assert.Contains(buyer.GetProperty("members").EnumerateArray(), member => member.GetProperty("path").GetString() == "Name");
        Assert.True(buyer.GetProperty("choices").GetArrayLength() > 0);

        var data = record.GetProperty("data");
        Assert.Equal(81723, data.GetProperty("runSeed").GetInt64());
        Assert.Equal("en", data.GetProperty("culture").GetString());
        Assert.Matches(@"^\d+\.\d+\.\d+", data.GetProperty("version").GetString());
    }

    [Fact]
    public void Each_attempt_shows_the_same_generated_values()
    {
        var records = Seeded.Value.Records("Fails_each_attempt_with_the_same_values");

        // [Retry(2)] runs the test up to three times.
        Assert.Equal(3, records.Count);
        Assert.All(records, record => Assert.Equal(Values(records[0]), Values(record)));
    }

    [Fact]
    public void An_invalid_value_names_the_rule_it_breaks_after_its_value()
    {
        var lines = Seeded.Value.Lines("Fails_with_an_invalid_value");

        var call = lines.FindIndex(line => Regex.IsMatch(line, @"^  generated Generate\.A<Fixture\.Ticket>\(overrides\) at GeneratedRecordTests\.cs:\d+ ="));
        var invalid = lines.FindIndex(line => line == "  invalid   Seats breaks [Range]");
        Assert.True(call >= 0 && invalid > call, string.Join("\n", lines));
        Assert.All(lines.Skip(call + 1).Take(invalid - call - 1), line => Assert.StartsWith("              ", line));

        var broken = Seeded.Value.Records("Fails_with_an_invalid_value")[0].GetProperty("generated")[0].GetProperty("broken");
        Assert.Equal("Seats", broken.GetProperty("path").GetString());
        Assert.Equal("Range", broken.GetProperty("rule").GetString());
        Assert.Equal("[Range]", broken.GetProperty("from").GetString());
        Assert.Equal("Seats is 1 to 9", broken.GetProperty("text").GetString());
    }

    [Fact]
    public void An_invalid_parameter_names_the_rule_it_breaks()
    {
        var lines = Seeded.Value.Lines("Fails_with_an_invalid_parameter");

        var parameter = lines.FindIndex(line => line.StartsWith("  params    ticket (generated) =", StringComparison.Ordinal));
        Assert.Matches(@"^  invalid   (Seats breaks \[Range\]|Email breaks \[EmailAddress\])$", lines[parameter + 1]);
        var ticket = Assert.Single(Seeded.Value.Records("Fails_with_an_invalid_parameter")[0].GetProperty("params").EnumerateArray(), each => each.GetProperty("name").GetString() == "ticket");
        Assert.Contains(ticket.GetProperty("broken").GetProperty("path").GetString(), new[] { "Seats", "Email" });
    }

    [Fact]
    public void Each_invalid_case_is_a_row_keyed_by_its_path_and_rule()
    {
        var run = Seeded.Value;

        Assert.Equal("Failed", run.Outcome("Fails_for_a_broken_range(invalid: Seats:Range)"));
        Assert.Equal("Passed", run.Outcome("Fails_for_a_broken_range(invalid: Email:EmailAddress)"));
        var record = run.Records("Fails_for_a_broken_range(invalid: Seats:Range)")[0];
        Assert.EndsWith("#key(\"Seats:Range\")", record.GetProperty("test").GetProperty("uid").GetString());
    }

    [Fact]
    public void A_row_of_EachInvalid_shows_its_value_in_the_generated_section_and_in_its_parameter()
    {
        var name = "Fails_for_a_broken_range(invalid: Seats:Range)";
        var lines = Seeded.Value.Lines(name);

        Assert.Contains(lines, line => Regex.IsMatch(line, @"^  generated Generate\.EachInvalid<Fixture\.Ticket>\(\) at GeneratedRecordTests\.cs:\d+ ="));
        Assert.Contains("  invalid   Seats breaks [Range]", lines);
        var record = Seeded.Value.Records(name)[0];
        var generated = record.GetProperty("generated")[0];
        Assert.Equal("Seats", generated.GetProperty("broken").GetProperty("path").GetString());
        var invalid = Assert.Single(record.GetProperty("params").EnumerateArray(), each => each.GetProperty("name").GetString() == "invalid");
        Assert.Equal(JsonSerializer.Serialize(generated.GetProperty("value")), JsonSerializer.Serialize(invalid.GetProperty("value").GetProperty("Value")));
        Assert.Equal("Seats:Range", invalid.GetProperty("value").GetProperty("Key").GetString());
    }

    [Fact]
    public void A_row_of_Pairwise_has_the_key_of_its_classes_and_shows_its_value_in_the_generated_section()
    {
        var run = Seeded.Value;
        var name = "Fails_for_the_most_seats(pair: Seats:Maximum)";

        Assert.Equal("Passed", run.Outcome("Fails_for_the_most_seats(pair: Seats:Minimum)"));
        Assert.Equal("Passed", run.Outcome("Fails_for_the_most_seats(pair: Typical)"));
        Assert.Equal("Failed", run.Outcome(name));
        var record = run.Records(name)[0];
        Assert.EndsWith("#key(\"Seats:Maximum\")", record.GetProperty("test").GetProperty("uid").GetString());
        Assert.Contains(run.Lines(name), line => Regex.IsMatch(line, @"^  generated Generate\.Pairwise<Fixture\.Ticket>\(\) at GeneratedRecordTests\.cs:\d+ ="));
        var generated = record.GetProperty("generated")[0];
        Assert.Equal(9, generated.GetProperty("value").GetProperty("Seats").GetInt32());
        var pair = Assert.Single(record.GetProperty("params").EnumerateArray(), each => each.GetProperty("name").GetString() == "pair");
        Assert.Equal("Seats:Maximum", pair.GetProperty("value").GetProperty("Key").GetString());
    }

    [Fact]
    public void The_rerun_line_of_an_invalid_row_gives_the_same_value()
    {
        var name = "Fails_for_a_broken_range(invalid: Seats:Range)";
        var first = Seeded.Value;
        var uid = first.Records(name)[0].GetProperty("test").GetProperty("uid").GetString()!;

        using var again = RecordRun.Start("--filter-uid", uid, "--vg-seed", "81723");

        Assert.Equal(first.Text(name), again.Text(name));
    }

    [Fact]
    public void A_test_that_passes_writes_no_record()
    {
        Assert.Equal("Passed", Seeded.Value.Outcome("Passes_with_generated_values"));
        Assert.False(Seeded.Value.HasRecord("Passes_with_generated_values"));
    }

    private static string Values(JsonElement record) =>
        JsonSerializer.Serialize(record.GetProperty("generated")) + JsonSerializer.Serialize(record.GetProperty("params"));

    /// <summary>A fixture run with a TRX report in a results directory of its own, and its console and JSON records by test name.</summary>
    private sealed class RecordRun : IDisposable
    {
        private readonly Dictionary<string, string> _messages = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _outcomes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<JsonElement>> _records = new(StringComparer.Ordinal);
        private readonly string _directory;
        private readonly ProcessResult _result;

        private RecordRun(string directory, ProcessResult result)
        {
            _directory = directory;
            _result = result;
            var report = Path.Combine(directory, "records.trx");
            foreach (var test in System.IO.File.Exists(report) ? XDocument.Load(report).Descendants(Trx + "UnitTestResult") : [])
            {
                var name = test.Attribute("testName")!.Value;
                _outcomes[name] = test.Attribute("outcome")!.Value;
                if (test.Descendants(Trx + "Message").FirstOrDefault() is { } message)
                {
                    _messages[name] = message.Value.Replace("\r\n", "\n");
                }
            }

            var failures = Path.Combine(directory, "failures");
            foreach (var file in Directory.Exists(failures) ? Directory.GetFiles(failures, "*.json") : [])
            {
                var records = JsonDocument.Parse(System.IO.File.ReadAllText(file)).RootElement.EnumerateArray().ToList();
                _records[records[0].GetProperty("test").GetProperty("name").GetString()!] = records;
            }
        }

        public static RecordRun Start(params string[] arguments)
        {
            var directory = Directory.CreateTempSubdirectory("vg-generated-").FullName;
            return new RecordRun(directory, Fixture.Run([.. arguments, "--report-trx", "--report-trx-filename", "records.trx", "--results-directory", directory]));
        }

        public string Text(string name) =>
            _messages.TryGetValue(name, out var text) ? text : throw new InvalidOperationException($"No record of {name}. The run gave:\n{_result.Output}");

        public List<string> Lines(string name) => [.. Text(name).Split('\n')];

        public List<JsonElement> Records(string name) =>
            _records.TryGetValue(name, out var records) ? records : throw new InvalidOperationException($"No JSON record of {name}. The run gave:\n{_result.Output}");

        public bool HasRecord(string name) => _records.ContainsKey(name);

        public string Outcome(string name) => _outcomes.GetValueOrDefault(name) ?? throw new InvalidOperationException($"No result of {name}. The run gave:\n{_result.Output}");

        public void Dispose() => Directory.Delete(_directory, recursive: true);
    }
}
