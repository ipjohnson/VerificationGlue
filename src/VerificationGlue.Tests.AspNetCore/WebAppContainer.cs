using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VerificationGlue.Tests;

namespace VerificationGlue.Tests.AspNetCore;

/// <summary>
/// A started app, or a child of an app that a class or an assembly shares. Each has its own client and
/// service scope. Only the app's own container stops the app.
/// </summary>
internal sealed class WebAppContainer : ITestContainer
{
    private readonly IHost _host;
    private readonly Task<int>? _entryPoint;
    private readonly AsyncServiceScope _scope;
    private readonly AppUsers _users;
    private readonly string? _userKey;
    private readonly HttpClient _client;

    /// <param name="host">The app's host.</param>
    /// <param name="entryPoint">The running entry point, or null for a child.</param>
    /// <param name="user">The user that the requests of the client run as, or null for an anonymous client.</param>
    public WebAppContainer(IHost host, Task<int>? entryPoint, AppUser? user)
    {
        _host = host;
        _entryPoint = entryPoint;
        _users = host.Services.GetRequiredService<AppUsers>();
        _userKey = user is null ? null : _users.Add(user);
        _scope = host.Services.CreateAsyncScope();
        _client = CreateClient(host, _userKey);
    }

    public IServiceProvider Services => _scope.ServiceProvider;

    internal IHost Host => _host;

    internal HttpClient Client => _client;

    public bool TryResolve(TestParameter parameter, out object? value)
    {
        value = parameter.Type == typeof(HttpClient) ? _client
            : parameter.Type == typeof(IHost) ? _host
            : parameter.ServiceKey is null ? _scope.ServiceProvider.GetService(parameter.Type)
            : (_scope.ServiceProvider as IKeyedServiceProvider)?.GetKeyedService(parameter.Type, parameter.ServiceKey);
        return value is not null;
    }

    /// <summary>
    /// A child for one test of a shared app, whose client has the user that the test's attributes state.
    /// The context holds no overrides, because the bootstrap does not implement <see cref="ISupportsChildOverrides"/>.
    /// </summary>
    public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context)
    {
        var user = AppUser.Read(context.Attributes);
        if (NoAuthentication(_host, user) is { } failure)
        {
            throw failure;
        }

        return new(new WebAppContainer(_host, null, user));
    }

    /// <summary>The failure for a test that states a user of an app that registers no authentication, or null.</summary>
    internal static InvalidOperationException? NoAuthentication(IHost host, AppUser? user) =>
        user is not null && !host.Services.GetRequiredService<AppUsers>().HasAuthentication
            ? new InvalidOperationException($"The test states a user with [AppUser], but {host.Services.GetRequiredService<IHostEnvironment>().ApplicationName} registers no authentication.")
            : null;

    /// <summary>
    /// A TestServer client, or under <see cref="KestrelAttribute"/> a client whose base address is the
    /// address Kestrel bound, which holds the real port once the server has started. With a user, the
    /// client sends the user's key in each request.
    /// </summary>
    private static HttpClient CreateClient(IHost host, string? userKey)
    {
        var server = host.Services.GetRequiredService<IServer>();
        if (server is TestServer testServer)
        {
            return userKey is null
                ? testServer.CreateClient()
                : new HttpClient(new AppUserMessageHandler(userKey) { InnerHandler = testServer.CreateHandler() }) { BaseAddress = testServer.BaseAddress };
        }

        var address = server.Features.Get<IServerAddressesFeature>()?.Addresses.FirstOrDefault()
            ?? throw new InvalidOperationException($"The app's server {server.GetType().Name} has no address in IServerAddressesFeature after the app started.");
        return userKey is null
            ? new HttpClient { BaseAddress = new Uri(address) }
            : new HttpClient(new AppUserMessageHandler(userKey) { InnerHandler = new HttpClientHandler() }) { BaseAddress = new Uri(address) };
    }

    /// <summary>
    /// Disposes the client and the scope, and removes the client's user from the app. The app's own
    /// container then stops the app and returns when its entry point has returned.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        if (_userKey is not null)
        {
            _users.Remove(_userKey);
        }

        await _scope.DisposeAsync();
        if (_entryPoint is null)
        {
            return;
        }

        _host.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
        await _entryPoint;
    }
}
