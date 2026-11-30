using Microsoft.Extensions.DependencyInjection;
using VerificationGlue.Tests;
using VerificationGlue.Tests.DependencyInjection;
using static VerificationGlue.VerifySyntax;

namespace TestsSkipping;

public interface IDockerClient
{
    ValueTask<bool> PingAsync(CancellationToken cancellationToken);
}

/// <summary>Answers the ping when <c>DOCKER_HOST</c> is set, so the sample runs without Docker.</summary>
public sealed class DockerHostClient : IDockerClient
{
    public ValueTask<bool> PingAsync(CancellationToken cancellationToken) => new(Environment.GetEnvironmentVariable("DOCKER_HOST") is not null);
}

public sealed class ImageStore(IDockerClient docker)
{
    public async ValueTask<string> PullAsync(string image, CancellationToken cancellationToken) =>
        await docker.PingAsync(cancellationToken) ? image : throw new InvalidOperationException("Docker does not answer.");
}

#region skip-when-takes-a-service
public sealed class NoDockerDaemon(IDockerClient docker)
{
    public async ValueTask<bool> SkipAsync(TestContext context) => !await docker.PingAsync(context.CancellationToken);

    public static string Description => "The Docker daemon does not answer.";
}

public sealed class DockerServices
{
    public static void Configure(IServiceCollection services)
    {
        services.AddSingleton<IDockerClient, DockerHostClient>();
        services.AddTransient<ImageStore>();
    }
}

[ServiceCollection<DockerServices>]
public partial class ImageTests
{
    [VerifyTest]
    [SkipWhen<NoDockerDaemon>]
    public async Task Pulls_an_image(ImageStore store, CancellationToken cancellationToken) =>
        Verify(await store.PullAsync("alpine", cancellationToken) == "alpine");
}
#endregion
