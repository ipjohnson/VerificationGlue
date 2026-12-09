using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Threading;

namespace VerificationGlue.Data;

/// <summary>The entry point of generated data.</summary>
public static class Generate
{
    internal const string SeedVariable = "VG_DATA_SEED";

    private static readonly AsyncLocal<GenerateScope?> s_current = new();

    private static readonly Lazy<GenerateScope> s_process = new(
        () => new GenerateScope(ProcessSeed(Environment.GetEnvironmentVariable(SeedVariable)), previous: null));

    /// <summary>
    /// Sets the seed of every value generated in this flow until the scope is disposed. A test that opens a scope
    /// with the same seed gets the same values in every run and on every operating system. Under
    /// VerificationGlue.Tests the runner opens one for each attempt of a test.
    /// </summary>
    /// <example><c>using var scope = Generate.Scope(81723);</c></example>
    public static GenerateScope Scope(long seed)
    {
        var scope = new GenerateScope(seed, s_current.Value);
        s_current.Value = scope;
        return scope;
    }

    /// <summary>
    /// The seed of the scope open in this flow. With no scope it is the seed of the process: the value of
    /// <c>VG_DATA_SEED</c> when it is set, or a random number chosen once.
    /// </summary>
    /// <exception cref="InvalidOperationException"><c>VG_DATA_SEED</c> is set to something other than a whole number.</exception>
    public static long CurrentSeed => Current.Seed;

    internal static GenerateScope Current => s_current.Value ?? s_process.Value;

    internal static void Restore(GenerateScope? previous) => s_current.Value = previous;

    /// <summary>The seed of the process: <paramref name="variable"/> when it is set, or a random number.</summary>
    internal static long ProcessSeed(string? variable)
    {
        if (string.IsNullOrWhiteSpace(variable))
        {
            return RandomNumberGenerator.GetInt32(int.MaxValue);
        }

        if (long.TryParse(variable.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seed))
        {
            return seed;
        }

        throw new InvalidOperationException($"{SeedVariable} is '{variable}', which is not a whole number. Set it to a seed such as 81723, or unset it for a random seed.");
    }
}
