using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>
/// Registers the hidden options that start a child process for one test with <c>[OwnProcess]</c>:
/// <c>--vg-child</c>, which names the record file, and <c>--vg-child-attempt</c>, which gives the attempt.
/// </summary>
internal sealed class ChildProcessOption : ICommandLineOptionsProvider
{
    public string Uid => "VerificationGlue.Tests.ChildProcess";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests child process";

    public string Description => "Runs one test with [OwnProcess] in a child process of the runner.";

    /// <summary>The child mode that <c>--vg-child</c> turns on, or null. The provider has validated the options.</summary>
    public static ChildMode? Read(ICommandLineOptions options)
    {
        if (!options.TryGetOptionArgumentList(ChildMode.ChildOptionName, out var path) ||
            !options.TryGetOptionArgumentList(ChildMode.FilterUidOptionName, out var uids))
        {
            return null;
        }

        var attempt = options.TryGetOptionArgumentList(ChildMode.AttemptOptionName, out var attempts) && ChildMode.TryParseAttempt(attempts[0], out var parsed)
            ? parsed
            : 1;
        return new ChildMode(path[0], uids[0], attempt);
    }

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(ChildMode.ChildOptionName, "Runs the one test that --filter-uid names and writes its result to this file. The runner passes it to a child process.", ArgumentArity.ExactlyOne, isHidden: true),
        new(ChildMode.AttemptOptionName, "The attempt of the test that the child process runs, such as '2/3'. The runner passes it to a child process.", ArgumentArity.ExactlyOne, isHidden: true),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) =>
        commandOption.Name != ChildMode.AttemptOptionName || ChildMode.TryParseAttempt(arguments[0], out _)
            ? ValidationResult.ValidTask
            : ValidationResult.InvalidTask($"The --{ChildMode.AttemptOptionName} value '{arguments[0]}' is not valid: it must be <attempt>/<max>, two whole numbers with 1 <= attempt <= max.");

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions)
    {
        if (!commandLineOptions.IsOptionSet(ChildMode.ChildOptionName))
        {
            return commandLineOptions.IsOptionSet(ChildMode.AttemptOptionName)
                ? ValidationResult.InvalidTask($"--{ChildMode.AttemptOptionName} needs --{ChildMode.ChildOptionName}.")
                : ValidationResult.ValidTask;
        }

        return commandLineOptions.TryGetOptionArgumentList(ChildMode.FilterUidOptionName, out var uids) && uids.Length == 1
            ? ValidationResult.ValidTask
            : ValidationResult.InvalidTask($"--{ChildMode.ChildOptionName} needs --{ChildMode.FilterUidOptionName} with exactly one test ID.");
    }
}
