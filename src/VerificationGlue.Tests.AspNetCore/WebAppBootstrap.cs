using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VerificationGlue.Tests;

namespace VerificationGlue.Tests.AspNetCore;

/// <summary>
/// Starts the app that <typeparamref name="TEntry"/> names: it calls the entry point on its own thread,
/// adds TestServer, the test's overrides and a logger that writes to the test's output while the host
/// builds, and returns when the app has started. The settings of the test's scopes, such as a fixture's
/// connection string, reach the app's configuration after the <c>[AppSetting]</c> attributes.
/// </summary>
/// <typeparam name="TEntry">The app's entry type.</typeparam>
public sealed class WebAppBootstrap<TEntry> : ITestContainerBootstrap, IReadsTestSettings
    where TEntry : IWebAppEntry
{
    /// <summary>
    /// Starts the app for a test, or for a class or an assembly that shares it. A shared app reads the
    /// attributes, settings and overrides of its scope and the wider ones.
    /// </summary>
    /// <param name="context">The scope, its attributes, the overrides and the settings.</param>
    public static async ValueTask<ITestContainer> BuildAsync(TestContainerContext context) =>
        await StartAsync(
            context.Uid,
            context.Attributes,
            context.Overrides,
            context.Output,
            context.CancellationToken,
            shared: context.Scope.Kind != TestScopeKind.Test,
            settings: context.Settings,
            outbound: WebAppContainer.TakesOutboundHttp(context.Parameters));

    /// <summary>
    /// Starts the app with the configuration that <paramref name="attributes"/> and then <paramref name="settings"/>
    /// set, <paramref name="overrides"/> and its log in <paramref name="output"/>. With <paramref name="outbound"/>,
    /// an <see cref="OutboundHttp"/> answers every call of the app's <see cref="System.Net.Http.IHttpClientFactory"/>.
    /// </summary>
    internal static async Task<WebAppContainer> StartAsync(
        string uid,
        IReadOnlyList<Attribute> attributes,
        IReadOnlyList<TestOverride> overrides,
        ITestOutput output,
        CancellationToken cancellationToken,
        bool shared = false,
        IReadOnlyList<KeyValuePair<string, string?>>? settings = null,
        bool outbound = false)
    {
        var clock = Stopwatch.StartNew();
        var configuration = AppConfiguration.Read(attributes, settings ?? []);
        var route = shared ? new OutboundRoute(null)
            : outbound ? new OutboundRoute(new OutboundHttp(TEntry.ApplicationName, appStarted: false))
            : null;
        var capture = new HostCapture(overrides, configuration.Settings, configuration.Kestrel, shared, output, route);
        var args = configuration.Arguments(TEntry.ApplicationName);

        // Under Native AOT, hosts that build at once can fail in GenericWebHostBuilder.UseStartup, so
        // one host builds at a time. The lock is released on HostBuilt, and the hosts start at once.
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            await HostBuildLock.Instance.WaitAsync(cancellationToken);
        }

        var entryPoint = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            HostCapture.Current = capture;
            try
            {
                entryPoint.TrySetResult(TEntry.Run(args));
            }
            catch (Exception failure)
            {
                entryPoint.TrySetException(failure);
            }
        })
        {
            IsBackground = true,
            Name = $"{TEntry.ApplicationName} for {uid}",
        };

        var built = Task.WhenAny(capture.Host, entryPoint.Task);
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            _ = built.ContinueWith(static _ => HostBuildLock.Instance.Release(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        thread.Start();

        if (await built.WaitAsync(cancellationToken) == entryPoint.Task)
        {
            throw ReturnedEarly(await entryPoint.Task, "before it built a host");
        }

        var host = await capture.Host;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using (host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted.Register(() => started.TrySetResult()))
        {
            if (await Task.WhenAny(started.Task, entryPoint.Task).WaitAsync(cancellationToken) == entryPoint.Task)
            {
                throw ReturnedEarly(await entryPoint.Task, "before its host started");
            }
        }

        output.WriteLine($"{TEntry.ApplicationName} started in {clock.Elapsed.TotalMilliseconds:F1} ms");
        var test = route?.Test;
        if (test is not null)
        {
            test.AppStarted = true;
        }

        var user = AppUser.Read(attributes);
        if ((WebAppContainer.NoAuthentication(host, user) ?? WebAppContainer.NoFactory(host, test is not null)) is { } failure)
        {
            host.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
            await Task.WhenAny(entryPoint.Task);
            throw failure;
        }

        return new WebAppContainer(host, entryPoint.Task, user, test);
    }

    private static InvalidOperationException ReturnedEarly(int exitCode, string when) =>
        new($"The entry point of {TEntry.ApplicationName} returned {exitCode} {when}. " +
            "What the app wrote to standard error went to the console of the test process.");
}

/// <summary>The lock that lets one host build at a time when dynamic code is not supported.</summary>
internal static class HostBuildLock
{
    public static readonly SemaphoreSlim Instance = new(1, 1);
}
