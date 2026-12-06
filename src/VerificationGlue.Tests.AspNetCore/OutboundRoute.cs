using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace VerificationGlue.Tests.AspNetCore;

/// <summary>
/// Finds the <see cref="OutboundHttp"/> that answers a call of the app. A per-test app has the one of its
/// test, which answers every call. A shared app has a table of them, keyed by a random value that the
/// client of each test sends in the <see cref="Header"/> header, and a call finds the one of the request it
/// runs in. A call outside such a request goes to the app's own primary handler.
/// </summary>
internal sealed class OutboundRoute(OutboundHttp? test)
{
    public const string Header = "VerificationGlue-Outbound";

    private static readonly AsyncLocal<OutboundHttp?> s_request = new();
    private readonly ConcurrentDictionary<string, OutboundHttp> _tests = new(StringComparer.Ordinal);

    /// <summary>The instance of a per-test app's test, or null for a shared app.</summary>
    public OutboundHttp? Test => test;

    /// <summary>Whether the app registered <see cref="IHttpClientFactory"/>.</summary>
    public bool HasFactory { get; set; }

    public OutboundHttp? Current => test ?? s_request.Value;

    /// <summary>Sets the instance for the rest of the request that the caller runs in.</summary>
    public static void Enter(OutboundHttp? outbound) => s_request.Value = outbound;

    public string Add(OutboundHttp outbound)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        _tests[key] = outbound;
        return key;
    }

    public void Remove(string key) => _tests.TryRemove(key, out _);

    public OutboundHttp? Find(string key) => _tests.TryGetValue(key, out var outbound) ? outbound : null;

    /// <summary>
    /// Adds the filter before the app's filters, so it is the outermost and sets the primary handler after
    /// the client's own configuration, and the middleware that reads the header.
    /// </summary>
    public void Install(IServiceCollection services)
    {
        foreach (var service in services)
        {
            if (service.ServiceType == typeof(IHttpClientFactory))
            {
                HasFactory = true;
                break;
            }
        }

        services.Insert(0, new ServiceDescriptor(typeof(IHttpMessageHandlerBuilderFilter), new OutboundHandlerFilter(this)));
        services.AddSingleton(this);
        services.AddSingleton<IStartupFilter>(new OutboundStartupFilter(this));
    }
}

/// <summary>
/// Replaces the primary handler of each client of the factory with an <see cref="OutboundHandler"/> around
/// it, after the other filters and the client's own configuration have run.
/// </summary>
internal sealed class OutboundHandlerFilter(OutboundRoute route) : IHttpMessageHandlerBuilderFilter
{
    public Action<HttpMessageHandlerBuilder> Configure(Action<HttpMessageHandlerBuilder> next) => builder =>
    {
        next(builder);
        builder.PrimaryHandler = new OutboundHandler(route, builder.Name ?? "", builder.PrimaryHandler);
    };
}

/// <summary>
/// The primary handler of a client of the factory. A call with an <see cref="OutboundHttp"/> goes to it.
/// Any other call goes to the primary handler that the app configured, which this handler disposes.
/// </summary>
internal sealed class OutboundHandler(OutboundRoute route, string clientName, HttpMessageHandler app) : DelegatingHandler(app)
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        route.Current is { } outbound
            ? outbound.SendAsync(request, clientName, cancellationToken)
            : base.SendAsync(request, cancellationToken);
}

/// <summary>
/// Adds middleware before the app's own middleware. It removes the <see cref="OutboundRoute.Header"/>
/// header and makes the <see cref="OutboundHttp"/> of its key answer the calls of the rest of the request.
/// </summary>
internal sealed class OutboundStartupFilter(OutboundRoute route) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue(OutboundRoute.Header, out var key))
            {
                context.Request.Headers.Remove(OutboundRoute.Header);
                OutboundRoute.Enter(route.Find(key.ToString()));
            }

            await nextMiddleware(context);
        });
        next(app);
    };
}

/// <summary>Adds the <see cref="OutboundRoute.Header"/> header with the key of the test's <see cref="OutboundHttp"/> to each request.</summary>
internal sealed class OutboundKeyHandler(string key) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove(OutboundRoute.Header);
        request.Headers.Add(OutboundRoute.Header, key);
        return base.SendAsync(request, cancellationToken);
    }
}
