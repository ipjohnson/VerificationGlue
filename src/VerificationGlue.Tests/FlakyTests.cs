using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>
/// The flaky results of part 5 of docs/design/empty-and-flaky-tests.md. A test is flaky when its result passed
/// and an earlier attempt of it in the same run failed: a <c>[Retry]</c> attempt in this process, or a process of
/// the MTP Retry extension before this one, which runs again only the tests that failed.
/// </summary>
internal sealed class FlakyTests
{
    /// <summary>The variable that the MTP Retry extension sets to the number of each process it starts, from 1.</summary>
    public const string ProcessVariable = "TESTINGPLATFORM_DOTNETTEST_ATTEMPTNUMBER";

    /// <summary>The start of the first line of a test that passed in a later process of the Retry extension.</summary>
    public const string ProcessLineStart = "Passed when --retry-failed-tests ran it again";

    /// <param name="failOnFlaky">True when <c>--vg-fail-on-flaky</c> is set.</param>
    /// <param name="process">The number of this process of the Retry extension, or 1 when the extension did not start it.</param>
    /// <param name="underDotnetTest">True when <c>dotnet test</c> started this process.</param>
    public FlakyTests(bool failOnFlaky = false, int process = 1, bool underDotnetTest = false)
    {
        FailOnFlaky = failOnFlaky;
        Process = process;
        UnderDotnetTest = underDotnetTest;
    }

    public bool FailOnFlaky { get; }

    public int Process { get; }

    public bool UnderDotnetTest { get; }

    /// <summary>The settings of this process, from the command line and <see cref="ProcessVariable"/>.</summary>
    public static FlakyTests Read(ICommandLineOptions options, Func<string, string?> variables) => new(
        options.IsOptionSet(FailOnFlakyOption.OptionName),
        int.TryParse(variables(ProcessVariable), NumberStyles.None, CultureInfo.InvariantCulture, out var process) && process > 1 ? process : 1,
        options.IsOptionSet("dotnet-test-pipe"));

    /// <summary>
    /// How <paramref name="test"/> passed after a failed attempt, such as <c>on attempt 2 of 3</c>, or null when
    /// <paramref name="outcome"/> is not a flaky result.
    /// </summary>
    public string? Passed(TestDescriptor test, TestOutcome outcome)
    {
        if (outcome.IsSuperseded || outcome.SkipReason is not null || outcome.Failures.Count > 0)
        {
            return null;
        }

        if (outcome.LastFailed is not null)
        {
            return $"on attempt {outcome.Attempt} of {test.MaxAttempts}";
        }

        return Process > 1 ? $"when --retry-failed-tests ran it again, in process {Process}" : null;
    }

    /// <summary>
    /// <paramref name="outcome"/> with the first line of a test that passed in a later process of the Retry
    /// extension, and with <see cref="TestOutcome.FailedAsFlaky"/> when <c>--vg-fail-on-flaky</c> fails it.
    /// Returns <paramref name="outcome"/> when it is not a flaky result.
    /// </summary>
    public TestOutcome Apply(TestDescriptor test, TestOutcome outcome)
    {
        if (Passed(test, outcome) is not { } passed)
        {
            return outcome;
        }

        if (Process > 1)
        {
            outcome = outcome with { Output = outcome.Output.Insert(ProcessLineStart + $", in process {Process}.\n", after: 0) };
        }

        if (!FailOnFlaky)
        {
            return outcome;
        }

        var inner = outcome.LastFailed?.Failures is { } failures ? failures.Count == 1 ? failures[0] : new TestFailuresException(failures) : null;
        return outcome with { FailedAsFlaky = new FlakyTestException("Passed " + passed + ".", inner) };
    }

    /// <summary>
    /// The warning under <c>dotnet test</c> for a test that passed on a <c>[Retry]</c> attempt, or null. The SDK
    /// counts the superseded attempt as a failed test, ipjohnson/VerificationGlue#362.
    /// </summary>
    public string? DotnetTestWarning(TestDescriptor test, TestOutcome outcome) =>
        UnderDotnetTest && outcome.FailedAsFlaky is null && outcome.LastFailed is not null && Passed(test, outcome) is { } passed
            ? $"{test.DisplayName} passed {passed}. dotnet test counts its failed attempt as a failure; the exit code does not."
            : null;
}

/// <summary>
/// The failure of a flaky test that <c>--vg-fail-on-flaky</c> fails. Its inner exception is the failure of the
/// last failed attempt, or null when that attempt ran in an earlier process of the Retry extension.
/// </summary>
internal sealed class FlakyTestException(string passed, Exception? inner)
    : Exception(passed + " --vg-fail-on-flaky fails a test that passed only after a failed attempt.", inner);

/// <summary>Registers <c>--vg-fail-on-flaky</c>, which publishes a flaky test's result as failed.</summary>
internal sealed class FailOnFlakyOption : ICommandLineOptionsProvider
{
    public const string OptionName = "vg-fail-on-flaky";

    public string Uid => "VerificationGlue.Tests.FailOnFlaky";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests fail on flaky";

    public string Description => "Fails a test that passed only after a failed attempt.";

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
