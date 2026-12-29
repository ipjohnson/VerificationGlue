using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Runs in the runner's process around each child process of a test with <see cref="OwnProcessAttribute"/>.
/// An attribute that implements it, on the assembly, the class or the method, runs for each child of the
/// tests it applies to, so once for each attempt under <see cref="RetryAttribute"/> or <see cref="RepeatAttribute"/>.
/// Middleware from the assembly runs outside middleware from the class, which runs outside middleware from
/// the method. A test without <see cref="OwnProcessAttribute"/> does not run it.
/// </summary>
public interface IOwnProcessMiddleware
{
    /// <summary>Starts the child process by calling <paramref name="next"/>.</summary>
    /// <param name="context">The child process that is about to start.</param>
    /// <param name="next">
    /// Starts the child with <see cref="OwnProcessContext.Environment"/> and <see cref="OwnProcessContext.WorkingDirectory"/>,
    /// and returns after the child exits, also after a crash, a timeout or a cancelled run. It does not throw for a failure of the test.
    /// </param>
    ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next);
}

/// <summary>One child process of a test with <see cref="OwnProcessAttribute"/>, as each <see cref="IOwnProcessMiddleware"/> sees it.</summary>
public sealed class OwnProcessContext
{
    internal OwnProcessContext(TestDescriptor test, int attempt, ITestOutput output, IDictionary<string, string?> environment, string workingDirectory, CancellationToken cancellationToken)
    {
        Uid = test.Uid;
        DisplayName = test.DisplayName;
        Attempt = attempt;
        MaxAttempts = test.MaxAttempts;
        Output = output;
        Environment = environment;
        WorkingDirectory = workingDirectory;
        CancellationToken = cancellationToken;
    }

    /// <summary>The stable test ID.</summary>
    public string Uid { get; }

    /// <summary>The name a test explorer shows.</summary>
    public string DisplayName { get; }

    /// <summary>The number of the attempt that the child runs, from 1.</summary>
    public int Attempt { get; }

    /// <summary>The most attempts the test can have: 1 without <see cref="RetryAttribute"/> or <see cref="RepeatAttribute"/>.</summary>
    public int MaxAttempts { get; }

    /// <summary>The test's output. A line written to it appears in the test's result.</summary>
    public ITestOutput Output { get; }

    /// <summary>
    /// The environment variables the child starts with. It holds the variables that the runner had when the
    /// run started. A change applies only to this child. A null value removes the variable from the child.
    /// The names ignore case on Windows.
    /// </summary>
    public IDictionary<string, string?> Environment { get; }

    /// <summary>The directory the test runs in. It starts as the test project's output directory. The child reads the test's data sources in the output directory, whatever this is.</summary>
    public string WorkingDirectory { get; set; }

    /// <summary>Cancelled when the run is cancelled. No time limit applies to middleware.</summary>
    public CancellationToken CancellationToken { get; }
}
