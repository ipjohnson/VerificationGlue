using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>
/// Registers <c>--vg-max-parallel</c>, which caps how many tests run at once for one run, and rejects a
/// value that is not a whole number of 1 or more before any test runs.
/// </summary>
internal sealed class MaxParallelOption : ICommandLineOptionsProvider
{
    public const string OptionName = "vg-max-parallel";

    public string Uid => "VerificationGlue.Tests.MaxParallel";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests max parallel";

    public string Description => "Caps how many tests run at once.";

    /// <summary>The value of <c>--vg-max-parallel</c>, or 0 when it is not set. The provider has validated it.</summary>
    public static int Read(ICommandLineOptions options) =>
        options.TryGetOptionArgumentList(OptionName, out var arguments) && TryParse(arguments[0], out var value) ? value : 0;

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(
            OptionName,
            "Runs at most this many tests at once, across every schedule group. A group whose MaxParallel is lower keeps its own limit. " +
            "1 runs every test one at a time. Resources, [RunAfter] and exclusive groups still apply.",
            ArgumentArity.ExactlyOne,
            isHidden: false),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) =>
        TryParse(arguments[0], out _)
            ? ValidationResult.ValidTask
            : ValidationResult.InvalidTask($"The --{OptionName} value '{arguments[0]}' is not a whole number of 1 or more.");

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;

    private static bool TryParse(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 1;
}
