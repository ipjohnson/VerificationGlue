using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>
/// Registers <c>--show-failure</c>, which prints the failure record of one test from the results directory of
/// the last run, in full and with the limits of the JSON file, and runs no test.
/// </summary>
internal sealed class ShowFailureOption : ICommandLineOptionsProvider
{
    public const string OptionName = "show-failure";

    public string Uid => "VerificationGlue.Tests.ShowFailure";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests show failure";

    public string Description => "Prints the failure record of one test from the last run.";

    /// <summary>The test ID that <c>--show-failure</c> names, or null when it is not set.</summary>
    public static string? Read(ICommandLineOptions options) =>
        options.TryGetOptionArgumentList(OptionName, out var arguments) ? arguments[0] : null;

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(
            OptionName,
            "Prints the failure record of the test with this ID from failures/<test ID>.json under the results directory, with the limits of the JSON file, " +
            "and runs no test. The rerun and hint lines of a failed test's record give the ID. Pass the same --results-directory as the run that failed.",
            ArgumentArity.ExactlyOne,
            isHidden: false),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) =>
        string.IsNullOrWhiteSpace(arguments[0])
            ? ValidationResult.InvalidTask($"--{OptionName} needs the ID of a test.")
            : ValidationResult.ValidTask;

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;
}
