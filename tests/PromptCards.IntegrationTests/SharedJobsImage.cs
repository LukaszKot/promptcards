using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Images;

namespace PromptCards.IntegrationTests;

internal static class SharedJobsImage
{
    private static readonly IFutureDockerImage Image = new ImageFromDockerfileBuilder()
        .WithDockerfileDirectory(CommonDirectoryPath.GetGitDirectory(), string.Empty)
        .WithDockerfile("src/Hosts/PromptCards.Jobs/Dockerfile")
        .Build();

    private static readonly Lazy<Task> Created = new(() => Image.CreateAsync());

    public static async Task<IFutureDockerImage> GetAsync()
    {
        await Created.Value;

        return Image;
    }
}
