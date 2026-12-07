using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace GenSize;

public interface IClock { DateTime Now { get; } }

public sealed class S01_Minimal
{
    [VerifyTest]
    public void Adds() { }
}

public sealed class S02_Async
{
    [VerifyTest]
    public async Task Waits(CancellationToken cancellationToken) => await Task.Delay(1, cancellationToken);
}

public sealed class S03_Rows
{
    [VerifyTest]
    [Row(1, 2, 3)]
    [Row(2, 3, 5)]
    [Row(10, 20, 30)]
    public void Adds(int a, int b, int sum) { }
}

public sealed class S04_Values
{
    [VerifyTest]
    public void Converts([Values(1, 100)] int amount, [Values("EUR", "USD")] string currency) { }
}

public sealed class S05_RowSource
{
    public static IEnumerable<(int, string)> Cases => [(1, "a"), (2, "b")];

    [VerifyTest]
    [RowSource(nameof(Cases))]
    public void Reads(int number, string text) { }
}

public sealed class S06_MockParameter
{
    [VerifyTest]
    public void Reads_the_clock([Mock] IClock clock) { }
}

public sealed class S07_Attributes
{
    [VerifyTest]
    [Trait("Category", "Slow")]
    [TimeLimit(2_000)]
    [Retry(2)]
    public void Slow() { }
}

[Row("SqlServer")]
[Row("Sqlite")]
public sealed class S08_ClassRows(string database)
{
    public string Database => database;

    [VerifyTest]
    public void Saves() { }

    [VerifyTest]
    public void Loads() { }
}

public abstract class S09_Base
{
    [VerifyTest]
    public void Inherited() { }
}

public sealed class S09_DerivedA : S09_Base { }

public sealed class S09_DerivedB : S09_Base { }

public sealed class S10_TenTests
{
    [VerifyTest] public void T01() { }
    [VerifyTest] public void T02() { }
    [VerifyTest] public void T03() { }
    [VerifyTest] public void T04() { }
    [VerifyTest] public void T05() { }
    [VerifyTest] public void T06() { }
    [VerifyTest] public void T07() { }
    [VerifyTest] public void T08() { }
    [VerifyTest] public void T09() { }
    [VerifyTest] public void T10() { }
}
