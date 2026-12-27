using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.SharedKernel.Users;

namespace PromptCards.IntegrationTests.Users;

public abstract class IsolationCase(string name)
{
    public abstract Task<IReadOnlyList<object>> RowsAsync(IServiceProvider services);

    public abstract UserId OwnerOf(object row);

    public abstract string? TextOf(object row);

    public abstract Task<bool> CanFindAsync(IServiceProvider services, object row);

    public abstract Task<int> UpdateAsync(IServiceProvider services, object row, string newText);

    public abstract Task<int> DeleteAsync(IServiceProvider services, object row);

    public override string ToString() => name;
}

public sealed class IsolationCase<TContext, TEntity>(
    string name,
    Func<TEntity, UserId> owner,
    Expression<Func<TEntity, string?>> text,
    Func<TEntity, Expression<Func<TEntity, bool>>> sameRow) : IsolationCase(name)
    where TContext : DbContext
    where TEntity : class
{
    public override async Task<IReadOnlyList<object>> RowsAsync(IServiceProvider services) =>
        await Set(services).ToListAsync(TestContext.Current.CancellationToken);

    public override UserId OwnerOf(object row) => owner((TEntity)row);

    public override string? TextOf(object row) => text.Compile()((TEntity)row);

    public override Task<bool> CanFindAsync(IServiceProvider services, object row) =>
        Set(services).AnyAsync(sameRow((TEntity)row), TestContext.Current.CancellationToken);

    public override Task<int> UpdateAsync(IServiceProvider services, object row, string newText) =>
        Set(services).Where(sameRow((TEntity)row))
            .ExecuteUpdateAsync(setters => setters.SetProperty(text, newText), TestContext.Current.CancellationToken);

    public override Task<int> DeleteAsync(IServiceProvider services, object row) =>
        Set(services).Where(sameRow((TEntity)row)).ExecuteDeleteAsync(TestContext.Current.CancellationToken);

    private static DbSet<TEntity> Set(IServiceProvider services) =>
        services.GetRequiredService<TContext>().Set<TEntity>();
}
