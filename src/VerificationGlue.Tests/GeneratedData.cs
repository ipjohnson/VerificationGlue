using System;
using System.Collections.Generic;
using VerificationGlue.Data;

namespace VerificationGlue.Tests;

/// <summary>
/// Fixes the seed of the values that <c>Generate</c> calls and <c>[Generate]</c> parameters make in the test, or in
/// every test of the class or assembly, such as <c>[Seed(81723)]</c>. The narrowest attribute wins: the method's,
/// then the class's, then the assembly's. Without one, a test's seed is the hash of the run's seed and the test's ID.
/// <c>--vg-seed</c> sets the run's seed and does not change a seed that this attribute fixes.
/// </summary>
/// <param name="seed">The seed of the test's values.</param>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SeedAttribute(long seed) : Attribute
{
    /// <summary>The seed of the test's values.</summary>
    public long Seed { get; } = seed;
}

/// <summary>
/// Opens the generated data of each attempt: the scope of <see cref="Generate"/> with the attempt's seed, the language
/// of the narrowest <see cref="CultureAttribute"/> and the test's <see cref="TimeProvider"/>, and the listener that
/// collects each generated value. Every attempt of a test gets the same seed.
/// </summary>
internal static class GeneratedData
{
    /// <summary>
    /// Opens the scope and the listener of <paramref name="context"/>'s attempt on the current flow, then makes the
    /// value of each <c>[Generate(Shared = true)]</c> parameter, so every other value of its type is that one.
    /// Disposing the result closes both.
    /// </summary>
    public static IDisposable Begin(TestContext context)
    {
        SeedAttribute? seed = null;
        CultureAttribute? culture = null;
        foreach (var attribute in context.Attributes)
        {
            switch (attribute)
            {
                case SeedAttribute fixedSeed:
                    seed = fixedSeed;
                    break;
                case CultureAttribute named:
                    culture = named;
                    break;
            }
        }

        context.GenerateSeed = seed?.Seed ?? GenerateSeed.ForTest(TestRun.Seed, context.Test.Uid);
        context.GenerateSeedFixed = seed is not null;
        var scope = Generate.Scope(context.GenerateSeed, culture: culture is { Name.Length: > 0 } ? culture.Name : null, time: Clock(context));
        context.GenerateCulture = scope.Culture;
        var listener = GenerateReports.Listener;
        GenerateReports.Listener = context.Generated;
        var end = new End(scope, listener);
        try
        {
            foreach (var parameter in context.ConstructorParameters)
            {
                Share(context, parameter);
            }

            foreach (var parameter in context.Parameters)
            {
                Share(context, parameter);
            }
        }
        catch
        {
            end.Dispose();
            throw;
        }

        return end;
    }

    /// <summary>
    /// The <see cref="TimeProvider"/> that the test registers as an override with no key, such as a
    /// <c>[Fake&lt;TimeProvider&gt;] FakeTimeProvider</c> parameter, the narrowest scope's first. Null when it has none.
    /// </summary>
    private static TimeProvider? Clock(TestContext context)
    {
        var overrides = context.Scope.OverridesFromWidest();
        for (var i = overrides.Count - 1; i >= 0; i--)
        {
            if (overrides[i] is { Key: null, Instance: TimeProvider time } && overrides[i].ServiceType == typeof(TimeProvider))
            {
                return time;
            }
        }

        return null;
    }

    private static void Share(TestContext context, TestParameter parameter)
    {
        var row = parameter.IsConstructorParameter ? context.Test.ClassArguments : context.Test.Arguments;
        if (!parameter.IsGenerated || parameter.Position < row.Count || context.TryGetOverride(parameter, out _))
        {
            return;
        }

        foreach (var attribute in parameter.Attributes)
        {
            if (attribute is GenerateAttribute { Shared: true })
            {
                TestRuntime.Resolve(context, parameter);
                return;
            }
        }
    }

    private sealed class End(GenerateScope scope, IGenerateListener? listener) : IDisposable
    {
        public void Dispose()
        {
            GenerateReports.Listener = listener;
            scope.Dispose();
        }
    }
}

/// <summary>Each value that a <c>Generate</c> call or a <c>[Generate]</c> parameter of one attempt made, in order.</summary>
internal sealed class GeneratedValues : IGenerateListener
{
    private readonly List<GeneratedValue> _values = [];

    public void Generated(GeneratedValue value)
    {
        TestRun.DataGenerated = true;
        lock (_values)
        {
            _values.Add(value);
        }
    }

    /// <summary>A copy of the values made so far.</summary>
    public IReadOnlyList<GeneratedValue> Values
    {
        get
        {
            lock (_values)
            {
                return [.. _values];
            }
        }
    }
}
