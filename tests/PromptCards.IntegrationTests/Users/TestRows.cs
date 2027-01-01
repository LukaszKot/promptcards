using System.Security.Cryptography;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Identity.Domain.Aggregates;
using PromptCards.Identity.Domain.ValueObjects;
using PromptCards.Identity.Infrastructure.Persistence;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.Services;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Persistence;
using PromptCards.Media.Domain.Aggregates;
using PromptCards.Media.Domain.ValueObjects;
using PromptCards.Media.Infrastructure.Persistence;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Users;

namespace PromptCards.IntegrationTests.Users;

public static class TestRows
{
    public const string McpClientId = "https://example.com/client";

    public static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    public static async Task<int> AddOneOfEachAsync(IServiceProvider services, UserId user)
    {
        var learning = services.GetRequiredService<LearningDbContext>();
        var card = Card(user, (await learning.Decks.SingleAsync()).Id);
        var prompt = Prompt.Create(card, PromptOrdinal.Create(1).Value, Content(services.GetRequiredService<IHtmlValidator>()), new NewPosition(1)).Value;
        learning.Add(card);
        learning.Add(prompt);
        learning.Append(Answer(prompt, Guid.NewGuid()));
        learning.Add(new AuditEntry(AuditEntryId.New())
        {
            UserId = user,
            ActorType = AuditActorType.McpClient,
            ActorId = ActorId.Create(McpClientId).Value,
            ActorName = ActorName.Create("Client").Value,
            Action = AuditAction.Create("create").Value,
            EntityType = AuditedEntityType.Create("card").Value,
            EntityId = AuditedEntityId.Create(card.Id.Value).Value,
            At = Now,
        });
        await learning.SaveChangesAsync();

        var identity = services.GetRequiredService<IdentityDbContext>();
        identity.Add(McpClient.Create(user, OAuthClientId.Create(McpClientId).Value, McpClientName.Create("Client").Value, Now));
        await identity.SaveChangesAsync();

        var media = services.GetRequiredService<MediaDbContext>();
        media.Add(Media(user));
        return await media.SaveChangesAsync();
    }

    public static PromptContent Content(IHtmlValidator html) =>
        new(HtmlFragment.Create("<p>Q</p>", html).Value, HtmlFragment.Create("<p>A</p>", html).Value);

    public static Card Card(UserId user, DeckId deck) => Learning.Domain.Aggregates.Card.Create(
        user, deck, CardContent.Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" }).Value, [], [Tag.Create("net::dns").Value], CardSource.Ui, new NewPosition(1), Now).Value.Card;

    public static MediaFile Media(UserId user) =>
        MediaFile.Create(
        user,
        Sha256Hash.Create(SHA256.HashData("image"u8)).Value,
        MimeType.Create("image/png").Value,
        FileSize.Create(5).Value,
        BlobPath.Create("blob").Value,
        Now);

    public static ReviewEvent Answer(Prompt prompt, Guid clientEventId)
    {
        var before = prompt.TakeSnapshot();
        prompt.Reschedule(new PromptState(
            PromptPhase.Review, null, Now.AddDays(12), 12, new MemoryState(12.5, 4.25), Now, 1, 0));
        var answer = new ReviewEvent(ReviewEventId.New())
        {
            UserId = prompt.UserId,
            PromptId = prompt.Id,
            ContentVersion = prompt.ContentVersion,
            Kind = ReviewKind.Learn,
            Rating = Rating.Easy,
            AnsweredAt = Now,
            ReceivedAt = Now,
            Duration = AnswerDuration.Create(1500).Value,
            DeviceId = DeviceId.Create("phone").Value,
            ClientEventId = ClientEventId.Create(clientEventId).Value,
        };
        answer.SetStates(before, prompt.TakeSnapshot());

        return answer;
    }
}
