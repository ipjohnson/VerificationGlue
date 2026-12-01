using System.Globalization;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Two tests for CultureSpecs that each wait for the other to start, then log
/// "culture {test} {culture}/{ui culture} met={true or false}". Only the first has <c>[Culture]</c>. On one
/// processor the default group runs one test at a time, so neither waits.
/// </summary>
public partial class CultureTests
{
    private static readonly TaskCompletionSource s_french = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly TaskCompletionSource s_plain = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [VerifyTest]
    [Culture("fr-FR")]
    public Task Formats_in_french() => MeetAsync(nameof(Formats_in_french), s_french, s_plain);

    [VerifyTest]
    public Task Formats_in_the_process_culture() => MeetAsync(nameof(Formats_in_the_process_culture), s_plain, s_french);

    private static async Task MeetAsync(string test, TaskCompletionSource mine, TaskCompletionSource partner)
    {
        mine.SetResult();
        var met = Environment.ProcessorCount > 1 &&
            await Task.WhenAny(partner.Task, Task.Delay(TimeSpan.FromSeconds(30))) == partner.Task;
        Log.Write($"culture {test} {CultureInfo.CurrentCulture.Name}/{CultureInfo.CurrentUICulture.Name} met={met}");
    }
}
