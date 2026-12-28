using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Identity.Domain.Aggregates;
using PromptCards.Identity.Domain.ValueObjects;
using PromptCards.Identity.Infrastructure.Persistence;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Persistence;
using PromptCards.Media.Domain.Aggregates;
using PromptCards.Media.Domain.ValueObjects;
using PromptCards.Media.Infrastructure.Persistence;
using PromptCards.Messaging.Dispatch;

namespace PromptCards.IntegrationTests.Users;

[Collection<IsolationCollection>]
public class UserIsolationTests(IsolationFixture fixture)
{
    private const string Changed = "Changed by Ada";

    public static TheoryData<IsolationCase> Cases =>
    [
        new IsolationCase<IdentityDbContext, User, DisplayName?>("users", u => u.Id, u => u.DisplayName, DisplayName.Create(Changed).Value, row => u => u.Id == row.Id),
        new IsolationCase<LearningDbContext, Preset, PresetName>("presets", p => p.UserId, p => p.Name, PresetName.Create(Changed).Value, row => p => p.Id == row.Id),
        new IsolationCase<LearningDbContext, Deck, DeckName>("decks", d => d.UserId, d => d.Name, DeckName.Create(Changed).Value, row => d => d.Id == row.Id),
        new IsolationCase<LearningDbContext, Card, string?>("cards", c => c.UserId, c => c.Fields.Front, Changed, row => c => c.Id == row.Id),
        new IsolationCase<LearningDbContext, CardTag, Tag>("card tags", t => t.UserId, t => t.Tag, Tag.Create(Changed).Value, row => t => t.CardId == row.CardId && t.Tag == row.Tag),
        new IsolationCase<LearningDbContext, Prompt, string>("prompts", p => p.UserId, p => p.Content.Question.Value, Changed, row => p => p.Id == row.Id),
        new IsolationCase<LearningDbContext, ReviewEvent, DeviceId?>("review events", e => e.UserId, e => e.DeviceId, DeviceId.Create(Changed).Value, row => e => e.Id == row.Id),
        new IsolationCase<LearningDbContext, AuditEntry, AuditAction>("audit entries", e => e.UserId, e => e.Action, AuditAction.Create(Changed).Value, row => e => e.Id == row.Id),
        new IsolationCase<IdentityDbContext, McpClient, McpClientName?>("MCP clients", c => c.UserId, c => c.Name, McpClientName.Create(Changed).Value, row => c => c.Id == row.Id),
        new IsolationCase<MediaDbContext, MediaFile, BlobPath>("media", m => m.UserId, m => m.BlobPath, BlobPath.Create(Changed).Value, row => m => m.Id == row.Id),
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_user_sees_only_their_own_rows(IsolationCase @case)
    {
        foreach (var user in new[] { fixture.Ada, fixture.Grace })
        {
            var row = Assert.Single(await fixture.AsUserAsync(user, @case.RowsAsync));

            Assert.Equal(user, @case.OwnerOf(row));
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_user_cannot_reach_another_users_row_by_id(IsolationCase @case)
    {
        var gracesRow = Assert.Single(await fixture.AsUserAsync(fixture.Grace, @case.RowsAsync));

        Assert.False(await fixture.AsUserAsync(fixture.Ada, services => @case.CanFindAsync(services, gracesRow)));
        Assert.Equal(0, await fixture.AsUserAsync(fixture.Ada, services => @case.UpdateAsync(services, gracesRow)));
        Assert.Equal(0, await fixture.AsUserAsync(fixture.Ada, services => @case.DeleteAsync(services, gracesRow)));

        var unchanged = Assert.Single(await fixture.AsUserAsync(fixture.Grace, @case.RowsAsync));
        Assert.Equal(@case.ValueOf(gracesRow), @case.ValueOf(unchanged));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_query_without_a_user_throws(IsolationCase @case) =>
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => fixture.AsUserAsync(null, @case.RowsAsync));

    [Fact]
    public async Task The_default_deck_uses_the_default_preset()
    {
        var (deck, preset) = await fixture.AsUserAsync(fixture.Ada, async services =>
        {
            var context = services.GetRequiredService<LearningDbContext>();
            return (await context.Decks.SingleAsync(TestContext.Current.CancellationToken),
                await context.Presets.SingleAsync(TestContext.Current.CancellationToken));
        });

        Assert.Equal("Default", deck.Name.Value);
        Assert.Equal("Default", preset.Name.Value);
        Assert.Equal(preset.Id, deck.PresetId);
        Assert.True(deck.IsDefault);
        Assert.True(preset.IsDefault);
    }

    [Fact]
    public async Task Handling_UserCreated_again_adds_no_more_defaults()
    {
        var messageId = Guid.NewGuid();

        Assert.Equal(DispatchOutcome.Completed, await fixture.DispatchUserCreatedAsync(fixture.Ada, messageId));
        Assert.Equal(DispatchOutcome.Completed, await fixture.DispatchUserCreatedAsync(fixture.Ada, messageId));

        Assert.Equal((1, 1), await fixture.AsUserAsync(fixture.Ada, async services =>
        {
            var context = services.GetRequiredService<LearningDbContext>();
            return (await context.Decks.CountAsync(TestContext.Current.CancellationToken),
                await context.Presets.CountAsync(TestContext.Current.CancellationToken));
        }));
    }
}
