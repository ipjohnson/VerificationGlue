using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>
/// Registers <c>--test-parameter key=value</c>, which passes a named value to the tests of a run, and rejects
/// an argument without <c>=</c> or with an empty key before any test runs. The option can be given more than once.
/// </summary>
internal sealed class RunParameterOption : ICommandLineOptionsProvider
{
    public const string OptionName = TestRun.ParameterOptionName;

    public string Uid => "VerificationGlue.Tests.TestParameter";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests test parameter";

    public string Description => "Passes a named value to the tests.";

    /// <summary>The values of every <c>--test-parameter</c>, in order, so a key given twice has its last value. The provider has validated them.</summary>
    public static IReadOnlyDictionary<string, string> Read(ICommandLineOptions options)
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        if (options.TryGetOptionArgumentList(OptionName, out var arguments))
        {
            foreach (var argument in arguments)
            {
                if (TryParse(argument, out var key, out var value))
                {
                    parameters[key] = value;
                }
            }
        }

        return parameters;
    }

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(
            OptionName,
            "Passes a named value to the tests, as key=value, such as 'region=eu'. Give the option more than once, or several key=value after it. A key given twice takes the last value. " +
            "A test reads it from TestContext.RunParameters or a [RunParameter(\"key\")] parameter, and other code from TestRun.Parameters.",
            ArgumentArity.OneOrMore,
            isHidden: false),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments)
    {
        foreach (var argument in arguments)
        {
            if (!TryParse(argument, out _, out _))
            {
                return ValidationResult.InvalidTask($"The --{OptionName} value '{argument}' is not valid: it must be <key>=<value> with a key that is not empty, such as region=eu.");
            }
        }

        return ValidationResult.ValidTask;
    }

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;

    /// <summary>Splits <paramref name="text"/> at its first <c>=</c>. The key must not be empty. The value may be empty.</summary>
    internal static bool TryParse(string text, out string key, out string value)
    {
        var equals = text.IndexOf('=', StringComparison.Ordinal);
        if (equals <= 0)
        {
            key = value = "";
            return false;
        }

        key = text[..equals];
        value = text[(equals + 1)..];
        return true;
    }
}
