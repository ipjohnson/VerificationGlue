using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace VerificationGlue.Tests.AspNetCore;

/// <summary>
/// The user that the requests of the test's <see cref="HttpClient"/> run as. The app's authentication
/// schemes, <c>[Authorize]</c> attributes and policies see a user with the name and the roles, and
/// <c>User.Identity.IsAuthenticated</c> is true. The narrowest of the assembly, the class and the method
/// wins. A test of a class-scoped or assembly-scoped app can state its own user.
/// </summary>
/// <param name="name">The user's name, which the app reads as <c>User.Identity.Name</c>.</param>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class AppUserAttribute(string name) : Attribute
{
    /// <summary>The user's name.</summary>
    public string Name { get; } = name;

    /// <summary>The user's roles, which the app checks with <c>User.IsInRole</c> or <c>RequireRole</c>.</summary>
    public string[] Roles { get; set; } = [];
}

/// <summary>A user that a test states, which the app sees under each scheme it asks for.</summary>
internal sealed class AppUser(string name, IReadOnlyList<string> roles)
{
    public string Name => name;

    public IReadOnlyList<string> Roles => roles;

    /// <summary>The narrowest <see cref="AppUserAttribute"/> of <paramref name="attributes"/>, or null.</summary>
    public static AppUser? Read(IReadOnlyList<Attribute> attributes)
    {
        AppUser? user = null;
        foreach (var attribute in attributes)
        {
            if (attribute is AppUserAttribute stated)
            {
                user = new AppUser(stated.Name, stated.Roles);
            }
        }

        return user;
    }

    /// <summary>
    /// A principal whose authentication type is <paramref name="scheme"/>, so the app sees an authenticated
    /// user under the scheme it asked for.
    /// </summary>
    public ClaimsPrincipal Principal(string scheme)
    {
        var claims = new List<Claim>(roles.Count + 1) { new(ClaimTypes.Name, name) };
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, scheme, ClaimTypes.Name, ClaimTypes.Role));
    }
}

/// <summary>
/// The users of the clients of one app, keyed by a random value that travels in the
/// <see cref="Header"/> header. The bootstrap registers one table in each app it starts.
/// </summary>
internal sealed class AppUsers
{
    public const string Header = "VerificationGlue-User";

    private readonly ConcurrentDictionary<string, AppUser> _users = new(StringComparer.Ordinal);

    /// <summary>Whether the app registered <see cref="IAuthenticationHandlerProvider"/>, which the bootstrap wrapped.</summary>
    public bool HasAuthentication { get; set; }

    public string Add(AppUser user)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        _users[key] = user;
        return key;
    }

    public void Remove(string key) => _users.TryRemove(key, out _);

    public AppUser? Find(string key) => _users.TryGetValue(key, out var user) ? user : null;
}

/// <summary>The user of a request whose client stated one.</summary>
internal interface IAppUserFeature
{
    AppUser User { get; }
}

internal sealed class AppUserFeature(AppUser user) : IAppUserFeature
{
    public AppUser User => user;
}

/// <summary>
/// Adds middleware before the app's own middleware. It removes the <see cref="AppUsers.Header"/> header
/// and sets <see cref="IAppUserFeature"/> when the table holds its key. A key that is not in the table
/// leaves the request anonymous.
/// </summary>
internal sealed class AppUserStartupFilter(AppUsers users) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue(AppUsers.Header, out var key))
            {
                context.Request.Headers.Remove(AppUsers.Header);
                if (users.Find(key.ToString()) is { } user)
                {
                    context.Features.Set<IAppUserFeature>(new AppUserFeature(user));
                }
            }

            return nextMiddleware(context);
        });
        next(app);
    };
}

/// <summary>
/// Wraps the app's <see cref="IAuthenticationHandlerProvider"/>. For a request with a test user it returns
/// <see cref="AppUserHandler"/> for any scheme name. For any other request it returns the app's handler.
/// </summary>
internal sealed class AppUserHandlerProvider(IAuthenticationHandlerProvider inner) : IAuthenticationHandlerProvider
{
    public Task<IAuthenticationHandler?> GetHandlerAsync(HttpContext context, string authenticationScheme) =>
        context.Features.Get<IAppUserFeature>() is { } feature
            ? Task.FromResult<IAuthenticationHandler?>(new AppUserHandler(feature.User, authenticationScheme, context, inner))
            : inner.GetHandlerAsync(context, authenticationScheme);

    /// <summary>
    /// Replaces the app's registration of <see cref="IAuthenticationHandlerProvider"/> with one that wraps
    /// it, and records in <paramref name="users"/> whether there was one.
    /// </summary>
    public static void Wrap(IServiceCollection services, AppUsers users)
    {
        for (var index = services.Count - 1; index >= 0; index--)
        {
            var original = services[index];
            if (original.ServiceType != typeof(IAuthenticationHandlerProvider) || original.IsKeyedService)
            {
                continue;
            }

            services[index] = ServiceDescriptor.Describe(
                typeof(IAuthenticationHandlerProvider),
                provider => new AppUserHandlerProvider(Create(provider, original)),
                original.Lifetime);
            users.HasAuthentication = true;
            return;
        }
    }

    private static IAuthenticationHandlerProvider Create(IServiceProvider provider, ServiceDescriptor original) =>
        (IAuthenticationHandlerProvider)(original.ImplementationInstance
            ?? original.ImplementationFactory?.Invoke(provider)
            ?? ActivatorUtilities.CreateInstance(provider, original.ImplementationType!));
}

/// <summary>
/// Authenticates every scheme as the test user. It implements <see cref="IAuthenticationHandler"/>
/// directly because it serves scheme names it does not know in advance. Sign-in and sign-out go to the
/// app's handler for the scheme.
/// </summary>
internal sealed class AppUserHandler(AppUser testUser, string schemeName, HttpContext request, IAuthenticationHandlerProvider app) : IAuthenticationSignInHandler
{
    public Task InitializeAsync(AuthenticationScheme scheme, HttpContext context) => Task.CompletedTask;

    public Task<AuthenticateResult> AuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(testUser.Principal(schemeName), schemeName)));

    public Task ChallengeAsync(AuthenticationProperties? properties)
    {
        request.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public Task ForbidAsync(AuthenticationProperties? properties)
    {
        request.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    public async Task SignInAsync(ClaimsPrincipal user, AuthenticationProperties? properties) =>
        await (await AppHandler<IAuthenticationSignInHandler>("sign-in")).SignInAsync(user, properties);

    public async Task SignOutAsync(AuthenticationProperties? properties) =>
        await (await AppHandler<IAuthenticationSignOutHandler>("sign-out")).SignOutAsync(properties);

    private async Task<THandler> AppHandler<THandler>(string action)
        where THandler : class, IAuthenticationHandler =>
        await app.GetHandlerAsync(request, schemeName) as THandler
            ?? throw new InvalidOperationException($"The app's authentication scheme '{schemeName}' does not handle {action}.");
}

/// <summary>Adds the <see cref="AppUsers.Header"/> header with the key of the client's user to each request.</summary>
internal sealed class AppUserMessageHandler(string key) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove(AppUsers.Header);
        request.Headers.Add(AppUsers.Header, key);
        return base.SendAsync(request, cancellationToken);
    }
}
