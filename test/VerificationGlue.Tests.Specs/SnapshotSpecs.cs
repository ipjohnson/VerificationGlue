namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The fixture's SnapshotTests through a review: a first run writes a received file for each test and
/// row, approval on CI writes nothing, approval outside CI writes the verified files, an ordinary CI run
/// then passes and writes nothing, and a changed verified file fails with the lines that differ.
/// </summary>
public class SnapshotSpecs
{
    private static readonly string[] Names =
    [
        "SnapshotTests.Invoices[ann]",
        "SnapshotTests.Invoices[bob]",
        "SnapshotTests.Invoices[cy]",
        "SnapshotTests.Labels(1, 'pen')",
        "SnapshotTests.Labels(1, 'pen')#2",
        "SnapshotTests.Labels(2, 'ink')",
        "SnapshotTests.Order_documents.request",
        "SnapshotTests.Order_documents.response",
        "SnapshotTests.Receipts[#0]",
        "SnapshotTests.Receipts[#1]",
        "SnapshotTests.Stamped",
    ];

    /// <summary>The display names of the fixture's SnapshotTests, which are explicit. Two rows of Labels have the same values.</summary>
    internal static readonly string[] Explicit =
    [
        "Labels(qty: 1, item: \"pen\")",
        "Labels(qty: 2, item: \"ink\")",
        "Labels(qty: 1, item: \"pen\")",
        "Invoices(customer: Customer { Name = ann, Total = 5 })",
        "Invoices(customer: Customer { Name = bob, Total = 7 })",
        "Invoices(customer: Customer { Name = cy, Total = 9 })",
        "Receipts(payment: Payment { Method = card, Amount = 10 })",
        "Receipts(payment: Payment { Method = cash, Amount = 20 })",
        "Order_documents",
        "Stamped",
    ];

    private static readonly string[] CiVariables = ["CI", "TF_BUILD", "GITHUB_ACTIONS", "TEAMCITY_VERSION", "JENKINS_URL", "BUILDKITE"];

    [Fact]
    public void Each_test_and_row_gets_its_own_files_through_review_and_approval()
    {
        var folder = Directory.CreateTempSubdirectory("vg-snapshots-").FullName;
        try
        {
            var first = Run(folder, accept: false, ci: false);
            Assert.True(first.ExitCode == 2, first.Output);
            Assert.Equal(Names, Files(folder, "received"));
            Assert.Empty(Files(folder, "verified"));
            Assert.Contains("check     VerifySnapshot(SnapshotTests.Labels(2, 'ink'))", first.Output);
            Assert.Contains("the verified file does not exist", first.Output);
            Assert.Contains("verified: " + Path.Combine(folder, "SnapshotTests.Labels(2, 'ink').verified.txt"), first.Output);
            Assert.Contains("received: " + Path.Combine(folder, "SnapshotTests.Labels(2, 'ink').received.txt"), first.Output);
            Assert.Contains("+ 2 x ink", first.Output);
            Assert.Equal("1 x pen\n", Read(folder, "SnapshotTests.Labels(1, 'pen')#2.received.txt"));
            Assert.Equal("bob owes 7\n", Read(folder, "SnapshotTests.Invoices[bob].received.txt"));
            Assert.Equal("cash paid 20\n", Read(folder, "SnapshotTests.Receipts[#1].received.txt"));
            Assert.Equal("201 Created\n{ \"id\": 7 }\n", Read(folder, "SnapshotTests.Order_documents.response.received.txt"));
            Assert.Equal("order Guid_1 placed at DateTime_1 by Guid_2\n", Read(folder, "SnapshotTests.Stamped.received.txt"));

            var onCi = Run(folder, accept: true, ci: true);
            Assert.True(onCi.ExitCode == 2, onCi.Output);
            Assert.Contains("VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 has no effect while CI is set, so the verified file was not written.", onCi.Output);
            Assert.Empty(Files(folder, "verified"));

            var approved = Run(folder, accept: true, ci: false);
            Assert.True(approved.ExitCode == 0, approved.Output);
            Assert.Equal(Names, Files(folder, "verified"));
            Assert.Empty(Files(folder, "received"));

            var ordinary = Run(folder, accept: false, ci: true);
            Assert.True(ordinary.ExitCode == 0, ordinary.Output);
            Assert.Empty(Files(folder, "received"));
            Assert.Equal("order Guid_1 placed at DateTime_1 by Guid_2\n", Read(folder, "SnapshotTests.Stamped.verified.txt"));

            File.WriteAllText(Path.Combine(folder, "SnapshotTests.Invoices[bob].verified.txt"), "bob owes 8\n");
            var changed = Run(folder, accept: false, ci: true);
            Assert.True(changed.ExitCode == 2, changed.Output);
            Assert.Contains("the received text differs from the verified file", changed.Output);
            Assert.Contains("@@ -1,1 +1,1 @@", changed.Output);
            Assert.Contains("- bob owes 8", changed.Output);
            Assert.Contains("+ bob owes 7", changed.Output);
            Assert.Equal(["SnapshotTests.Invoices[bob]"], Files(folder, "received"));
            Assert.Equal("bob owes 8\n", File.ReadAllText(Path.Combine(folder, "SnapshotTests.Invoices[bob].verified.txt")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ProcessResult Run(string folder, bool accept, bool ci)
    {
        var environment = new Dictionary<string, string>
        {
            ["VG_FIXTURE_SNAPSHOTS"] = folder,
            ["VERIFICATIONGLUE_ACCEPT_SNAPSHOTS"] = accept ? "1" : "",
        };
        foreach (var variable in CiVariables)
        {
            environment[variable] = "";
        }

        if (ci)
        {
            environment["CI"] = "true";
        }

        return Fixture.Run(environment, "--vg-filter", "trait:Category=Snapshots");
    }

    /// <summary>The snapshot names of the folder's verified or received files, in ordinal order.</summary>
    private static string[] Files(string folder, string kind) =>
        Directory.GetFiles(folder, "*." + kind + ".txt")
            .Select(path => Path.GetFileName(path)[..^(kind.Length + 5)])
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static string Read(string folder, string file) => File.ReadAllText(Path.Combine(folder, file));
}
