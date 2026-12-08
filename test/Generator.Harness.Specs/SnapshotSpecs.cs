using VerificationGlue.Generators.Testing;

namespace Generator.Harness.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

public class SnapshotSpecs
{
    [VerifyTest]
    public void Mismatch_writes_the_received_file_and_shows_the_lines_that_differ()
    {
        // Accepting snapshots would overwrite this spec's verified file.
        if (Environment.GetEnvironmentVariable(Snapshot.AcceptVariable) == "1")
        {
            return;
        }

        var stem = Path.Combine(ProjectDirectory(), "Snapshots", $"{nameof(SnapshotSpecs)}.{nameof(Mismatch_writes_the_received_file_and_shows_the_lines_that_differ)}");
        var received = stem + ".received.txt";
        try
        {
            var error = Assert.Throws<SnapshotMismatchException>(() =>
                Snapshot.Match(typeof(SnapshotSpecs), nameof(Mismatch_writes_the_received_file_and_shows_the_lines_that_differ), "first\nchanged\n"));

            Assert.Contains("the received text differs from the verified file", error.Message, StringComparison.Ordinal);
            Assert.Contains("verified: " + stem + ".verified.txt", error.Message, StringComparison.Ordinal);
            Assert.Contains("received: " + received, error.Message, StringComparison.Ordinal);
            Assert.Contains("\n    @@ -1,2 +1,2 @@\n      first\n    - second\n    + changed\n", error.Message, StringComparison.Ordinal);
            Assert.Equal("first\nchanged\n", File.ReadAllText(received));
        }
        finally
        {
            File.Delete(received);
        }
    }

    [VerifyTest]
    public void Match_ignores_carriage_returns()
    {
        Snapshot.Match(typeof(SnapshotSpecs), nameof(Match_ignores_carriage_returns), "first\r\nsecond\r\n");
    }

    private static string ProjectDirectory() =>
        typeof(SnapshotSpecs).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == Snapshot.ProjectDirectoryKey).Value!;
}
