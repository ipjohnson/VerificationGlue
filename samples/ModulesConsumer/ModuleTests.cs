using DependencyModules.Runtime.Attributes;
using DependencyModules.Runtime.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using ModulesConsumer;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using VerificationGlue.Tests.DependencyInjection;

[assembly: ServiceCollection]
[assembly: ClockModule]

namespace ModulesConsumer;

public interface IClock
{
    DateTime Now { get; }
}

[SingletonService]
public sealed class SystemClock : IClock
{
    public DateTime Now => DateTime.UtcNow;
}

[TransientService]
public sealed class Stamper(IClock clock)
{
    public string Stamp(string text) => $"{text} {clock.Now:yyyy-MM-dd}";
}

[DependencyModule]
public partial class ClockModule;

public sealed record Banner(string Text);

[DependencyModule(OnlyRealm = true)]
public partial class BannerModule(string text, int width) : IServiceCollectionConfiguration
{
    public char Fill { get; set; } = ' ';

    private Banner Banner => new(text.PadLeft(width, Fill));

    public void ConfigureServices(IServiceCollection services) => services.AddSingleton(Banner);

    public override bool Equals(object? obj) => obj is BannerModule other && other.Banner == Banner;

    public override int GetHashCode() => Banner.GetHashCode();
}

// Each test checks a part that Native AOT could break: the module attributes the Tests generator
// writes from syntax, the generated AddModules source, new T() for [ServiceCollection<T>] and mocks.
public partial class ModuleTests
{
    [VerifyTest]
    public void The_assembly_module_registers_the_clock(IClock clock)
    {
        clock.Should().BeOfType<SystemClock>();
    }

    [VerifyTest]
    public void The_service_receives_the_mock([Mock] IClock clock, Stamper stamper)
    {
        clock.Now.Returns(new DateTime(2026, 11, 27));

        stamper.Stamp("shipped").Should().Be("shipped 2026-11-27");
    }

    [VerifyTest]
    [BannerModule("sale", 6, Fill = '*')]
    public void A_module_gets_its_arguments(Banner banner)
    {
        banner.Text.Should().Be("**sale");
    }

    [VerifyTest]
    [ServiceCollection<FreeBannerModule>]
    public void A_named_module_adds_its_services(Banner banner)
    {
        banner.Text.Should().Be("free");
    }
}

// [Container<T>] wins over [assembly: ServiceCollection], so these tests check the module container that the
// Tests generator writes, and its method lookup for the [Environment] provider.
[Container<FreeBannerModule>]
public partial class ModuleContainerTests
{
    [VerifyTest]
    public void The_module_container_adds_the_module_and_the_assembly_module(Banner banner, IClock clock)
    {
        banner.Text.Should().Be("free");
        clock.Should().BeOfType<SystemClock>();
    }

    [VerifyTest]
    public void The_module_container_receives_the_mock([Mock] IClock clock, Stamper stamper)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28));

        stamper.Stamp("packed").Should().Be("packed 2026-11-28");
    }

    [VerifyTest]
    [Environment("Staging")]
    public void The_environment_provider_registers_the_gated_service(IAudit audit)
    {
        audit.Should().BeOfType<StagingAudit>();
    }
}

public interface IAudit;

[SingletonService]
[IfEnvironment("Staging")]
public sealed class StagingAudit : IAudit;

[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class EnvironmentAttribute(string name) : Attribute, IModuleEnvironmentProvider
{
    public IModuleEnvironment? ProvideEnvironment(System.Reflection.MethodInfo testMethod) => new DependencyModules.Runtime.ModuleEnvironment(false, name);
}

[DependencyModule(OnlyRealm = true)]
public partial class FreeBannerModule : IServiceCollectionConfiguration
{
    public void ConfigureServices(IServiceCollection services) => services.AddSingleton(new Banner("free"));
}
