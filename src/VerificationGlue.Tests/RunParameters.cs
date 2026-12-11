using System;
using System.Collections.Generic;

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

    /// <summary>
    /// The seed of the run's generated data: the value of <c>--vg-seed</c>, or a random number chosen when the run
    /// starts. Each test's seed is the hash of this seed and the test's ID, unless <see cref="SeedAttribute"/> fixes it.
    /// A test in its own process sees the same seed.
    /// </summary>
    public static long Seed { get; internal set; } = System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue);

    /// <summary>True once a test of this process generated a value, so the run prints its seed.</summary>
    internal static bool DataGenerated { get; set; }

    /// <summary>The name of the option that sets <see cref="Seed"/>, without its leading dashes.</summary>
    internal const string SeedOptionName = "vg-seed";

    /// <summary>The name of the option that sets <see cref="Parameters"/>, without its leading dashes.</summary>
    internal const string ParameterOptionName = "test-parameter";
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
