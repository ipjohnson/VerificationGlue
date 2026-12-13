using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using VerificationGlue.Tests;

namespace VerificationGlue.Tests.Benchmarks;

/// <summary>
/// Makes a method a test that runs the BenchmarkDotNet class <typeparamref name="T"/> and takes its results as
/// parameters. A <see cref="BenchmarkResult"/> parameter binds to the <c>[Benchmark]</c> method whose name equals
/// the parameter's name, ignoring case, so <c>parse</c> binds to <c>Parse</c>. A <see cref="BenchmarkRun"/>
/// parameter binds to the whole run. <typeparamref name="T"/> runs once for each set of methods, job and
/// <see cref="RunNonOptimized"/> in a test session, and every test with the same set shares the run.
/// </summary>
/// <remarks>
/// The tests run in the exclusive schedule group <c>benchmarks</c>, one at a time, with no other test beside them.
/// The run uses BenchmarkDotNet's in-process emit toolchain. A non-optimized build skips the test unless
/// <see cref="RunNonOptimized"/> is true, and a Native AOT binary always skips it.
/// </remarks>
/// <typeparam name="T">The BenchmarkDotNet class, whose <c>[Benchmark]</c> methods run.</typeparam>
[AttributeUsage(AttributeTargets.Method)]
[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
public sealed class BenchmarkTestAttribute<T> : Attribute, ITestAttribute, ITestMiddleware, ITestParameterProvider
    where T : class
{
    private BenchmarkRun? _run;

    /// <summary>Runs the <c>[Benchmark]</c> methods of <typeparamref name="T"/> that <paramref name="methods"/> names.</summary>
    /// <param name="methods">The names of the <c>[Benchmark]</c> methods to run. None runs every one.</param>
    public BenchmarkTestAttribute(params string[] methods)
    {
        ArgumentNullException.ThrowIfNull(methods);
        Methods = [.. methods];
    }

    /// <summary>The names of the <c>[Benchmark]</c> methods that run. An empty list runs every one.</summary>
    public IReadOnlyList<string> Methods { get; }

    /// <summary>The BenchmarkDotNet job of the run. The default is <see cref="BenchmarkJob.Test"/>.</summary>
    public BenchmarkJob Job { get; set; }

    /// <summary>
    /// True runs the test in a non-optimized build, such as a Debug build, where it skips by default. The numbers of
    /// such a run are not those of an optimized build.
    /// </summary>
    public bool RunNonOptimized { get; set; }

    /// <summary>
    /// Skips the test in a Native AOT binary and in a non-optimized build. Otherwise it checks the filter and the
    /// <see cref="BenchmarkResult"/> parameters, gets the run of this test's methods or starts it, writes
    /// BenchmarkDotNet's report to the test's output, attaches the report and the log, and runs the test.
    /// </summary>
    /// <inheritdoc/>
    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        _run = await BenchmarkSession.GetRunAsync(context, typeof(T), Methods, Job, RunNonOptimized);
        await next();
    }

    /// <inheritdoc/>
    public bool TryProvide(TestContext context, TestParameter parameter, out object? value)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        value = _run is null || parameter.IsConstructorParameter ? null
            : parameter.Type == typeof(BenchmarkRun) ? _run
            : parameter.Type == typeof(BenchmarkResult) ? _run.Find(parameter.Name)
            : null;
        return value is not null;
    }
}

/// <summary>The BenchmarkDotNet job that a <see cref="BenchmarkTestAttribute{T}"/> runs.</summary>
public enum BenchmarkJob
{
    /// <summary>One warmup iteration and 15 iterations of 50 ms each, the shortest job that gives a statistical test enough iterations.</summary>
    Test,

    /// <summary>BenchmarkDotNet's <c>Job.ShortRun</c>: 3 iterations, which take longer than <see cref="Test"/>.</summary>
    Short,

    /// <summary>BenchmarkDotNet's <c>Job.Default</c>, which takes minutes for a few methods.</summary>
    Default,
}
