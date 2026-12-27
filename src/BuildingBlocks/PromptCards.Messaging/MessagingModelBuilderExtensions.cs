using Microsoft.EntityFrameworkCore;

using PromptCards.Messaging.Inbox;
using PromptCards.Messaging.Outbox;

namespace PromptCards.Messaging;

public static class MessagingModelBuilderExtensions
{
    public static ModelBuilder ApplyOutbox(this ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable("OutboxMessages");
            outbox.HasKey(message => message.Id);
            outbox.Property(message => message.Id).ValueGeneratedNever();
            outbox.Property(message => message.Type).HasMaxLength(200);
            outbox.HasIndex(message => new { message.SentAt, message.OccurredAt });
        });

    public static ModelBuilder ApplyInbox(this ModelBuilder modelBuilder) =>
        modelBuilder.Entity<InboxMessage>(inbox =>
        {
            inbox.ToTable("InboxMessages");
            inbox.HasKey(message => new { message.MessageId, message.Handler });
            inbox.Property(message => message.Handler).HasMaxLength(300);
        });
}
