using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Tests for RunParameterSpecs, which runs them with and without <c>--test-parameter</c>. They are explicit,
/// because <see cref="Takes_the_region"/> fails without one, so a run with no filter leaves them out. Each
/// logs what it read, so the specs can compare the runner's process with a child process.
/// </summary>
[Explicit]
[Trait("Feature", "RunParameters")]
[LogRunParameters]
public partial class RunParameterTests
{
    [VerifyTest]
    public void Reads_the_run_parameters(TestContext context) =>
        Log.Write($"test reads region={Read(context.RunParameters, "region")} db={Read(context.RunParameters, "db")} " +
                  $"count={context.RunParameters.Count} accessor region={Read(TestRun.Parameters, "region")}");

    [VerifyTest]
    public void Takes_the_region([RunParameter("region")] string region) => Log.Write($"Takes_the_region got {region}");

    [VerifyTest]
    public void Takes_the_region_or_its_default([RunParameter("region")] string region = "us") => Log.Write($"Takes_the_region_or_its_default got {region}");

    [VerifyTest]
    public void Takes_a_number([RunParameter("region")] int region) => Log.Write($"Takes_a_number got {region}");

    [VerifyTest]
    [SkipWhen<RegionIsSet>]
    public void Skips_when_the_region_is_set() => Log.Write("Skips_when_the_region_is_set ran");

    [VerifyTest]
    [SkipWhen<Not<RegionIsSet>>]
    public void Skips_unless_the_region_is_set() => Log.Write("Skips_unless_the_region_is_set ran");

    [VerifyTest]
    [SkipWhen<RegionIsEu>]
    public void Skips_when_the_region_is_eu() => Log.Write("Skips_when_the_region_is_eu ran");

    [VerifyTest]
    [OwnProcess]
    public void Reads_the_run_parameters_in_its_own_process(TestContext context, [RunParameter("region")] string region = "none")
    {
        Log.Write($"own process {Environment.ProcessId} reads region={Read(context.RunParameters, "region")} db={Read(context.RunParameters, "db")} " +
                  $"count={context.RunParameters.Count} attribute={region}");
        Skip.When<RegionIsEu>();
        Log.Write("own process did not skip");
    }

    internal static string Read(IReadOnlyDictionary<string, string> parameters, string key) =>
        parameters.TryGetValue(key, out var value) ? "'" + value + "'" : "unset";
}

public sealed class RegionIsSet() : RunParameterCondition("region");

public sealed class RegionIsEu() : RunParameterCondition("region", "eu");

/// <summary>Logs the region that <see cref="TestRun.Parameters"/> holds when a class scope starts, where no test runs.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class LogRunParametersAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Class)
        {
            Log.Write($"class scope in process {Environment.ProcessId} reads region={RunParameterTests.Read(TestRun.Parameters, "region")} " +
                      $"with {(TestContext.Current is null ? "no test" : "a test")}");
        }

        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope) => default;
}
