using Mediator;

using Microsoft.Extensions.DependencyInjection;

using PromptCards.SharedKernel.Persistence;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Api.UnitTests;

public class UnitOfWorkBehaviorTests
{
    [Fact]
    public async Task A_successful_command_saves_every_unit_of_work() =>
        Assert.Equal(new[] { 1, 1 }, await SavesAfterAsync(Result.Success()));

    [Fact]
    public async Task A_failed_command_saves_nothing() =>
        Assert.Equal(new[] { 0, 0 }, await SavesAfterAsync(Result.Failure(new Error("test.failed", "Failed."))));

    private static async Task<int[]> SavesAfterAsync(Result response)
    {
        CountingUnitOfWork[] units = [new(), new()];
        await using var services = new ServiceCollection()
            .AddSingleton<IUnitOfWork>(units[0])
            .AddSingleton<IUnitOfWork>(units[1])
            .BuildServiceProvider();
        var behavior = ActivatorUtilities.CreateInstance<UnitOfWorkBehavior<TestCommand, Result>>(services);

        var returned = await behavior.Handle(
            new TestCommand(),
            (_, _) => ValueTask.FromResult(response),
            TestContext.Current.CancellationToken);

        Assert.Same(response, returned);
        return units.Select(unit => unit.Saves).ToArray();
    }

    private sealed record TestCommand : ICommand<Result>;

    private sealed class CountingUnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(++Saves);
    }
}
