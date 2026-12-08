using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>Registers <c>--vg-fail-on-flaky</c>, which publishes a flaky test's result as failed.</summary>
internal sealed class FailOnFlakyOption : ICommandLineOptionsProvider
{
    public const string OptionName = "vg-fail-on-flaky";

    public string Uid => "VerificationGlue.Tests.FailOnFlaky";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests fail on flaky";

    public string Description => "Fails a test that passed only after a failed attempt.";

    /// <summary>The flaky settings of this process, from the command line and <see cref="FlakyTests.ProcessVariable"/>.</summary>
    public static FlakyTests Read(ICommandLineOptions options, Func<string, string?> variables) => new(
        options.IsOptionSet(OptionName),
        int.TryParse(variables(FlakyTests.ProcessVariable), NumberStyles.None, CultureInfo.InvariantCulture, out var process) && process > 1 ? process : 1,
        options.IsOptionSet("dotnet-test-pipe"));

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(
            OptionName,
            "Fails a test that passed only after a failed attempt: a [Retry] attempt in this process, or a process of --retry-failed-tests before this one. " +
            "Its failure is FlakyTestException, with the failure of the last failed attempt inside it.",
            ArgumentArity.Zero,
            isHidden: false),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) => ValidationResult.ValidTask;

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;
}
