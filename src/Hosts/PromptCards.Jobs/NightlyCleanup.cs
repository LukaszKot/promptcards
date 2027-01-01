using Mediator;

using Microsoft.Extensions.DependencyInjection;

using PromptCards.Media.Contracts;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Jobs;

public static class NightlyCleanup
{
    public static async Task RunAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        foreach (var owner in await FindOwnersAsync(services, cancellationToken))
        {
            await using var scope = services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<UserContext>().Set(new UserId(owner));
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CleanUpMediaCommand(), cancellationToken);
        }
    }

    private static async Task<IReadOnlyList<Guid>> FindOwnersAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetMediaOwnersQuery(), cancellationToken);
    }
}
