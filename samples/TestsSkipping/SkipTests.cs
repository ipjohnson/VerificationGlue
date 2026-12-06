using TestsSkippingConditions;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsSkipping;

public partial class BodyTests
{
    #region skip-in-a-body
    [VerifyTest]
    public void Reads_the_sandbox_catalog()
    {
        var url = Environment.GetEnvironmentVariable("CATALOG_SANDBOX_URL");
        Skip.Unless(url is not null, "Set CATALOG_SANDBOX_URL to run the catalog tests.");
        url.Length.Should().BeGreaterThan(0);
    }
    #endregion

    #region skip-when-of-a-condition-in-a-body
    [VerifyTest]
    public void Writes_a_unix_path()
    {
        Skip.When<OnWindows>("Windows paths use backslashes.");
        Path.Combine("a", "b").Should().Be("a/b");
    }
    #endregion
}

public partial class AttributeTests
{
    #region skip-attribute
    [VerifyTest]
    [Skip("Gift cards are not supported yet.")]
    public void Pays_with_a_gift_card()
    {
    }
    #endregion

    #region skip-when-shipped
    [VerifyTest]
    [SkipWhen<OnWindows>("The fixture cancels the run with SIGINT.")]
    public void Cancels_the_run()
    {
    }

    [VerifyTest]
    [SkipWhen<NativeAot>]
    public void Compiles_an_expression() => System.Linq.Expressions.Expression.Lambda<Func<int>>(System.Linq.Expressions.Expression.Constant(1)).Compile()().Should().Be(1);
    #endregion
}

#region skip-when-static-members
public sealed class SlowDisk
{
    public static bool Skip => Environment.GetEnvironmentVariable("SLOW_DISK") == "1";
}

[SkipWhen<SlowDisk>]
public partial class ImportTests
{
    [VerifyTest]
    public void Imports_a_large_file() => new string('x', 1000).Length.Should().Be(1000);

    [VerifyTest]
    public void Imports_many_small_files() => Enumerable.Range(0, 100).Count().Should().Be(100);
}
#endregion

#region skip-when-interface
public sealed class SandboxOffline : ISkipCondition
{
    public bool Skip(TestContext context) => Environment.GetEnvironmentVariable("SANDBOX_OFFLINE") == "1";

    public string Description(TestContext context) => $"{context.DisplayName} needs the payment sandbox, which is offline.";
}

public partial class SandboxTests
{
    [VerifyTest]
    [SkipWhen<SandboxOffline>]
    public void Charges_a_card()
    {
    }

    [VerifyTest]
    public void Refunds_a_card()
    {
        Skip.When<SandboxOffline>();
    }
}
#endregion

#region skip-when-not
public sealed class HasDockerHost() : EnvironmentVariableCondition("DOCKER_HOST");

public partial class ContainerTests
{
    [VerifyTest]
    [SkipWhen<Not<HasDockerHost>>]
    public void Pulls_an_image()
    {
    }
}
#endregion

#region skip-when-ci
public sealed class OnCi() : EnvironmentVariableCondition("CI", "true");

public partial class LocalTests
{
    [VerifyTest]
    [SkipWhen<OnCi>("CI has no display.")]
    public void Opens_the_report_in_a_browser()
    {
    }
}
#endregion

#region skip-when-shared
public partial class ReportTests
{
    [VerifyTest]
    [SkipWhen<Nightly>]
    public void Renders_the_summary()
    {
    }

    [VerifyTest]
    [SkipWhen<Not<Nightly>>("The full report runs only in the nightly build.")]
    public void Renders_every_page()
    {
    }
}
#endregion

#region skip-when-takes-the-context
public sealed class MarkedSlow
{
    public static bool Skip(TestContext context) =>
        Environment.GetEnvironmentVariable("SKIP_SLOW") == "1" && context.DisplayName.EndsWith("_slowly", StringComparison.Ordinal);
}

public partial class ExportTests
{
    [VerifyTest]
    [SkipWhen<MarkedSlow>]
    public void Exports_every_order_slowly()
    {
    }
}
#endregion

#region skip-when-derived-attribute
public sealed class NotOnWindowsAttribute() : SkipWhenAttribute<OnWindows>("The test needs a POSIX file system.");

public partial class FileTests
{
    [VerifyTest]
    [NotOnWindows]
    public void Sets_the_executable_bit()
    {
    }
}
#endregion
