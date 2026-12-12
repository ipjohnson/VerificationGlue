#if FIXTURE_ENTRY_POINT
using Microsoft.Testing.Platform.Builder;

namespace Fixture;

/// <summary>
/// The entry point that Microsoft.Testing.Platform.MSBuild would generate, with two settings for the specs.
/// With <c>VG_FIXTURE_CANCEL_ON_INPUT</c> set, the run is cancelled when a line or the end of standard input
/// arrives. <see cref="TestApplicationOptions.CancellationToken"/> takes the same path as <c>--timeout</c> and
/// Ctrl+C, so the run ends with exit code 3. With <c>VG_FIXTURE_START_DELAY</c> set to a number of
/// milliseconds, the run waits that long after the platform has started its <c>--timeout</c>, as it would on
/// a busy machine.
/// </summary>
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var options = new TestApplicationOptions();
        if (Take("VG_FIXTURE_CANCEL_ON_INPUT") is not null)
        {
            var cancellation = new CancellationTokenSource();
            options.CancellationToken = cancellation.Token;
            _ = Task.Run(() =>
            {
                Console.In.ReadLine();
                cancellation.Cancel();
            });
        }

        var builder = await TestApplication.CreateBuilderAsync(args, options);
        global::VerificationGlue.Tests.Fixture.SelfRegisteredExtensions.AddSelfRegisteredExtensions(builder, args);
        using var app = await builder.BuildAsync();
        if (int.TryParse(Take("VG_FIXTURE_START_DELAY"), out var delay))
        {
            await Task.Delay(delay);
        }

        return await app.RunAsync();
    }

    /// <summary>Reads the variable and removes it, so the processes of <c>[OwnProcess]</c> tests do not inherit it.</summary>
    private static string? Take(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, null);
        return value;
    }
}
#endif
