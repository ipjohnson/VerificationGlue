using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>The test run as a whole, for code that runs outside a single test.</summary>
public static class TestRun
{
    private static IReadOnlyDictionary<string, string> s_parameters = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// The values of <c>--test-parameter key=value</c>, by key, compared with ordinal case. A key given twice
    /// has its last value. The dictionary is empty when the run sets none. It is set before the first test,
    /// fixture or scope listener runs, so a shared fixture, a container bootstrap or an app's setup can read
    /// it. A test in its own process sees the same values. <see cref="TestContext.RunParameters"/> is the
    /// same dictionary.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Parameters
    {
        get => s_parameters;
        internal set => s_parameters = value;
    }
}

/// <summary>
/// Supplies a <see cref="string"/> parameter with the value of <c>--test-parameter name=value</c>. When the
/// run does not set <paramref name="name"/>, the runner tries the parameter's next source, such as its
/// default value, and a parameter that no source supplies fails the test with a message that names it.
/// </summary>
/// <param name="name">The key of the run parameter, compared with ordinal case.</param>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class RunParameterAttribute(string name) : Attribute, ITestParameterProvider
{
    /// <summary>The key of the run parameter.</summary>
    public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));

    /// <inheritdoc />
    public bool TryProvide(TestContext context, TestParameter parameter, out object? value)
    {
        if (parameter.Type != typeof(string))
        {
            throw new InvalidOperationException($"[RunParameter(\"{Name}\")] supplies only a string parameter, and '{parameter.Name}' is of type {parameter.TypeName}.");
        }

        value = context.RunParameters.TryGetValue(Name, out var text) ? text : null;
        return value is not null;
    }

    /// <summary>How the message of a parameter names this source.</summary>
    internal string Source => $"[RunParameter(\"{Name}\")] on the parameter";

    /// <summary>How the message of a parameter with no value names this source after it found no value.</summary>
    internal string NotSet => $"{Source} (the run has no --test-parameter {Name}=<value>)";
}

/// <summary>
/// Registers <c>--test-parameter key=value</c>, which passes a named value to the tests of a run, and rejects
/// an argument without <c>=</c> or with an empty key before any test runs. The option can be given more than once.
/// </summary>
internal sealed class RunParameterOption : ICommandLineOptionsProvider
{
    public const string OptionName = "test-parameter";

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
