using VerificationGlue.Tests;

namespace Fixture;

// PartitionSpecs checks that a schedule group with a limit keeps its classes in one partition, and that an
// exclusive group without a limit does not. Alone, each class of a pair hashes to a different partition of 2.

[ScheduleGroup("ledger", MaxParallel = 1)]
public partial class LedgerWriterTests
{
    [VerifyTest]
    public void Writes_a_ledger_entry()
    {
    }
}

[ScheduleGroup("ledger", MaxParallel = 1)]
public partial class LedgerAuditTests
{
    [VerifyTest]
    public void Audits_the_ledger()
    {
    }
}

[ScheduleGroup("cleanup", Exclusive = true)]
public partial class CleanupFilesTests
{
    [VerifyTest]
    public void Clears_temporary_files()
    {
    }
}

[ScheduleGroup("cleanup", Exclusive = true)]
public partial class CleanupQueuesTests
{
    [VerifyTest]
    public void Drains_the_queues()
    {
    }
}
