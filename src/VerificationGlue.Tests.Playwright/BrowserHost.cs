using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Playwright;
using VerificationGlue.Tests;

namespace VerificationGlue.Tests.Playwright;

/// <summary>
/// The Playwright driver and the one browser of a type that the test process shares. The assembly scope holds
/// it and disposes it after the last test.
/// </summary>
internal sealed class BrowserHost : IAsyncDisposable
{
    private readonly IPlaywright _playwright;

    private BrowserHost(IPlaywright playwright, IBrowser browser)
    {
        _playwright = playwright;
        Browser = browser;
    }

    public IBrowser Browser { get; }

    /// <summary>
    /// Starts the Playwright driver and launches the browser. When the browser is not installed, it runs
    /// <c>playwright install</c> for it and launches it again. Test processes on one machine launch and install
    /// one at a time, so a process waits while another installs.
    /// </summary>
    /// <param name="browserType"><c>chromium</c>, <c>firefox</c> or <c>webkit</c>.</param>
    /// <param name="headless">False shows the browser's window.</param>
    /// <param name="output">The output of the test that starts the browser.</param>
    public static async ValueTask<BrowserHost> StartAsync(string browserType, bool headless, ITestOutput output)
    {
        var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        try
        {
            var type = playwright[browserType];
            var options = new BrowserTypeLaunchOptions { Headless = headless };
            IBrowser browser;
            await using var installLock = await LockInstallAsync();
            try
            {
                browser = await type.LaunchAsync(options);
            }
            catch (PlaywrightException failure) when (failure.Message.Contains("Executable doesn't exist", StringComparison.Ordinal))
            {
                output.WriteLine($"Installing {browserType} with playwright install, because it is not installed.");
                var exitCode = Microsoft.Playwright.Program.Main(["install", browserType]);
                if (exitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"playwright install {browserType} exited with code {exitCode}. Run it yourself with pwsh bin/<configuration>/<framework>/playwright.ps1 install {browserType}.",
                        failure);
                }

                browser = await type.LaunchAsync(options);
            }

            output.WriteLine($"Started {browserType} {browser.Version} for the test process.");
            return new BrowserHost(playwright, browser);
        }
        catch
        {
            playwright.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Opens a lock file that one process at a time can hold. A browser launched while another process installs
    /// it starts, but each of its pages crashes.
    /// </summary>
    private static async Task<FileStream> LockInstallAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), "VerificationGlue.Tests.Playwright.install.lock");
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250));
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await Browser.CloseAsync();
        }
        finally
        {
            _playwright.Dispose();
        }
    }
}
