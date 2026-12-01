using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>
/// Two tests that write to the console while both run. Each writes a line, waits for the other to start,
/// and then writes the rest, so their writes interleave in the process. They pass only when they run at
/// the same time, which needs more than one processor.
/// </summary>
public partial class ConsoleOutputTests
{
    private static readonly TaskCompletionSource s_first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly TaskCompletionSource s_second = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [VerifyTest]
    public Task Writes_to_the_console_first(ITestOutput output) => WriteAsync("first", s_first, s_second, output);

    [VerifyTest]
    public Task Writes_to_the_console_second(ITestOutput output) => WriteAsync("second", s_second, s_first, output);

    /// <summary>
    /// Writes from a task that does not carry the test's execution context. That line goes to the
    /// terminal and not to the test's result.
    /// </summary>
    [VerifyTest]
    public async Task Writes_from_a_flow_without_the_test()
    {
        Console.WriteLine("written by the test");
        Task outside;
        using (ExecutionContext.SuppressFlow())
        {
            outside = Task.Run(() => Console.WriteLine("written outside any test"));
        }

        await outside;
    }

    private static async Task WriteAsync(string name, TaskCompletionSource started, TaskCompletionSource partner, ITestOutput output)
    {
        Console.WriteLine($"{name} started");
        started.SetResult();
        await partner.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Console.Out.Write($"{name} saw its partner");
        Console.Out.WriteLine();
        output.WriteLine($"{name} wrote through ITestOutput");
        Console.Error.WriteLine($"{name} wrote to standard error");
        await Task.Run(() => Console.WriteLine($"{name} wrote from a pool thread"));
    }
}

/// <summary>Makes the class scope of <see cref="FileTests"/> wait for the task that writes after its test ended.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AwaitLateWriteAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope) => default;

    public async ValueTask OnDisposingAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Class && FileTests.LateWrite is { } lateWrite)
        {
            await lateWrite.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }
}

[AwaitLateWrite]
public partial class FileTests
{
    public static Task? LateWrite { get; private set; }

    /// <summary>Attaches two files of the same name, then deletes the originals before the test ends.</summary>
    [VerifyTest]
    public void Attaches_a_file(TestContext context)
    {
        var directory = Directory.CreateTempSubdirectory("vg-fixture-files-");
        try
        {
            var path = Path.Combine(directory.FullName, "receipt.txt");
            File.WriteAllText(path, "Total: 20");
            context.AddFile(path, "The printed receipt");
            File.WriteAllText(path, "Total: 30");
            context.AddFile(path);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Starts a task that waits until the test has ended, then writes to the console and calls
    /// <see cref="TestContext.AddFile"/>, and logs what <c>AddFile</c> threw.
    /// </summary>
    [VerifyTest]
    public void Adds_a_file_after_it_ended(TestContext context)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "VerificationGlue.Tests.Fixture.dll");
        LateWrite = Task.Run(async () =>
        {
            while (context.IsRunning)
            {
                await Task.Delay(10);
            }

            Console.WriteLine("written after the test ended");
            try
            {
                context.AddFile(path);
                Log.Write("AddFile after the end: no exception");
            }
            catch (Exception failure)
            {
                Log.Write($"AddFile after the end: {failure.GetType().Name}: {failure.Message}");
            }
        });
        Verify(File.Exists(path));
    }

    [VerifyTest]
    public void Adds_a_file_that_does_not_exist(TestContext context) =>
        context.AddFile(Path.Combine(AppContext.BaseDirectory, "missing.txt"));
}
