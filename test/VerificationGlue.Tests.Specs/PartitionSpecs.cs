using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>--partition</c> from docs/design/processes.md, run on the fixture. The partitions 1/n to n/n together
/// list and run each test once, linked classes land in one partition, each unit lands where its hash says,
/// and a retry of a failed test runs in its own partition.
/// </summary>
public class PartitionSpecs
{
    /// <summary>The tests of the fixture's PartitionTests.cs.</summary>
    internal static readonly string[] Passing = ["Writes_a_ledger_entry", "Audits_the_ledger", "Clears_temporary_files", "Drains_the_queues"];

    private const string Assembly = "VerificationGlue.Tests.Fixture";

    /// <summary>The UIDs that <c>--list-tests json</c> prints for each command line, cached across specs.</summary>
    private static readonly ConcurrentDictionary<string, Lazy<string[]>> Listings = new(StringComparer.Ordinal);

    private static readonly int[] Counts = [2, 3, 4, 7];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(7)]
    public void The_partitions_together_list_each_test_once(int count)
    {
        var all = Listed();
        var partitions = Enumerable.Range(1, count).Select(index => Listed("--partition", $"{index}/{count}")).ToArray();

        Assert.Equal(all, partitions.SelectMany(uids => uids).Order(StringComparer.Ordinal));
        Assert.Contains("Fixture.RowTests.Totals(System.Int32,System.Int32,Fixture.Database)#row(System.Int32:2,System.Int32:10)", all);
        Assert.Contains("Fixture.RowSourceTests.Bills(Fixture.Customer)#key(\"ann\")", all);
        if (count > 1)
        {
            Assert.All(partitions, uids => Assert.NotEqual(all.Length, uids.Length));
        }
    }

    [Fact]
    public void The_partitions_together_run_each_test_once_and_read_a_runtime_source_only_in_its_own_partition()
    {
        var environment = new Dictionary<string, string> { ["VG_FIXTURE_SOURCE_FROM"] = "1" };
        var all = Ran(environment);
        var partitions = Enumerable.Range(1, 3).Select(index => Ran(environment, "--partition", $"{index}/3")).ToArray();

        Assert.Equal(all.Results, partitions.SelectMany(partition => partition.Results).Order(StringComparer.Ordinal));
        Assert.Contains("Fixture.RowSourceTests Ships(qty: 1, item: \"pen\")", all.Results);
        Assert.Contains("Fixture.RowTests Totals(qty: 2, price: 10)", all.Results);

        // SnapshotTests reads the customers source too, so a full run reads it twice.
        Assert.Equal(["customers", "customers", "orders", "payments", "shared"], Reads(all.Log));
        Assert.Equal(Reads(all.Log), partitions.SelectMany(partition => Reads(partition.Log)).Order(StringComparer.Ordinal));
        var own = PartitionOf("Fixture.RowSourceTests", 3);
        Assert.Superset(new HashSet<string> { "customers", "orders", "payments", "shared" }, Reads(partitions[own - 1].Log).ToHashSet());
        for (var index = 1; index <= 3; index++)
        {
            Assert.Contains($"Partition {index}/3 runs ", partitions[index - 1].Output);
        }
    }

    [Theory]
    [InlineData("Fixture.RefundTests", "Fixture.ChargeTests")]
    [InlineData("Fixture.LedgerWriterTests", "Fixture.LedgerAuditTests")]
    [InlineData("Fixture.DatabaseGroupTests", "Fixture.ReportGroupTests")]
    public void Classes_linked_by_a_resource_a_limited_group_or_run_after_land_in_one_partition(string first, string second)
    {
        foreach (var count in Counts)
        {
            Assert.Equal(PartitionOf(first, count), PartitionOf(second, count));
        }
    }

    [Theory]
    [InlineData("Fixture.CleanupFilesTests", "Fixture.CleanupQueuesTests")]
    [InlineData("Fixture.RowSourceTests", "Fixture.RowTests")]
    public void Classes_that_share_only_an_exclusive_group_without_a_limit_or_the_default_group_are_not_linked(string first, string second) =>
        Assert.NotEqual(PartitionOf(first, 2), PartitionOf(second, 2));

    /// <summary>
    /// The first 8 bytes of each unit's SHA-256 and its partition of 2, 3, 4 and 7, computed outside the
    /// framework. The spec computes them again from the encoding and checks where the fixture puts the unit.
    /// </summary>
    [Theory]
    [InlineData(new[] { "Fixture.ChargeTests", "Fixture.RefundTests" }, "2ae770e0cc879060", new[] { 1, 1, 1, 6 })]
    [InlineData(new[] { "Fixture.DatabaseGroupTests", "Fixture.ReportGroupTests" }, "666798e92d5a1b9b", new[] { 2, 2, 4, 3 })]
    [InlineData(new[] { "Fixture.LedgerAuditTests", "Fixture.LedgerWriterTests" }, "30a37c2b25d05acc", new[] { 1, 3, 1, 1 })]
    [InlineData(new[] { "Fixture.CleanupFilesTests" }, "f3cf965c2834602d", new[] { 2, 2, 2, 6 })]
    [InlineData(new[] { "Fixture.CleanupQueuesTests" }, "730a02426293599c", new[] { 1, 3, 1, 5 })]
    [InlineData(new[] { "Fixture.RowSourceTests" }, "bc0ee1bcc2dcd77d", new[] { 2, 2, 2, 4 })]
    [InlineData(new[] { "Fixture.RowTests" }, "12da256fc79b8daa", new[] { 1, 3, 3, 1 })]
    public void Each_unit_lands_in_the_partition_of_its_test_vector(string[] classes, string prefix, int[] partitions)
    {
        var hash = Hash(["verificationglue.partition.v1", Assembly, .. classes]);

        Assert.Equal(prefix, Convert.ToHexString(hash, 0, 8).ToLowerInvariant());
        Assert.Equal(partitions, Counts.Select(count => (int)(BinaryPrimitives.ReadUInt64BigEndian(hash) % (ulong)count) + 1));
        foreach (var name in classes)
        {
            Assert.Equal(partitions, Counts.Select(count => PartitionOf(name, count)));
        }
    }

    [Fact]
    public void A_retry_runs_each_failed_row_again_in_its_own_partition()
    {
        var own = PartitionOf("Fixture.RowSourceTests", 4);
        var environment = new Dictionary<string, string> { ["VG_FIXTURE_SOURCE_FROM"] = "1", ["VG_FIXTURE_SOURCE_FAIL_FIRST"] = "1" };

        var (result, log) = Fixture.RunLogged(environment, "--partition", $"{own}/4", "--vg-filter", "name:Fixture.RowSourceTests.*", "--retry-failed-tests", "2");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("Passed! after 2/3 attempts", result.Output);
        Assert.Equal(
            ["customers ran ann in attempt 2", "literal ran gift in attempt 2", "orders ran 1 pen in attempt 2", "payments ran card in attempt 2", "shared ran 11 cup in attempt 2"],
            log.Where(line => line.EndsWith(" in attempt 2", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal(4, log.Count(line => line.Contains(" read in process 2: ", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_filter_narrows_the_partition_and_another_partition_reads_no_runtime_source()
    {
        var own = PartitionOf("Fixture.RowSourceTests", 4);
        var other = own % 4 + 1;
        var environment = new Dictionary<string, string> { ["VG_FIXTURE_SOURCE_FROM"] = "1" };

        var (result, log) = Fixture.RunLogged(environment, "--partition", $"{other}/4", "--vg-filter", "name:Fixture.RowSourceTests.*");

        Assert.True(result.ExitCode == 8, result.Output);
        Assert.Contains("Zero tests ran", result.Output);
        Assert.DoesNotContain("orders", Reads(log));
        Assert.DoesNotContain("payments", Reads(log));
        Assert.DoesNotContain("shared", Reads(log));
    }

    [Fact]
    public void Each_partition_writes_its_share_of_the_units_and_tests_before_the_first_test()
    {
        var lines = Enumerable.Range(1, 3).Select(index =>
        {
            var result = Fixture.Run("--list-tests", "--partition", $"{index}/3");
            Assert.True(result.ExitCode == 0, result.Output);
            return Regex.Match(result.Output.Replace("\r\n", "\n"), $@"^Partition {index}/3 runs (\d+) of (\d+) units with (\d+) of (\d+) tests\. The largest unit has (\d+) class(es)? and (\d+) tests?\.$", RegexOptions.Multiline);
        }).ToArray();

        Assert.All(lines, line => Assert.True(line.Success));
        int Number(Match line, int group) => int.Parse(line.Groups[group].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Single(lines.Select(line => Number(line, 2)).Distinct());
        Assert.Single(lines.Select(line => Number(line, 4)).Distinct());
        Assert.Equal(Number(lines[0], 2), lines.Sum(line => Number(line, 1)));
        Assert.Equal(Number(lines[0], 4), lines.Sum(line => Number(line, 3)));
    }

    [Theory]
    [InlineData("0/4")]
    [InlineData("5/4")]
    [InlineData("1/0")]
    [InlineData("2")]
    [InlineData("2/")]
    [InlineData("/4")]
    [InlineData("a/4")]
    [InlineData("+1/4")]
    [InlineData("1/-4")]
    [InlineData("1 /4")]
    [InlineData("1/4/2")]
    [InlineData("1/99999999999")]
    public void A_value_that_does_not_parse_fails_the_run_with_exit_code_5(string value)
    {
        var result = Fixture.Run("--partition", value);

        Assert.True(result.ExitCode == 5, result.Output);
        Assert.Contains($"Option '--partition' has invalid arguments: The --partition value '{value}' is not valid: it must be <index>/<count>, two whole numbers with 1 <= index <= count, such as 2/4.", result.Output);
    }

    /// <summary>The partition of <paramref name="count"/> whose listing has the tests of <paramref name="className"/>.</summary>
    private static int PartitionOf(string className, int count)
    {
        var partitions = Enumerable.Range(1, count)
            .Where(index => Listed("--partition", $"{index}/{count}").Any(uid => uid.StartsWith(className + ".", StringComparison.Ordinal)))
            .ToArray();
        return Assert.Single(partitions);
    }

    /// <summary>The UIDs that <c>--list-tests json</c> prints with <paramref name="arguments"/>, in ordinal order.</summary>
    private static string[] Listed(params string[] arguments) =>
        Listings.GetOrAdd(string.Join('\n', arguments), _ => new Lazy<string[]>(() =>
        {
            var result = Fixture.Run(["--list-tests", "json", .. arguments]);
            Assert.True(result.ExitCode == 0, result.Output);
            using var document = JsonDocument.Parse(result.Output[result.Output.IndexOf('{')..]);
            return document.RootElement.GetProperty("tests").EnumerateArray()
                .Select(test => test.GetProperty("uid").GetString()!)
                .Order(StringComparer.Ordinal)
                .ToArray();
        })).Value;

    /// <summary>Runs the fixture with TRX and returns each result as its class and test name, in ordinal order, with the log and output.</summary>
    private static (string[] Results, string[] Log, string Output) Ran(IReadOnlyDictionary<string, string> environment, params string[] arguments)
    {
        XNamespace trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
        var directory = Directory.CreateTempSubdirectory("vg-partition-");
        try
        {
            var (result, log) = Fixture.RunLogged(environment, [.. arguments, "--report-trx", "--report-trx-filename", "fixture.trx", "--results-directory", directory.FullName]);
            var document = XDocument.Load(Path.Combine(directory.FullName, "fixture.trx"));
            var classes = document.Descendants(trx + "UnitTest").ToDictionary(
                test => test.Attribute("id")!.Value,
                test => test.Element(trx + "TestMethod")!.Attribute("className")!.Value);
            var results = document.Descendants(trx + "UnitTestResult")
                .Select(test => classes[test.Attribute("testId")!.Value] + " " + test.Attribute("testName")!.Value)
                .Order(StringComparer.Ordinal)
                .ToArray();
            return (results, log, result.Output);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>The name of each runtime source of the fixture that read its rows, once for each read, in ordinal order.</summary>
    private static string[] Reads(string[] log) =>
    [
        .. log.Where(line => line.StartsWith("source ", StringComparison.Ordinal))
            .Select(line => line["source ".Length..line.IndexOf(" read in process ", StringComparison.Ordinal)])
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>SHA-256 of each field's UTF-8 bytes after its byte length as a big-endian 32-bit integer.</summary>
    private static byte[] Hash(string[] fields)
    {
        using var encoded = new MemoryStream();
        Span<byte> length = stackalloc byte[4];
        foreach (var field in fields)
        {
            var bytes = Encoding.UTF8.GetBytes(field);
            BinaryPrimitives.WriteUInt32BigEndian(length, (uint)bytes.Length);
            encoded.Write(length);
            encoded.Write(bytes);
        }

        return SHA256.HashData(encoded.ToArray());
    }
}
