using Microsoft.Extensions.Configuration;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>A database whose connection string each app under the fixture's scope reads.</summary>
public sealed class ShopDatabaseServer : ITestFixture<ShopDatabaseServer>
{
    private ShopDatabaseServer(string connectionString) => ConnectionString = connectionString;

    public string ConnectionString { get; }

    public static ValueTask<ShopDatabaseServer> StartAsync(TestFixtureContext context) =>
        new(new ShopDatabaseServer($"Server=local;Database=shop_{context.InstanceName}"));

    public void Configure(TestScope scope)
    {
        scope.AddSetting("ConnectionStrings:Shop", ConnectionString);
        scope.AddSetting("Fixture:Level", "fixture");
    }

    public ValueTask DisposeAsync() => default;
}

[WebApp<FixtureShopEntry>]
[Fixture<ShopDatabaseServer>]
[AppSetting("Fixture:Level", "class")]
public partial class FixtureSettingTests
{
    [VerifyTest]
    public void The_app_reads_the_connection_string_of_the_fixture(IConfiguration configuration, ShopDatabaseServer server)
    {
        Verify(configuration.GetConnectionString("Shop") == server.ConnectionString);
    }

    [VerifyTest]
    [AppSetting("Fixture:Level", "method")]
    public void A_fixture_setting_replaces_an_AppSetting_of_the_same_key(IConfiguration configuration)
    {
        Verify(configuration["Fixture:Level"] == "fixture");
    }
}

[WebApp<FixtureShopEntry>(Scope = ContainerScope.Class)]
[Fixture<ShopDatabaseServer>]
public partial class SharedAppFixtureSettingTests
{
    [VerifyTest]
    public void The_shared_app_reads_the_connection_string_of_the_class_fixture(IConfiguration configuration, ShopDatabaseServer server)
    {
        Verify(configuration.GetConnectionString("Shop") == server.ConnectionString);
    }
}
