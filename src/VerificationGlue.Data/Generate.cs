using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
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
    /// A value of <typeparamref name="T"/> from its plan. Each value has its own stream of the current scope, keyed by
    /// the type and by how many values of the type the scope gave before.
    /// </summary>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>var order = Generate.A&lt;Order&gt;();</c></example>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan.</exception>
    public static T A<T>([CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var plan = PlanFor<T>($"Generate.A<{TypeNames.CSharp(typeof(T))}>()", file, line);
        return plan.Create(Start<T>(instance: null));
    }

    /// <summary>
    /// <paramref name="count"/> values of <typeparamref name="T"/> from its plan. They are the values that as many
    /// calls of <see cref="A{T}"/> would give.
    /// </summary>
    /// <param name="count">How many values to make.</param>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>var orders = Generate.Many&lt;Order&gt;(3);</c></example>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan.</exception>
    public static List<T> Many<T>(int count, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var plan = PlanFor<T>($"Generate.Many<{TypeNames.CSharp(typeof(T))}>({count})", file, line);
        var values = new List<T>(count);
        for (var i = 0; i < count; i++)
        {
            values.Add(plan.Create(Start<T>(instance: null)));
        }

        return values;
    }

    /// <summary>
    /// Fills the settable members of <paramref name="instance"/>, which the caller made, from the plan of the static
    /// type <typeparamref name="T"/>. The type that <c>GetType()</c> gives is not read. It draws from a stream of
    /// its own, as <see cref="A{T}"/> does.
    /// </summary>
    /// <param name="instance">The value to fill.</param>
    /// <param name="file">The file of the call, for the failure record. The compiler sets it.</param>
    /// <param name="line">The line of the call, for the failure record. The compiler sets it.</param>
    /// <example><c>var order = new Order(customer); Generate.Populate(order);</c></example>
    /// <exception cref="InvalidOperationException"><typeparamref name="T"/> has no plan.</exception>
    public static void Populate<T>(T instance, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(instance);
        var plan = PlanFor<T>($"Generate.Populate<{TypeNames.CSharp(typeof(T))}>()", file, line);
        plan.Populate(instance, Start<T>(instance));
    }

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

    private static GeneratePlan<T> PlanFor<T>(string call, string file, int line)
    {
        if (Plans<T>.Instance is { } plan)
        {
            return plan;
        }

        var at = file.Length == 0 ? "" : $" at {Path.GetFileName(file)}:{line.ToString(CultureInfo.InvariantCulture)}";
        throw Plans.Missing(typeof(T), call + at);
    }

    private static GenerateContext Start<T>(object? instance)
    {
        var scope = Current;
        return GenerateContext.Start(scope.NextSource(TypeOf<T>.Key), TypeOf<T>.Root, instance, scope);
    }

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
