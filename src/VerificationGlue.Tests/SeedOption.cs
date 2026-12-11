using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>
/// Registers <c>--vg-seed</c>, which sets the seed of the run, so a run replays the generated values of another run
/// that printed it. Each test's seed is the hash of the run's seed and the test's ID.
/// </summary>
internal sealed class SeedOption : ICommandLineOptionsProvider
{
    public const string OptionName = TestRun.SeedOptionName;

    public string Uid => "VerificationGlue.Tests.Seed";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests seed";

    public string Description => "Sets the seed of the generated data of the run.";

    /// <summary>The seed of <c>--vg-seed</c>, or a random seed when the option is not set.</summary>
    public static long Read(ICommandLineOptions options) =>
        options.TryGetOptionArgumentList(OptionName, out var arguments) && arguments.Length == 1 && TryParse(arguments[0], out var seed)
            ? seed
            : RandomNumberGenerator.GetInt32(int.MaxValue);

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(
            OptionName,
            "Sets the seed of the run's generated data, a whole number such as 81723. Each test's seed is the hash of the run's seed and the test's ID, " +
            "so the same seed gives each test the same [Generate] parameters and Generate.A<T>() values on any machine. A test with [Seed] keeps its own seed. " +
            "Without the option the run's seed is random, and the run prints it when a test generated data.",
            ArgumentArity.ExactlyOne,
            isHidden: false),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) =>
        TryParse(arguments[0], out _)
            ? ValidationResult.ValidTask
            : ValidationResult.InvalidTask($"The --{OptionName} value '{arguments[0]}' is not valid: it must be a whole number, such as 81723.");

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;

    private static bool TryParse(string text, out long seed) =>
        long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seed);
}
