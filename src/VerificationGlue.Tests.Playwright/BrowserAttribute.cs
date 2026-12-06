using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Playwright;
using VerificationGlue.Tests;

namespace VerificationGlue.Tests.Playwright;

/// <summary>
/// Gives each test it applies to a Playwright <see cref="IPage"/>, <see cref="IBrowserContext"/> and
/// <see cref="IBrowser"/> as parameters. The page's base address is the address of the test's app, which
/// must run on Kestrel. One browser starts for the test process, when the first test that takes one of these
/// parameters starts, and closes after the last test. Each test gets a browser context of its own, with
/// tracing on. A test that fails keeps the trace and a screenshot of the page as files on its result. A test
/// that passes keeps nothing.
/// </summary>
/// <remarks>
/// Put it on the assembly, a class or a method. The narrowest one applies. When the browser is not installed,
/// the first test installs it with <c>playwright install</c> and writes that to its output.
/// </remarks>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class BrowserAttribute : Attribute, ITestMiddleware, ITestScopeListener, ITestParameterProvider
{
    private TestContext? _test;
    private BrowserHost? _host;
    private IBrowserContext? _context;
    private IPage? _page;

    /// <summary>Runs Chromium.</summary>
    public BrowserAttribute()
        : this(Microsoft.Playwright.BrowserType.Chromium)
    {
    }

    /// <summary>Runs the browser that <paramref name="browserType"/> names.</summary>
    /// <param name="browserType"><c>chromium</c>, <c>firefox</c> or <c>webkit</c>, as <see cref="Microsoft.Playwright.BrowserType"/> names them.</param>
    public BrowserAttribute(string browserType)
    {
        ArgumentException.ThrowIfNullOrEmpty(browserType);
        BrowserType = browserType;
    }

    /// <summary><c>chromium</c>, <c>firefox</c> or <c>webkit</c>.</summary>
    public string BrowserType { get; }

    /// <summary>False shows the browser's window. The default is true.</summary>
    public bool Headless { get; set; } = true;

    /// <summary>
    /// Starts the browser for the process if no test has started it, then opens a context whose base address is
    /// the app's address, starts its tracing and opens a page. A test that takes none of the parameters opens nothing.
    /// </summary>
    /// <inheritdoc/>
    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (!ReferenceEquals(Narrowest(context.Attributes), this) || !TakesBrowser(context))
        {
            await next();
            return;
        }

        var address = AppAddress(context);
        _test = context;
        var assembly = context.Scope;
        while (assembly.Parent is { } parent)
        {
            assembly = parent;
        }

        var browserType = BrowserType;
        var headless = Headless;
        _host = await assembly.GetOrStartAsync<BrowserHost>(
            browserType + (headless ? "" : ":headed"),
            owner => BrowserHost.StartAsync(browserType, headless, owner.Output));
        _context = await _host.Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = address });
        await _context.Tracing.StartAsync(new TracingStartOptions { Title = context.DisplayName, Screenshots = true, Snapshots = true });
        _page = await _context.NewPageAsync();
        await next();
    }

    /// <inheritdoc/>
    public bool TryProvide(TestContext context, TestParameter parameter, out object? value)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        value = parameter.Type == typeof(IPage) ? _page
            : parameter.Type == typeof(IBrowserContext) ? _context
            : parameter.Type == typeof(IBrowser) ? _host?.Browser
            : null;
        return value is not null;
    }

    /// <inheritdoc/>
    public ValueTask OnCreatedAsync(TestScope scope) => default;

    /// <summary>
    /// Keeps the trace and a screenshot on the result of a failed test, and then closes the test's context.
    /// It runs while the app still runs, before the test's container is disposed.
    /// </summary>
    /// <inheritdoc/>
    public async ValueTask OnDisposingAsync(TestScope scope)
    {
        if (_context is not { } context || _test is not { } test)
        {
            return;
        }

        try
        {
            if (test.Failed)
            {
                await KeepFilesAsync(test, context, _page);
            }
            else
            {
                await context.Tracing.StopAsync();
            }
        }
        finally
        {
            _context = null;
            _page = null;
            await context.CloseAsync();
        }
    }

    /// <summary>
    /// Writes a screenshot of the page and the trace to a new folder, attaches them with
    /// <see cref="TestContext.AddFile"/>, which copies them, and deletes the folder. A screenshot that fails,
    /// such as of a closed page, is written to the output, and the trace is still kept. A page that did not
    /// open has no screenshot.
    /// </summary>
    private static async Task KeepFilesAsync(TestContext test, IBrowserContext context, IPage? page)
    {
        var folder = Directory.CreateTempSubdirectory("vg-playwright-");
        try
        {
            if (page is not null)
            {
                var screenshot = Path.Combine(folder.FullName, "screenshot.png");
                try
                {
                    await page.ScreenshotAsync(new PageScreenshotOptions { Path = screenshot, FullPage = true });
                    test.AddFile(screenshot, "The page when the test failed");
                }
                catch (PlaywrightException failure)
                {
                    test.Output.WriteLine($"No screenshot of the page was taken: {failure.Message}");
                }
            }

            var trace = Path.Combine(folder.FullName, "trace.zip");
            await context.Tracing.StopAsync(new TracingStopOptions { Path = trace });
            test.AddFile(trace, "The Playwright trace of the test. Open it with playwright show-trace or at https://trace.playwright.dev.");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>The last <see cref="BrowserAttribute"/>: the method's, then the class's, then the assembly's.</summary>
    private static BrowserAttribute? Narrowest(IReadOnlyList<Attribute> attributes)
    {
        for (var i = attributes.Count - 1; i >= 0; i--)
        {
            if (attributes[i] is BrowserAttribute browser)
            {
                return browser;
            }
        }

        return null;
    }

    private static bool TakesBrowser(TestContext context) =>
        context.Parameters.Concat(context.ConstructorParameters).Any(parameter =>
            parameter.Type == typeof(IPage) || parameter.Type == typeof(IBrowserContext) || parameter.Type == typeof(IBrowser));

    /// <summary>The first address the app's server bound. A browser cannot reach an app on TestServer.</summary>
    private static string AppAddress(TestContext context)
    {
        if (context.Services?.GetService(typeof(IServer)) is not IServer server)
        {
            throw new InvalidOperationException(
                $"{context.DisplayName} takes a Playwright page, but it has no app. Put [WebApp<TEntry>] and [Kestrel] on its class.");
        }

        if (server is TestServer)
        {
            throw new InvalidOperationException(
                $"{context.DisplayName} takes a Playwright page, but its app runs on TestServer, which a browser cannot reach. " +
                "Put [Kestrel] on the test, its class or its assembly.");
        }

        return server.Features.Get<IServerAddressesFeature>()?.Addresses.FirstOrDefault()
            ?? throw new InvalidOperationException($"The app's server {server.GetType().Name} has no address in IServerAddressesFeature after the app started.");
    }
}
