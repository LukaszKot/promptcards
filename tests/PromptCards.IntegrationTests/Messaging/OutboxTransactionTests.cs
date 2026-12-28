using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using PromptCards.Messaging.Outbox;
using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.IntegrationTests.Messaging;

[Collection(MessagingCollection.Name)]
public class OutboxTransactionTests(SqlServerFixture sqlServer)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_change_and_its_outbox_message_commit_together()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices();

        var widget = await services.SaveWidgetAsync(Guid.NewGuid(), Now);

        Assert.Equal(widget.Id, Assert.Single(await services.WidgetsAsync(c => c.Widgets.ToListAsync())).Id);
        Assert.Single(await services.WidgetsAsync(c => c.Set<OutboxMessage>().ToListAsync()));
    }

    [Fact]
    public async Task A_failed_commit_saves_neither_the_change_nor_its_outbox_message()
    {
        var failingCommit = new FailingCommitInterceptor();
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices(
            configureOptions: options => options.AddInterceptors(failingCommit));
        failingCommit.Armed = true;

        await Assert.ThrowsAnyAsync<Exception>(() => services.SaveWidgetAsync(Guid.NewGuid(), Now));

        Assert.Empty(await services.WidgetsAsync(c => c.Widgets.ToListAsync()));
        Assert.Empty(await services.WidgetsAsync(c => c.Set<OutboxMessage>().ToListAsync()));
    }

    private sealed class FailingCommitInterceptor : DbTransactionInterceptor
    {
        public bool Armed { get; set; }

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            Armed
                ? throw new InvalidOperationException("The commit failed.")
                : base.TransactionCommittingAsync(transaction, eventData, result, cancellationToken);
    }
}
