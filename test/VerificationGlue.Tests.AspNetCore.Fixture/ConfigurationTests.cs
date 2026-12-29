using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

[assembly: AppSetting("Fixture:Level", "assembly")]
[assembly: AppSetting("Fixture:Assembly", "assembly")]

namespace Fixture;

[WebAppEntry("NoArgsApp")]
public sealed partial class NoArgsAppEntry;

[WebApp<FixtureShopEntry>]
[AppSetting("Fixture:Level", "class")]
[AppSetting("Fixture:Class", "class")]
public partial class AppSettingTests
{
    [VerifyTest]
    public void Reads_the_value_from_appsettings_json(IConfiguration configuration)
    {
        configuration["Shop:Greeting"].Should().Be("from appsettings.json");
    }

    /// <summary>Runs in another current directory, so the content root is the one the bootstrap passes.</summary>
    [VerifyTest]
    [OwnProcess]
    [TemporaryWorkingDirectory]
    public void The_content_root_is_the_test_output_directory(IHostEnvironment environment)
    {
        File.Exists("appsettings.json").Should().BeFalse();
        Path.TrimEndingDirectorySeparator(environment.ContentRootPath).Should().Be(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
    }

    [VerifyTest]
    [AppSetting("Shop:Greeting", "from the test")]
    public void A_test_value_replaces_the_value_from_appsettings_json(IConfiguration configuration)
    {
        configuration["Shop:Greeting"].Should().Be("from the test");
    }

    [VerifyTest]
    [AppSetting("Fixture:Level", "method")]
    [AppSetting("Fixture:Method", "method")]
    public void The_narrowest_value_of_a_key_wins_and_the_other_keys_add_up(IConfiguration configuration)
    {
        configuration["Fixture:Level"].Should().Be("method");
        configuration["Fixture:Assembly"].Should().Be("assembly");
        configuration["Fixture:Class"].Should().Be("class");
        configuration["Fixture:Method"].Should().Be("method");
    }

    [VerifyTest]
    public void Without_a_method_value_the_class_value_wins(IConfiguration configuration)
    {
        configuration["Fixture:Level"].Should().Be("class");
    }
}

/// <summary>Runs the child process in a new, empty directory.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TemporaryWorkingDirectoryAttribute : Attribute, IOwnProcessMiddleware
{
    public async ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next)
    {
        var directory = Directory.CreateTempSubdirectory("vg-aspnet-directory-");
        context.WorkingDirectory = directory.FullName;
        try
        {
            await next();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}

[WebApp<FixtureShopEntry>]
public partial class AppEnvironmentTests
{
    [VerifyTest]
    public void The_default_environment_is_Development(IHostEnvironment environment)
    {
        environment.EnvironmentName.Should().Be("Development");
    }

    [VerifyTest]
    [AppEnvironment("Testing")]
    public void A_test_sets_the_environment_name(IHostEnvironment environment)
    {
        environment.EnvironmentName.Should().Be("Testing");
    }

    /// <summary>
    /// An assembly attribute would change the environment of every test in this fixture, so this test
    /// passes the attributes of each scope to the bootstrap itself, widest first, as the runner does.
    /// </summary>
    [VerifyTest]
    public async Task The_narrowest_of_the_assembly_class_and_method_wins()
    {
        var assembly = await EnvironmentOfAsync([new AppEnvironmentAttribute("Assembly")]);
        var assemblyAndClass = await EnvironmentOfAsync([new AppEnvironmentAttribute("Assembly"), new AppEnvironmentAttribute("Class")]);
        var assemblyClassAndMethod = await EnvironmentOfAsync([new AppEnvironmentAttribute("Assembly"), new AppEnvironmentAttribute("Class"), new AppEnvironmentAttribute("Method")]);

        assembly.Should().Be("Assembly");
        assemblyAndClass.Should().Be("Class");
        assemblyClassAndMethod.Should().Be("Method");
    }

    private static async Task<string> EnvironmentOfAsync(Attribute[] attributes)
    {
        await using var app = await WebAppBootstrap<FixtureShopEntry>.StartAsync("environment", attributes, [], new NoOutput(), CancellationToken.None);
        return app.Host.Services.GetRequiredService<IHostEnvironment>().EnvironmentName;
    }

    private sealed class NoOutput : ITestOutput
    {
        public void WriteLine(string message)
        {
        }
    }
}

[WebApp<FixtureShopEntry>]
[AppEnvironment("Staging")]
public partial class ClassAppEnvironmentTests
{
    [VerifyTest]
    public void A_class_sets_the_environment_name(IHostEnvironment environment)
    {
        environment.EnvironmentName.Should().Be("Staging");
    }

    [VerifyTest]
    [AppEnvironment("Testing")]
    public void A_test_name_replaces_the_class_name(IHostEnvironment environment)
    {
        environment.EnvironmentName.Should().Be("Testing");
    }
}

[WebApp<FixtureShopEntry>]
public partial class WatchAppConfigurationTests
{
    [VerifyTest]
    [WatchAppConfiguration]
    public void Watches_its_configuration_files(IConfiguration configuration)
    {
        var files = ((IConfigurationRoot)configuration).Providers.OfType<FileConfigurationProvider>().ToArray();

        files.Should().NotBeEmpty();
        files.Where(file => !file.Source.ReloadOnChange).Should().BeEmpty();
    }
}

[WebApp<NoArgsAppEntry>]
public partial class NoArgsAppTests
{
    [VerifyTest]
    [AppSetting("Fixture:Setting", "from the test")]
    public async Task An_app_that_does_not_pass_args_reads_the_value_after_Build(HttpClient client)
    {
        var setting = await client.GetStringAsync("/setting");

        setting.Should().Be("before Build: none, after Build: from the test");
    }

    [VerifyTest]
    [AppEnvironment("Testing")]
    public async Task An_app_that_does_not_pass_args_keeps_its_own_environment_name(HttpClient client)
    {
        var environment = await client.GetStringAsync("/environment");

        environment.Should().Be("Production");
    }

    [VerifyTest]
    public void An_app_that_does_not_pass_args_watches_its_configuration_files(IConfiguration configuration)
    {
        var files = ((IConfigurationRoot)configuration).Providers.OfType<FileConfigurationProvider>().ToArray();

        files.Should().NotBeEmpty();
        files.Where(file => !file.Source.ReloadOnChange).Should().BeEmpty();
    }
}
