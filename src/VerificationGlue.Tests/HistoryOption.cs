using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>Registers <c>--vg-history</c>, which keeps the result of each test across runs in a file of the directory it names.</summary>
internal sealed class HistoryOption : ICommandLineOptionsProvider
{
    public const string OptionName = "vg-history";

    public string Uid => "VerificationGlue.Tests.History";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests history";

    public string Description => "Keeps the result of each test across runs.";

    /// <summary>
    /// The history of this run, or null when <c>--vg-history</c> is not set or an IDE runs the tests in server mode.
    /// <c>dotnet test</c> starts the test app with <c>--server dotnettestcli</c> and <c>--dotnet-test-pipe</c>, and gets a history.
    /// A relative path resolves from <paramref name="directory"/>.
    /// </summary>
    public static RunHistory? Read(ICommandLineOptions options, Func<string, string?> variables, string directory) =>
        options.TryGetOptionArgumentList(OptionName, out var arguments) && (!options.IsOptionSet("server") || options.IsOptionSet("dotnet-test-pipe"))
            ? new RunHistory(Path.GetFullPath(arguments[0], directory), RunHistory.ReadCommit(variables))
            : null;

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(
            OptionName,
            "Adds the result of each test to <directory>/<assembly>.<framework>.json when the run ends, and keeps the last 100 runs: " +
            ". passed, f flaky, F failed, s skipped, - did not run. A flaky test's FLAKY line then says how often it was flaky. " +
            "Under dotnet test, write --vg-history=<directory>.",
            ArgumentArity.ExactlyOne,
            isHidden: false),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) =>
        string.IsNullOrWhiteSpace(arguments[0])
            ? ValidationResult.InvalidTask($"--{OptionName} needs a directory.")
            : ValidationResult.ValidTask;

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;
}
