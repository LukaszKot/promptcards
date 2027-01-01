using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Persistence;
using PromptCards.Messaging.Dispatch;
using PromptCards.SharedKernel.Users;

namespace PromptCards.IntegrationTests.Users;

[Collection<IsolationCollection>]
public class DefaultsTests(IsolationFixture fixture)
{
    [Fact]
    public async Task A_preset_created_before_the_defaults_does_not_prevent_them()
    {
        var user = new UserId(Guid.NewGuid());
        await fixture.AsUserAsync(user, services =>
        {
            var db = services.GetRequiredService<LearningDbContext>();
            db.Add(Preset.Create(user, PresetName.Create("Early").Value));

            return db.SaveChangesAsync();
        });

        Assert.Equal(DispatchOutcome.Completed, await fixture.DispatchUserCreatedAsync(user, Guid.NewGuid()));

        Assert.Equal((1, 2), await fixture.AsUserAsync(user, async services =>
        {
            var db = services.GetRequiredService<LearningDbContext>();

            return (await db.Decks.CountAsync(deck => deck.IsDefault), await db.Presets.CountAsync());
        }));
    }
}
