using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>
/// Two tests of an abstract base that two derived classes run. Each test logs "inherited ran {test} on {store} in
/// attempt {n}", and with <c>VG_FIXTURE_INHERITED_FAIL_FIRST</c> set, <see cref="Loads_an_order"/> fails its first
/// attempt in <see cref="SqlInheritedTests"/>.
/// </summary>
public abstract partial class InheritedContract
{
    private static readonly bool s_failFirst = Environment.GetEnvironmentVariable("VG_FIXTURE_INHERITED_FAIL_FIRST") is not null;

    protected abstract string Store { get; }

    [VerifyTest]
    public void Saves_an_order() => Ran(nameof(Saves_an_order));

    [VerifyTest]
    public void Loads_an_order() => Verify(!(Ran(nameof(Loads_an_order)) == 1 && s_failFirst && Store == "sql"));

    private int Ran(string test)
    {
        var line = $"inherited ran {test} on {Store} in attempt ";
        var attempt = Log.Lines.Count(logged => logged.StartsWith(line, StringComparison.Ordinal)) + 1;
        Log.Write(line + attempt);
        return attempt;
    }
}

/// <summary>Runs the tests of <see cref="InheritedContract"/> with its own <c>[LogScopes]</c>.</summary>
[LogScopes]
public partial class MemoryInheritedTests : InheritedContract
{
    protected override string Store => "memory";
}

/// <summary>Runs the tests of <see cref="InheritedContract"/> with no class attributes.</summary>
public partial class SqlInheritedTests : InheritedContract
{
    protected override string Store => "sql";
}
