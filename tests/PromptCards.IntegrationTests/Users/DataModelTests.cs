using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Html;
using PromptCards.Learning.Infrastructure.Persistence;
using PromptCards.Media.Infrastructure.Persistence;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Users;

namespace PromptCards.IntegrationTests.Users;

[Collection<IsolationCollection>]
public class DataModelTests(IsolationFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cards_prompts_and_events_come_back_as_they_were_saved()
    {
        var user = await NewUserAsync();
        await AddOneOfEachAsync(user);

        await InLearningAsync(user, async db =>
        {
            var card = await db.Cards.Include(c => c.Tags).SingleAsync(Cancellation);
            Assert.Equal(new CardFields { Front = "Q", Back = "A" }, card.Fields);
            Assert.Equal("net::dns", Assert.Single(card.Tags).Tag.Value);

            var prompt = await db.Prompts.SingleAsync(Cancellation);
            var expected = new PromptState(
                PromptPhase.Review, null, TestRows.Now.AddDays(12), 12, new MemoryState(12.5, 4.25), TestRows.Now, 1, 0);
            Assert.Equal(expected, prompt.Schedule.ToPromptState());
            Assert.Equal(TestRows.Content(new AngleSharpHtmlValidator()), prompt.Content);
            Assert.Equal(PromptOverrides.None, prompt.Overrides);

            var answer = await db.ReviewEvents.SingleAsync(Cancellation);
            Assert.Equal(PromptPhase.New, answer.StateBefore!.Schedule.State);
            Assert.Equal(new NewPosition(1), answer.StateBefore.Schedule.NewPosition);
            Assert.Equal(prompt.TakeSnapshot(), answer.StateAfter);
            Assert.Equal(TestRows.McpClientId, (await db.AuditEntries.SingleAsync(Cancellation)).ActorId!.Value);
            Assert.Equal(1, await db.ReviewEvents.CountAsync(e => e.StateAfter!.Schedule.ScheduledDays.Value >= 12, Cancellation));
            Assert.Equal(1500, await db.ReviewEvents.SumAsync(e => e.Duration!.Milliseconds, Cancellation));
            Assert.Equal(1, await db.Prompts.CountAsync(p => p.Schedule.Memory!.Stability > 12 && p.Schedule.Lapses.Value < 1, Cancellation));
            return 0;
        });
    }

    [Fact]
    public async Task An_event_that_was_not_applied_has_no_states()
    {
        var user = await NewUserAsync();
        await AddOneOfEachAsync(user);

        await InLearningAsync(user, async db =>
        {
            var prompt = await db.Prompts.SingleAsync(Cancellation);
            db.Append(new ReviewEvent(ReviewEventId.New())
            {
                UserId = user,
                PromptId = prompt.Id,
                ContentVersion = prompt.ContentVersion,
                Kind = ReviewKind.Stale,
                AnsweredAt = TestRows.Now,
                ReceivedAt = TestRows.Now,
            });
            return await db.SaveChangesAsync(Cancellation);
        });

        var stale = await InLearningAsync(user, db => db.ReviewEvents.SingleAsync(e => e.Kind == ReviewKind.Stale, Cancellation));
        Assert.Null(stale.Duration);
        Assert.Null(stale.StateBefore);
        Assert.Null(stale.StateAfter);
    }

    [Fact]
    public async Task A_card_in_Trash_hides_its_tags_and_prompts()
    {
        var user = await NewUserAsync();
        await AddOneOfEachAsync(user);

        await InLearningAsync(user, db =>
            db.Cards.ExecuteUpdateAsync(card => card.SetProperty(c => c.DeletedAt, TestRows.Now), Cancellation));

        await InLearningAsync(user, async db =>
        {
            Assert.False(await db.Cards.AnyAsync(Cancellation));
            Assert.False(await db.Set<CardTag>().AnyAsync(Cancellation));
            Assert.False(await db.Prompts.AnyAsync(Cancellation));
            return 0;
        });
    }

    [Fact]
    public async Task A_prompt_changed_by_someone_else_is_not_overwritten()
    {
        var user = await NewUserAsync();
        await AddOneOfEachAsync(user);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => InLearningAsync(user, async db =>
        {
            var prompt = await db.Prompts.SingleAsync(Cancellation);
            await InLearningAsync(user, other =>
                other.Prompts.ExecuteUpdateAsync(p => p.SetProperty(x => x.Overrides.Flag, PromptFlag.Create(1).Value), Cancellation));
            prompt.Reschedule(PromptState.New);
            return await db.SaveChangesAsync(Cancellation);
        }));
    }

    [Fact]
    public async Task A_card_changed_by_someone_else_is_not_overwritten()
    {
        var user = await NewUserAsync();
        await AddOneOfEachAsync(user);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => InLearningAsync(user, async db =>
        {
            var card = await db.Cards.SingleAsync(Cancellation);
            await InLearningAsync(user, other =>
                other.Cards.ExecuteUpdateAsync(c => c.SetProperty(x => x.Source, CardSource.Mcp), Cancellation));
            db.Entry(card).Property(c => c.UpdatedAt).CurrentValue = TestRows.Now.AddDays(1);
            return await db.SaveChangesAsync(Cancellation);
        }));
    }

    [Fact]
    public async Task What_happened_in_a_review_event_cannot_be_changed()
    {
        var user = await NewUserAsync();
        await AddOneOfEachAsync(user);

        await Assert.ThrowsAsync<InvalidOperationException>(() => InLearningAsync(user, async db =>
        {
            var answer = await db.ReviewEvents.SingleAsync(Cancellation);
            db.Entry(answer).Property(e => e.Rating).CurrentValue = Rating.Again;
            return await db.SaveChangesAsync(Cancellation);
        }));
    }

    [Fact]
    public async Task The_duration_of_a_review_event_cannot_be_changed()
    {
        var user = await NewUserAsync();
        await AddOneOfEachAsync(user);

        await Assert.ThrowsAsync<InvalidOperationException>(() => InLearningAsync(user, async db =>
        {
            var answer = await db.ReviewEvents.SingleAsync(Cancellation);
            db.Entry(answer).ComplexProperty(e => e.Duration!).Property(d => d.Milliseconds).CurrentValue = 1;
            return await db.SaveChangesAsync(Cancellation);
        }));
    }

    [Fact]
    public async Task A_replay_can_rewrite_the_states_of_a_review_event()
    {
        var user = await NewUserAsync();
        await AddOneOfEachAsync(user);

        await InLearningAsync(user, async db =>
        {
            var answer = await db.ReviewEvents.SingleAsync(Cancellation);
            answer.SetStates(answer.StateAfter!, answer.StateBefore!);
            return await db.SaveChangesAsync(Cancellation);
        });

        var rewritten = await InLearningAsync(user, db => db.ReviewEvents.SingleAsync(Cancellation));
        Assert.Equal(PromptPhase.Review, rewritten.StateBefore!.Schedule.State);
        Assert.Equal(PromptPhase.New, rewritten.StateAfter!.Schedule.State);
    }

    [Fact]
    public async Task A_client_event_ID_is_unique_per_user()
    {
        var clientEventId = Guid.NewGuid();
        var (first, second) = (await NewUserAsync(), await NewUserAsync());
        await AddOneOfEachAsync(first);
        await AddOneOfEachAsync(second);

        await AppendAsync(first);
        await AppendAsync(second);

        await AssertDuplicateAsync(() => AppendAsync(first));

        Task<int> AppendAsync(UserId user) => InLearningAsync(user, async db =>
        {
            db.Append(TestRows.Answer(await db.Prompts.SingleAsync(Cancellation), clientEventId));
            return await db.SaveChangesAsync(Cancellation);
        });
    }

    [Fact]
    public async Task An_image_is_stored_once_per_user()
    {
        var (first, second) = (await NewUserAsync(), await NewUserAsync());
        await AddAsync(first);
        await AddAsync(second);

        await AssertDuplicateAsync(() => AddAsync(first));

        Task<int> AddAsync(UserId user) => fixture.AsUserAsync(user, services =>
        {
            var db = services.GetRequiredService<MediaDbContext>();
            db.Add(TestRows.Media(user));
            return db.SaveChangesAsync(Cancellation);
        });
    }

    [Fact]
    public async Task Sibling_decks_have_different_names()
    {
        var networks = DeckName.Create("Networks").Value;
        var (first, second) = (await NewUserAsync(), await NewUserAsync());
        await AddDeckAsync(first, underDefault: false);
        await AddDeckAsync(first, underDefault: true);
        await AddDeckAsync(second, underDefault: false);

        await AssertDuplicateAsync(() => AddDeckAsync(first, underDefault: false));
        await AssertDuplicateAsync(() => AddDeckAsync(first, underDefault: true));

        await InLearningAsync(first, db => db.Decks
            .Where(d => d.Name == networks)
            .ExecuteUpdateAsync(deck => deck.SetProperty(d => d.DeletedAt, TestRows.Now), Cancellation));
        await AddDeckAsync(first, underDefault: false);

        Task<int> AddDeckAsync(UserId user, bool underDefault) => InLearningAsync(user, async db =>
        {
            var parent = await db.Decks.SingleAsync(d => d.IsDefault, Cancellation);
            db.Add(Deck.Create(user, underDefault ? parent.Id : null, networks, parent.PresetId, null, TestRows.Now));
            return await db.SaveChangesAsync(Cancellation);
        });
    }

    [Theory]
    [InlineData("Prompts", false, "UserId,Suspended,State,DueAt")]
    [InlineData("ReviewEvents", false, "PromptId,AnsweredAt")]
    [InlineData("ReviewEvents", true, "UserId,ClientEventId")]
    [InlineData("Cards", true, "UserId,Type,FirstFieldHash")]
    [InlineData("Media", true, "UserId,Sha256")]
    public async Task The_required_index_exists(string table, bool unique, string columns)
    {
        var indexes = await fixture.AsUserAsync(fixture.Ada, services => services.GetRequiredService<LearningDbContext>()
            .Database.SqlQuery<string>($"""
                SELECT STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS [Value]
                FROM sys.indexes i
                JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 0
                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                WHERE OBJECT_NAME(i.object_id) = {table} AND i.is_unique = {unique}
                GROUP BY i.object_id, i.index_id
                """)
            .ToListAsync(Cancellation));

        Assert.Contains(columns, indexes);
    }

    private static async Task AssertDuplicateAsync(Func<Task> save)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(save);
        Assert.Equal(2601, Assert.IsType<SqlException>(exception.InnerException).Number);
    }

    private async Task<UserId> NewUserAsync()
    {
        var user = new UserId(Guid.NewGuid());
        await fixture.ProvisionAsync(user);
        return user;
    }

    private Task<int> AddOneOfEachAsync(UserId user) =>
        fixture.AsUserAsync(user, services => TestRows.AddOneOfEachAsync(services, user));

    private Task<T> InLearningAsync<T>(UserId user, Func<LearningDbContext, Task<T>> action) =>
        fixture.AsUserAsync(user, services => action(services.GetRequiredService<LearningDbContext>()));
}
