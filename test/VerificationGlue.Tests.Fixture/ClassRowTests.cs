using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>
/// Two class rows and two tests. Each test logs "class row ran {test} on {database} in attempt {n}", and with
/// <c>VG_FIXTURE_CLASS_ROW_FAIL_FIRST</c> set, <see cref="Loads_an_order"/> fails its first attempt on Postgres.
/// </summary>
[Row("SqlServer")]
[Row("Postgres")]
[LogScopes]
public partial class ClassRowTests(string database)
{
    private static readonly bool s_failFirst = Environment.GetEnvironmentVariable("VG_FIXTURE_CLASS_ROW_FAIL_FIRST") is not null;

    [VerifyTest]
    public void Saves_an_order() => Ran(nameof(Saves_an_order));

    [VerifyTest]
    public void Loads_an_order() => Verify(!(Ran(nameof(Loads_an_order)) == 1 && s_failFirst && database == "Postgres"));

    private int Ran(string test)
    {
        var line = $"class row ran {test} on {database} in attempt ";
        var attempt = Log.Lines.Count(logged => logged.StartsWith(line, StringComparison.Ordinal)) + 1;
        Log.Write(line + attempt);
        return attempt;
    }
}
