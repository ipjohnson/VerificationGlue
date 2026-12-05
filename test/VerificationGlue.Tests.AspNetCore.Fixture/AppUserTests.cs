using System.Net;
using System.Net.Http.Headers;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace Fixture;

[WebAppEntry("AuthApp")]
public sealed partial class AuthAppEntry;

/// <summary>GET /me of AuthApp requires the role admin and answers with the name, the scheme, the roles and IsInRole("admin").</summary>
internal static class Me
{
    public static async Task VerifyAsync(HttpClient client, string expected)
    {
        var response = await client.GetAsync("/me");

        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().Be(expected);
    }

    public static async Task VerifyStatusAsync(HttpClient client, HttpStatusCode expected)
    {
        var response = await client.GetAsync("/me");

        response.StatusCode.Should().Be(expected);
    }
}

[WebApp<AuthAppEntry>]
public partial class AppUserTests
{
    [VerifyTest]
    [AppUser("alice", Roles = ["admin", "auditor"])]
    public Task A_user_with_the_role_reaches_the_endpoint(HttpClient client) =>
        Me.VerifyAsync(client, "alice Token admin,auditor True");

    [VerifyTest]
    public Task Without_a_user_the_endpoint_answers_401(HttpClient client) =>
        Me.VerifyStatusAsync(client, HttpStatusCode.Unauthorized);

    [VerifyTest]
    [AppUser("bob", Roles = ["clerk"])]
    public Task A_user_without_the_role_gets_403(HttpClient client) =>
        Me.VerifyStatusAsync(client, HttpStatusCode.Forbidden);

    [VerifyTest]
    public Task Without_a_user_the_app_s_own_scheme_reads_the_request(HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Token", "carol:admin");

        return Me.VerifyAsync(client, "carol Token admin True");
    }

    [VerifyTest]
    public Task A_user_key_that_the_app_does_not_hold_leaves_the_request_anonymous(HttpClient client)
    {
        client.DefaultRequestHeaders.Add("VerificationGlue-User", "00000000000000000000000000000000");

        return Me.VerifyStatusAsync(client, HttpStatusCode.Unauthorized);
    }
}

[WebApp<AuthAppEntry>]
[AppUser("dana", Roles = ["admin"])]
public partial class ClassAppUserTests
{
    [VerifyTest]
    public Task The_class_user_applies_to_a_test_without_its_own(HttpClient client) =>
        Me.VerifyAsync(client, "dana Token admin True");

    [VerifyTest]
    [AppUser("erin", Roles = ["admin"])]
    public Task The_method_user_replaces_the_class_user(HttpClient client) =>
        Me.VerifyAsync(client, "erin Token admin True");
}

[WebApp<AuthAppEntry>(Scope = ContainerScope.Class)]
public partial class SharedAppUserTests
{
    [VerifyTest]
    [AppUser("frank", Roles = ["admin"])]
    public Task A_test_of_a_shared_app_runs_as_its_user(HttpClient client) =>
        Me.VerifyAsync(client, "frank Token admin True");

    [VerifyTest]
    [AppUser("grace", Roles = ["admin", "auditor"])]
    public Task Another_test_of_the_shared_app_runs_as_its_own_user(HttpClient client) =>
        Me.VerifyAsync(client, "grace Token admin,auditor True");

    [VerifyTest]
    public Task A_test_of_the_shared_app_without_a_user_gets_401(HttpClient client) =>
        Me.VerifyStatusAsync(client, HttpStatusCode.Unauthorized);
}

[WebApp<AuthAppEntry>(Scope = ContainerScope.Class)]
[AppUser("heidi", Roles = ["admin"])]
public partial class SharedClassAppUserTests
{
    [VerifyTest]
    public Task A_test_of_a_shared_app_runs_as_the_class_user(HttpClient client) =>
        Me.VerifyAsync(client, "heidi Token admin True");

    [VerifyTest]
    [AppUser("ivan", Roles = ["admin"])]
    public Task A_test_of_a_shared_app_replaces_the_class_user(HttpClient client) =>
        Me.VerifyAsync(client, "ivan Token admin True");
}

[WebApp<VoidAppEntry>]
public partial class NoAuthenticationAppUserTests
{
    [VerifyTest]
    [AppUser("alice")]
    public Task Fails_because_the_app_registers_no_authentication(HttpClient client) => Task.CompletedTask;
}

[WebApp<VoidAppEntry>(Scope = ContainerScope.Class)]
public partial class SharedNoAuthenticationAppUserTests
{
    [VerifyTest]
    [AppUser("alice")]
    public Task Fails_because_the_shared_app_registers_no_authentication(HttpClient client) => Task.CompletedTask;
}
