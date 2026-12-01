using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAuthentication("Token").AddScheme<AuthenticationSchemeOptions, TokenHandler>("Token", null);
builder.Services.AddAuthorization();

var app = builder.Build();
app.MapGet("/me", (ClaimsPrincipal user) =>
    $"{user.Identity!.Name} {user.Identity.AuthenticationType} {string.Join(",", user.FindAll(ClaimTypes.Role).Select(role => role.Value))} {user.IsInRole("admin")}")
    .RequireAuthorization(policy => policy.RequireRole("admin"));

app.Run();

/// <summary>
/// Reads <c>Authorization: Token name:role</c>. A request without it gets no user, so an endpoint that
/// requires one answers 401, as a bearer scheme does.
/// </summary>
internal sealed class TokenHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Token ", StringComparison.Ordinal))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var parts = header["Token ".Length..].Split(':');
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, parts[0]), new Claim(ClaimTypes.Role, parts[1])], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
