using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>Registers <c>--vg-quarantine</c>, which names a file of tests whose failure does not fail the run.</summary>
internal sealed class QuarantineOption : ICommandLineOptionsProvider
{
    public const string OptionName = "vg-quarantine";

    public string Uid => "VerificationGlue.Tests.Quarantine";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests quarantine";

    public string Description => "Names a file of tests whose failure does not fail the run.";

    /// <summary>
    /// The full path of the quarantine list, or null when <c>--vg-quarantine</c> is not set. A relative path resolves
    /// from <paramref name="directory"/>.
    /// </summary>
    public static string? Read(ICommandLineOptions options, string directory) =>
        options.TryGetOptionArgumentList(OptionName, out var arguments) ? Path.GetFullPath(arguments[0], directory) : null;

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(
            OptionName,
            "Names a text file with one test pattern on each line, such as 'Shop.RateTests.Reads_the_sandbox_rate' or 'Shop.CheckoutTests.*', and # comments. " +
            "A test that a pattern matches runs as usual. When it fails, it is reported as skipped with the reason, and the run does not fail.",
            ArgumentArity.ExactlyOne,
            isHidden: false),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) =>
        File.Exists(arguments[0])
            ? ValidationResult.ValidTask
            : ValidationResult.InvalidTask($"--{OptionName} names {arguments[0]}, and no file is there. Create it, or leave out the option.");

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;
}
