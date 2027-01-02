using System.Globalization;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

using PromptCards.Learning.Application;
using PromptCards.Learning.Application.Search;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Messaging;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Infrastructure.Persistence;

public sealed class LearningDbContext(DbContextOptions<LearningDbContext> options, UserContext userContext)
    : DbContext(options), ILearningDbContext
{
    public const string Schema = "learning";

    private const string LiveRows = "[DeletedAt] IS NULL";
    private const string DefaultRows = "[IsDefault] = 1";
    private const string RowVersion = "RowVersion";
    private const int EnumLength = 30;

    public DbSet<Deck> Decks => Set<Deck>();

    public DbSet<Preset> Presets => Set<Preset>();

    public DbSet<Card> Cards => Set<Card>();

    public DbSet<Prompt> Prompts => Set<Prompt>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public IQueryable<ReviewEvent> ReviewEvents => Set<ReviewEvent>();

    private UserId CurrentUserId => userContext.Id;

    public void Append(params IEnumerable<ReviewEvent> reviewEvents) => Set<ReviewEvent>().AddRange(reviewEvents);

    public void Remove(ReviewEvent reviewEvent) => Set<ReviewEvent>().Remove(reviewEvent);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(EnumLength);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Preset>(ConfigurePreset);
        modelBuilder.Entity<Deck>(ConfigureDeck);
        modelBuilder.Entity<Card>(ConfigureCard);
        modelBuilder.Entity<CardTag>(ConfigureCardTag);
        modelBuilder.Entity<Prompt>(ConfigurePrompt);
        modelBuilder.Entity<ReviewEvent>(ConfigureReviewEvent);
        modelBuilder.Entity<AuditEntry>(ConfigureAuditEntry);
        modelBuilder.HasDbFunction(() => LearningFunctions.SecondsBetween(default, default)).HasTranslation(arguments => new SqlFunctionExpression(
            "DATEDIFF",
            [new SqlFragmentExpression("second"), .. arguments],
            nullable: true,
            argumentsPropagateNullability: [false, true, true],
            typeof(int),
            typeMapping: null));
        modelBuilder.ApplyOutbox();
        modelBuilder.ApplyInbox();
    }

    private static string FormatSteps(IEnumerable<TimeSpan> steps) =>
        string.Join(' ', steps.Select(step => step.ToString("c", CultureInfo.InvariantCulture)));

    private static TimeSpan[] ParseSteps(string steps) =>
        [.. steps.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(step => TimeSpan.ParseExact(step, "c", CultureInfo.InvariantCulture))];

    private static void ConfigureSnapshot(ComplexPropertyBuilder<PromptSnapshot> snapshot, string column)
    {
        snapshot.ToJson(column);
        snapshot.ComplexProperty(s => s.Schedule, schedule =>
        {
            schedule.ComplexProperty(s => s.Step);
            schedule.ComplexProperty(s => s.ScheduledDays);
            schedule.ComplexProperty(s => s.Memory);
            schedule.ComplexProperty(s => s.Reps);
            schedule.ComplexProperty(s => s.Lapses);
            schedule.ComplexProperty(s => s.NewPosition);
        });
        snapshot.ComplexProperty(s => s.Overrides, overrides => overrides.Property(o => o.Flag)
            .HasConversion(flag => flag.Value, value => PromptFlag.Create(value).Value));
    }

    private void ConfigurePreset(EntityTypeBuilder<Preset> preset)
    {
        preset.ToTable("Presets");
        preset.HasKey(p => p.Id);
        preset.Property(p => p.Id).HasConversion(id => id.Value, value => PresetId.Create(value).Value).ValueGeneratedNever();
        preset.Property(p => p.UserId).HasConversion(id => id.Value, value => new UserId(value));
        preset.Property(p => p.Name).HasConversion(value => value.Value, value => PresetName.Create(value).Value).HasMaxLength(PresetName.MaxLength);
        preset.ComplexProperty(p => p.Options, options =>
        {
            options.ToJson("OptionsJson");
            options.Property(o => o.NewPerDay).HasConversion(limit => limit.Value, value => DailyLimit.Create(value).Value);
            options.Property(o => o.ReviewsPerDay).HasConversion(limit => limit.Value, value => DailyLimit.Create(value).Value);
            options.Property(o => o.LearningSteps)
                .HasConversion(steps => FormatSteps(steps.Values), value => LearningSteps.Create(ParseSteps(value)).Value);
            options.Property(o => o.RelearningSteps)
                .HasConversion(steps => FormatSteps(steps.Values), value => RelearningSteps.Create(ParseSteps(value)).Value);
            options.Property(o => o.MaximumInterval).HasConversion(interval => interval.Value, value => MaximumInterval.Create(value).Value);
            options.Property(o => o.LeechThreshold).HasConversion(threshold => threshold.Value, value => LeechThreshold.Create(value).Value);
        });
        preset.Property(p => p.FsrsParams).HasConversion(
            parameters => JsonSerializer.Serialize(parameters.Values, JsonSerializerOptions.Default),
            value => FsrsParameters.Create(JsonSerializer.Deserialize<double[]>(value, JsonSerializerOptions.Default)!).Value);
        preset.Property(p => p.DesiredRetention).HasConversion(retention => retention.Value, value => DesiredRetention.Create(value).Value);
        preset.HasIndex(p => p.UserId);
        preset.HasIndex(p => p.UserId, "IX_Presets_UserId_Default").IsUnique().HasFilter(DefaultRows);
        preset.HasQueryFilter("User", p => p.UserId == CurrentUserId);
        preset.Ignore(p => p.DomainEvents);
    }

    private void ConfigureDeck(EntityTypeBuilder<Deck> deck)
    {
        deck.ToTable("Decks");
        deck.HasKey(d => d.Id);
        deck.Property(d => d.Id).HasConversion(id => id.Value, value => DeckId.Create(value).Value).ValueGeneratedNever();
        deck.Property(d => d.UserId).HasConversion(id => id.Value, value => new UserId(value));
        deck.Property(d => d.ParentId).HasConversion(id => id!.Value, value => DeckId.Create(value).Value);
        deck.Property(d => d.Name).HasConversion(value => value.Value, value => DeckName.Create(value).Value).HasMaxLength(DeckName.MaxLength);
        deck.Property(d => d.PresetId).HasConversion(id => id.Value, value => PresetId.Create(value).Value);
        deck.HasOne<Preset>().WithMany().HasForeignKey(d => d.PresetId).OnDelete(DeleteBehavior.Restrict);
        deck.HasOne<Deck>().WithMany().HasForeignKey(d => d.ParentId).OnDelete(DeleteBehavior.Restrict);
        deck.HasIndex(d => d.UserId);
        deck.HasIndex(d => d.UserId, "IX_Decks_UserId_Default").IsUnique().HasFilter(DefaultRows);
        deck.HasIndex(d => new { d.UserId, d.ParentId, d.Name }).IsUnique().HasFilter(LiveRows);
        deck.HasQueryFilter("User", d => d.UserId == CurrentUserId);
        deck.HasQueryFilter("SoftDelete", d => d.DeletedAt == null);
        deck.Ignore(d => d.DomainEvents);
    }

    private void ConfigureCard(EntityTypeBuilder<Card> card)
    {
        card.ToTable("Cards");
        card.HasKey(c => c.Id);
        card.Property(c => c.Id).HasConversion(id => id.Value, value => CardId.Create(value).Value).ValueGeneratedNever();
        card.Property(c => c.UserId).HasConversion(id => id.Value, value => new UserId(value));
        card.Property(c => c.DeckId).HasConversion(id => id.Value, value => DeckId.Create(value).Value);
        card.ComplexProperty(c => c.Fields, fields => fields.ToJson("FieldsJson"));
        card.Property(c => c.FirstFieldHash)
            .HasConversion(hash => hash.Value.ToArray(), value => FirstFieldHash.Create(value).Value)
            .HasMaxLength(FirstFieldHash.Length)
            .IsFixedLength();
        card.Property<byte[]>(RowVersion).IsRequired().IsRowVersion();
        card.HasOne<Deck>().WithMany().HasForeignKey(c => c.DeckId).OnDelete(DeleteBehavior.Restrict);
        card.HasIndex(c => new { c.UserId, c.Type, c.FirstFieldHash }).IsUnique().HasFilter(LiveRows);
        card.HasQueryFilter("User", c => c.UserId == CurrentUserId);
        card.HasQueryFilter("SoftDelete", c => c.DeletedAt == null);
        card.Ignore(c => c.DomainEvents);
    }

    private void ConfigureCardTag(EntityTypeBuilder<CardTag> cardTag)
    {
        cardTag.ToTable("CardTags");
        cardTag.HasKey(t => new { t.CardId, t.Tag });
        cardTag.Property(t => t.CardId).HasConversion(id => id.Value, value => CardId.Create(value).Value);
        cardTag.Property(t => t.UserId).HasConversion(id => id.Value, value => new UserId(value));
        cardTag.Property(t => t.Tag).HasConversion(value => value.Value, value => Tag.Create(value).Value).HasMaxLength(Tag.MaxLength);
        cardTag.HasOne(t => t.Card).WithMany(c => c.Tags).HasForeignKey(t => t.CardId).OnDelete(DeleteBehavior.Cascade);
        cardTag.HasIndex(t => new { t.UserId, t.Tag });
        cardTag.HasQueryFilter("User", t => t.UserId == CurrentUserId);
        cardTag.HasQueryFilter("SoftDelete", t => t.Card.DeletedAt == null);
    }

    private void ConfigurePrompt(EntityTypeBuilder<Prompt> prompt)
    {
        prompt.ToTable("Prompts");
        prompt.HasKey(p => p.Id);
        prompt.Property(p => p.Id).HasConversion(id => id.Value, value => PromptId.Create(value).Value).ValueGeneratedNever();
        prompt.Property(p => p.CardId).HasConversion(id => id.Value, value => CardId.Create(value).Value);
        prompt.Property(p => p.UserId).HasConversion(id => id.Value, value => new UserId(value));
        prompt.Property(p => p.Ordinal).HasConversion(ordinal => ordinal.Value, value => PromptOrdinal.Create(value).Value);
        prompt.Property(p => p.ContentVersion).HasConversion(version => version.Value, value => ContentVersion.Create(value).Value);
        prompt.ComplexProperty(p => p.Content, content =>
        {
            content.ComplexProperty(c => c.Question, question => question.Property(q => q.Value).HasColumnName("QuestionHtml"));
            content.ComplexProperty(c => c.Answer, answer => answer.Property(a => a.Value).HasColumnName("AnswerHtml"));
        });
        prompt.ComplexProperty(p => p.Schedule, schedule =>
        {
            schedule.Property(s => s.State).HasColumnName("State");
            schedule.ComplexProperty(s => s.Step, step => step.Property(v => v.Value).HasColumnName("Step"));
            schedule.Property(s => s.DueAt).HasColumnName("DueAt");
            schedule.ComplexProperty(s => s.ScheduledDays, days => days.Property(v => v.Value).HasColumnName("ScheduledDays"));
            schedule.ComplexProperty(s => s.Memory, memory =>
            {
                memory.Property(m => m.Stability).HasColumnName("Stability");
                memory.Property(m => m.Difficulty).HasColumnName("Difficulty");
            });
            schedule.Property(s => s.LastReviewedAt).HasColumnName("LastReviewedAt");
            schedule.ComplexProperty(s => s.Reps, reps => reps.Property(v => v.Value).HasColumnName("Reps"));
            schedule.ComplexProperty(s => s.Lapses, lapses => lapses.Property(v => v.Value).HasColumnName("Lapses"));
            schedule.ComplexProperty(s => s.NewPosition, position => position.Property(v => v.Value).HasColumnName("NewPosition"));
        });
        prompt.ComplexProperty(p => p.Overrides, overrides =>
        {
            overrides.Property(o => o.Suspended).HasColumnName("Suspended");
            overrides.Property(o => o.BuriedUntil).HasColumnName("BuriedUntil");
            overrides.Property(o => o.Flag).HasConversion(flag => flag.Value, value => PromptFlag.Create(value).Value).HasColumnName("Flag");
        });
        prompt.Property<byte[]>(RowVersion).IsRequired().IsRowVersion();
        prompt.HasOne(p => p.Card).WithMany().HasForeignKey(p => p.CardId).OnDelete(DeleteBehavior.Cascade);
        prompt.HasIndex(p => new { p.UserId, p.Overrides.Suspended, p.Schedule.State, p.Schedule.DueAt })
            .HasDatabaseName("IX_Prompts_UserId_Suspended_State_DueAt");
        prompt.HasIndex(p => new { p.CardId, p.Ordinal }).IsUnique();
        prompt.HasQueryFilter("User", p => p.UserId == CurrentUserId);
        prompt.HasQueryFilter("SoftDelete", p => p.Card.DeletedAt == null);
        prompt.Ignore(p => p.DomainEvents);
    }

    private void ConfigureReviewEvent(EntityTypeBuilder<ReviewEvent> reviewEvent)
    {
        reviewEvent.ToTable("ReviewEvents");
        reviewEvent.HasKey(e => e.Id);
        reviewEvent.Property(e => e.Id).HasConversion(id => id.Value, value => ReviewEventId.Create(value).Value).ValueGeneratedNever();
        reviewEvent.Property(e => e.UserId).HasConversion(id => id.Value, value => new UserId(value));
        reviewEvent.Property(e => e.PromptId).HasConversion(id => id.Value, value => PromptId.Create(value).Value);
        reviewEvent.Property(e => e.ContentVersion).HasConversion(version => version.Value, value => ContentVersion.Create(value).Value);
        reviewEvent.Property(e => e.Reason).HasConversion(value => value!.Value, value => ReviewReason.Create(value).Value).HasMaxLength(ReviewReason.MaxLength);
        reviewEvent.Property(e => e.DeviceId).HasConversion(value => value!.Value, value => DeviceId.Create(value).Value).HasMaxLength(DeviceId.MaxLength);
        reviewEvent.Property(e => e.ClientEventId).HasConversion(id => id!.Value, value => ClientEventId.Create(value).Value);
        reviewEvent.HasOne<Prompt>().WithMany().HasForeignKey(e => e.PromptId).OnDelete(DeleteBehavior.Cascade);
        reviewEvent.HasIndex(e => new { e.PromptId, e.AnsweredAt });
        reviewEvent.HasIndex(e => new { e.UserId, e.ClientEventId }).IsUnique();
        reviewEvent.HasQueryFilter("User", e => e.UserId == CurrentUserId);

        foreach (var property in reviewEvent.Metadata.GetDeclaredProperties())
        {
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        }

        reviewEvent.ComplexProperty(e => e.Duration, duration => duration.Property(d => d.Milliseconds)
            .HasColumnName("DurationMs")
            .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw));
        reviewEvent.ComplexProperty(e => e.StateBefore, state => ConfigureSnapshot(state, "StateBeforeJson"));
        reviewEvent.ComplexProperty(e => e.StateAfter, state => ConfigureSnapshot(state, "StateAfterJson"));
    }

    private void ConfigureAuditEntry(EntityTypeBuilder<AuditEntry> auditEntry)
    {
        auditEntry.ToTable("AuditEntries");
        auditEntry.HasKey(e => e.Id);
        auditEntry.Property(e => e.Id).HasConversion(id => id.Value, value => AuditEntryId.Create(value).Value).ValueGeneratedNever();
        auditEntry.Property(e => e.UserId).HasConversion(id => id.Value, value => new UserId(value));
        auditEntry.Property(e => e.EntityId).HasConversion(id => id.Value, value => AuditedEntityId.Create(value).Value);
        auditEntry.Property(e => e.ActorId).HasConversion(id => id!.Value, value => ActorId.Create(value).Value).HasMaxLength(ActorId.MaxLength);
        auditEntry.Property(e => e.ActorName).HasConversion(value => value!.Value, value => ActorName.Create(value).Value).HasMaxLength(ActorName.MaxLength);
        auditEntry.Property(e => e.Action).HasConversion(value => value.Value, value => AuditAction.Create(value).Value).HasMaxLength(AuditAction.MaxLength);
        auditEntry.Property(e => e.EntityType).HasConversion(value => value.Value, value => AuditedEntityType.Create(value).Value).HasMaxLength(AuditedEntityType.MaxLength);
        auditEntry.HasIndex(e => new { e.UserId, e.At });
        auditEntry.HasQueryFilter("User", e => e.UserId == CurrentUserId);
    }
}
