using System.Diagnostics;
using System.Reflection;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Validators;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace BenchmarkSpike;

/// <summary>
/// Question 2: how does a test tell a non-optimized build, and what do BenchmarkDotNet's validators do in one?
/// Run it with -c Debug and -c Release.
/// </summary>
[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
public class DebugTests
{
    [VerifyTest]
    public void Reads_DebuggableAttribute(ITestOutput output)
    {
        using var results = new Results(output, "debug-attribute");
        foreach (var assembly in new[] { typeof(ParserBenchmarks).Assembly, typeof(VerificationGlue.Fluent.ShouldExtensions).Assembly, typeof(BenchmarkDotNet.Running.BenchmarkRunner).Assembly, typeof(object).Assembly })
        {
            var attribute = assembly.GetCustomAttribute<DebuggableAttribute>();
            results.Line($"{assembly.GetName().Name}: DebuggableAttribute {(attribute is null ? "absent" : $"IsJITOptimizerDisabled {attribute.IsJITOptimizerDisabled}, IsJITTrackingEnabled {attribute.IsJITTrackingEnabled}, modes {attribute.DebuggingFlags}")}");
        }

        results.Line($"Debugger.IsAttached {Debugger.IsAttached}");
        results.Line($"RuntimeFeature.IsDynamicCodeSupported {System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported}");
        typeof(ParserBenchmarks).Assembly.Should().NotBeNull();
    }

    /// <summary>The mandatory validators only, as <see cref="ManualConfig.CreateEmpty"/> gives.</summary>
    [VerifyTest]
    [Row("mandatory")]
    [Row("fail-on-error")]
    [Row("default-config")]
    [Row("disable-optimizations-validator")]
    public void Runs_with_validators(string validators, ITestOutput output)
    {
        using var results = new Results(output, $"debug-validators-{validators}");
        var config = Bdn.Config(Bdn.Named("test5"), Bdn.Toolchain("emit"), new MemoryLogger(), []);
        IConfig run = validators switch
        {
            "mandatory" => config,
            "fail-on-error" => config.AddValidator(JitOptimizationsValidator.FailOnError),
            "default-config" => ManualConfig.Union(DefaultConfig.Instance, config),
            "disable-optimizations-validator" => config.WithOptions(ConfigOptions.DisableOptimizationsValidator),
            _ => throw new ArgumentOutOfRangeException(nameof(validators)),
        };

        var summary = Bdn.Run<ParserBenchmarks>(results, run);

        results.Line($"HostEnvironmentInfo.Configuration {summary.HostEnvironmentInfo.Configuration}, HasAttachedDebugger {summary.HostEnvironmentInfo.HasAttachedDebugger}");
        foreach (var report in summary.Reports)
        {
            results.Line($"  {report.BenchmarkCase.Descriptor.WorkloadMethod.Name}: Success {report.Success}, mean {report.ResultStatistics?.Mean:F2} ns, allocated {report.GcStats.GetBytesAllocatedPerOperation(report.BenchmarkCase)} B/op");
        }

        summary.Should().NotBeNull();
    }
}
