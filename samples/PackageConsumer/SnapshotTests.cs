using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace PackageConsumer;

// The verified files are in Snapshots/, one for each row. The Native AOT binary finds the folder
// through the project directory that the package's build targets record.
public partial class SnapshotTests
{
    [VerifyTest]
    [Row("pen", 2)]
    [Row("ink", 1)]
    public void Receipt(string item, int qty) =>
        VerifySnapshot($"{qty} x {item}\norder {Guid.NewGuid()}", options => options.ScrubGuids());
}
