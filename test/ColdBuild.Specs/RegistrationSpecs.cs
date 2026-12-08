using System.Diagnostics;

namespace ColdBuild.Specs;

public class RegistrationSpecs
{
    [VerifyTest]
    public void Build_figures_are_per_assembly_and_compared_with_the_build_without_registration()
    {
        RegistrationBuild[] builds =
        [
            new(Registration.Off, 0, [2, 2], [10, 10]),
            new(Registration.Off, 1, [2, 2], [11, 11]),
            new(Registration.Off, 2, [2, 2], [12, 12]),
            new(Registration.Descriptors, 0, [2.5, 2.5], [15, 15]),
            new(Registration.Descriptors, 1, [2.5, 2.5], [17, 17]),
            new(Registration.Descriptors, 2, [2.5, 2.5], [45, 45]),
            new(Registration.Compact, 0, [2, 2], [13, 13]),
            new(Registration.Compact, 1, [2, 2], [14, 14]),
            new(Registration.Compact, 2, [2, 2], [13.5, 13.5]),
        ];

        var report = new RegistrationReport(2, 100, 1_100, 10, builds, Discoveries(), new Dictionary<string, string> { ["Microsoft.Testing.Platform"] = "2.5.3" }, "Machine: test.");

        var descriptors = report.BuildResults.Single(result => result.Registration == Registration.Descriptors);
        Assert.Equal(17, descriptors.CpuSecondsPerAssembly, 6);
        Assert.Equal(6, descriptors.AddedCpuSecondsPerAssembly, 6);
        Assert.Equal(17.0 / 11, descriptors.CpuRatioToOff, 6);
        Assert.Equal(2.5, descriptors.WallSecondsPerAssembly, 6);
        var compact = report.BuildResults.Single(result => result.Registration == Registration.Compact);
        Assert.Equal(2.5, compact.AddedCpuSecondsPerAssembly, 6);

        var markdown = report.ToMarkdown();
        Assert.Contains("| Registration off | 11.0 | 0.0 | 1.00 | 2.0 |", markdown, StringComparison.Ordinal);
        Assert.Contains("| Descriptors | 17.0 | 6.0 | 1.55 | 2.5 |", markdown, StringComparison.Ordinal);
        Assert.Contains("| Compact | 13.5 | 2.5 | 1.23 | 2.0 |", markdown, StringComparison.Ordinal);
        Assert.Contains("run 3 times per build", markdown, StringComparison.Ordinal);
        Assert.Contains("Machine: test.\n\nPackages: Microsoft.Testing.Platform 2.5.3.\n", markdown, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Discovery_figures_are_medians_of_summed_runs_compared_with_the_build_without_registration()
    {
        var builds = Enum.GetValues<Registration>().Select(registration => new RegistrationBuild(registration, 0, [1], [1])).ToArray();

        var report = new RegistrationReport(1, 100, 1_100, 10, builds, Discoveries(), new Dictionary<string, string>(), "");

        var descriptors = report.DiscoveryResults.Single(result => result.Registration == Registration.Descriptors);
        Assert.Equal(100, descriptors.Tests);
        Assert.Equal(1.5, descriptors.WallSeconds, 6);
        Assert.Equal(0.4, descriptors.WallSecondsOverOff, 6);
        Assert.Equal(1.2, descriptors.CpuSeconds, 6);
        Assert.Equal(0.3, descriptors.CpuSecondsOverOff, 6);
        var compact = report.DiscoveryResults.Single(result => result.Registration == Registration.Compact);
        Assert.Equal(0.2, compact.WallSecondsOverOff, 6);

        var markdown = report.ToMarkdown();
        Assert.Contains("### Discovery of 100 tests\n", markdown, StringComparison.Ordinal);
        Assert.Contains("run 3 times per build in rotating order", markdown, StringComparison.Ordinal);
        Assert.Contains("| Registration off | 0 | 1.10 | 0.00 | 0.90 | 0.00 |", markdown, StringComparison.Ordinal);
        Assert.Contains("| Descriptors | 100 | 1.50 | 0.40 | 1.20 | 0.30 |", markdown, StringComparison.Ordinal);
        Assert.Contains("| Compact | 100 | 1.30 | 0.20 | 1.00 | 0.10 |", markdown, StringComparison.Ordinal);
    }

    [VerifyTest]
    [Row(Registration.Off, 0, 0)]
    [Row(Registration.Descriptors, 3, 0)]
    [Row(Registration.Compact, 0, 3)]
    public void A_build_passes_when_every_assembly_calls_the_registry_method_of_its_shape(Registration registration, int add, int addClass)
    {
        RegistrationBenchmark.Check(registration, (add, addClass), 3);
    }

    [VerifyTest]
    [Row(Registration.Off, 3, 0)]
    [Row(Registration.Descriptors, 3, 1)]
    [Row(Registration.Descriptors, 2, 0)]
    [Row(Registration.Compact, 0, 2)]
    [Row(Registration.Compact, 3, 3)]
    public void A_build_fails_when_an_assembly_calls_the_registry_method_of_another_shape_or_none(Registration registration, int add, int addClass)
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => RegistrationBenchmark.Check(registration, (add, addClass), 3));

        Assert.StartsWith($"The {RegistrationReport.Name(registration)} build has {add} assemblies that call TestRegistry.Add", thrown.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_count_of_listed_tests_comes_from_the_discovery_summary()
    {
        const string output = "\n  Test0\n  Test1\n\nTest discovery summary: found 2 test(s) - /work/Bench.Tests0.dll (net10.0|arm64)\n  duration: 34ms\n";

        Assert.Equal(2, RegistrationBenchmark.CountListed(output));
        Assert.Equal(0, RegistrationBenchmark.CountListed("\n\nTest discovery summary: found 0 test(s) - /work/Bench.Tests0.dll (net10.0|arm64)\r\n"));
        Assert.Throws<InvalidOperationException>(() => RegistrationBenchmark.CountListed("  Test0\n"));
    }

    [VerifyTest]
    public void The_sources_use_the_real_attribute_in_place_of_the_stand_in()
    {
        var standIn = new TestSources("Bench", 12, 10).Files().ToDictionary(file => file.Path, file => file.Text);
        var real = new TestSources("Bench", 12, 10, realVerifyTest: true).Files().ToDictionary(file => file.Path, file => file.Text);

        Assert.Contains("VerifyTestAttribute.cs", standIn.Keys);
        Assert.Equal(["Order.cs", "OrderTests0.cs", "OrderTests1.cs"], real.Keys);
        Assert.StartsWith("using VerificationGlue.Fluent;\nusing VerificationGlue.Tests;\nusing static VerificationGlue.VerifySyntax;\n", real["OrderTests1.cs"], StringComparison.Ordinal);
        Assert.Equal(standIn["OrderTests1.cs"].Replace("using VerificationGlue.Fluent;\n", "using VerificationGlue.Fluent;\nusing VerificationGlue.Tests;\n", StringComparison.Ordinal), real["OrderTests1.cs"]);
    }

    [VerifyTest]
    [Row(Registration.Off, false)]
    [Row(Registration.Descriptors, true)]
    [Row(Registration.Compact, true)]
    public void Only_the_build_without_registration_leaves_out_the_registration_generator(Registration registration, bool registers)
    {
        var versions = new[] { "Microsoft.Testing.Platform", "Microsoft.Testing.Platform.MSBuild", "Microsoft.Testing.Extensions.TrxReport.Abstractions" }.ToDictionary(id => id, _ => "2.5.3");

        var project = RegistrationBenchmark.ProjectFile(registration, versions);

        Assert.Equal(registers, project.Contains("""<Analyzer Include="../../lib/VerificationGlue.Tests.Generator.dll" />""", StringComparison.Ordinal));
        Assert.Equal(registers, project.Contains($"<VerificationGlueRegistration>{registration}</VerificationGlueRegistration>", StringComparison.Ordinal));
        Assert.Contains("""<Analyzer Include="../../lib/VerificationGlue.Generator.dll" />""", project, StringComparison.Ordinal);
        Assert.Contains("""<Import Project="../../lib/VerificationGlue.Tests.props" />""", project, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Registration_is_a_run_of_its_own()
    {
        Assert.True(Program.Options.Parse(["--registration"]).Registration);
        var thrown = Assert.Throws<ArgumentException>(() => Program.Options.Parse(["--registration", "--frameworks"]));

        Assert.Equal("--writers, --frameworks, --registration, --suites and --compare are separate runs.", thrown.Message);
    }

    [VerifyTest]
    [SkipWhen<OnWindows>]
    public void Child_processor_time_grows_by_the_time_of_a_child_that_exited()
    {
        var before = ChildProcessorTime.UserSeconds();
        using (var process = Process.Start(new ProcessStartInfo("dotnet", "--version") { RedirectStandardOutput = true })!)
        {
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
        }

        Assert.True(ChildProcessorTime.UserSeconds() > before);
    }

    [VerifyTest]
    [SkipWhen<OnWindows>]
    public void A_child_that_ends_within_its_limit_gives_its_exit_code_and_output()
    {
        var run = RegistrationBenchmark.RunWithin("The echo", TimeSpan.FromMinutes(1), "/bin/sh", ["-c", "echo one; echo two >&2; exit 3"]);

        Assert.Equal(3, run.ExitCode);
        Assert.Equal("one", run.Output);
        Assert.Equal("two", run.Error);
    }

    [VerifyTest]
    [SkipWhen<OnWindows>]
    public void A_child_over_its_limit_is_stopped_and_fails_with_its_last_output()
    {
        var timer = Stopwatch.StartNew();

        var thrown = Assert.Throws<TimeoutException>(() =>
            RegistrationBenchmark.RunWithin("The stuck build", TimeSpan.FromSeconds(1), "/bin/sh", ["-c", "echo started; echo waiting >&2; sleep 60"]));

        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(30));
        Assert.StartsWith("The stuck build ran longer than 1 seconds and was stopped.", thrown.Message, StringComparison.Ordinal);
        Assert.Contains("Last lines of its error output:\nwaiting\n", thrown.Message, StringComparison.Ordinal);
        Assert.EndsWith("Last lines of its output:\nstarted", thrown.Message, StringComparison.Ordinal);
    }

    private static RegistrationDiscovery[] Discoveries() =>
    [
        new(Registration.Off, 0, 1.0, 0.8, 0),
        new(Registration.Off, 1, 1.2, 1.0, 0),
        new(Registration.Off, 2, 1.1, 0.9, 0),
        new(Registration.Descriptors, 0, 1.5, 1.2, 100),
        new(Registration.Descriptors, 1, 1.6, 1.3, 100),
        new(Registration.Descriptors, 2, 1.4, 1.1, 100),
        new(Registration.Compact, 0, 1.3, 1.0, 100),
        new(Registration.Compact, 1, 1.3, 1.0, 100),
        new(Registration.Compact, 2, 9.0, 7.0, 100),
    ];
}
