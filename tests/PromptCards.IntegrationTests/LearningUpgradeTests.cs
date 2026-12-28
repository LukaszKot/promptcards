using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.IntegrationTests.Users;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Persistence;
using PromptCards.SharedKernel.Users;

namespace PromptCards.IntegrationTests;

[Collection<IsolationCollection>]
public class LearningUpgradeTests(IsolationFixture fixture)
{
    private const string PreviousMigration = "20261227192251_AddDecksPresetsAndInbox";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Decks_and_presets_from_the_previous_version_get_the_defaults()
    {
        var connectionString = fixture.ConnectionStringFor("upgrade");
        await using var services = ModuleServices.Create(connectionString);
        var (before, after) = (new UserId(Guid.NewGuid()), new UserId(Guid.NewGuid()));

        await MigrateAsync(services, PreviousMigration);
        await InsertAsPreviousVersionAsync(connectionString, before);
        await MigrateAsync(services, null);
        await InsertAsPreviousVersionAsync(connectionString, after);

        var (deck, preset) = await ReadAsync(services, before);
        Assert.True(deck.IsDefault);
        Assert.True(preset.IsDefault);
        Assert.InRange(deck.CreatedAt, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1));
        AssertDefaults(preset);

        AssertDefaults((await ReadAsync(services, after)).Preset);
    }

    private static void AssertDefaults(Preset preset)
    {
        Assert.Equal(PresetOptions.CreateDefault(), preset.Options);
        Assert.Equal(FsrsParameters.Default, preset.FsrsParams);
        Assert.Equal(DesiredRetention.Default, preset.DesiredRetention);
    }

    private static async Task MigrateAsync(IServiceProvider services, string? target)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LearningDbContext>().Database.MigrateAsync(target, Cancellation);
    }

    private static async Task<(Deck Deck, Preset Preset)> ReadAsync(IServiceProvider services, UserId user)
    {
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<UserContext>().Set(user);
        var db = scope.ServiceProvider.GetRequiredService<LearningDbContext>();

        return (await db.Decks.SingleAsync(Cancellation), await db.Presets.SingleAsync(Cancellation));
    }

    private static async Task InsertAsPreviousVersionAsync(string connectionString, UserId user)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new SqlCommand(
            """
            INSERT INTO [learning].[Presets] ([Id], [UserId], [Name]) VALUES (@presetId, @userId, N'Default');
            INSERT INTO [learning].[Decks] ([Id], [UserId], [Name], [PresetId], [DeletedAt]) VALUES (NEWID(), @userId, N'Default', @presetId, NULL);
            """,
            connection);
        command.Parameters.AddWithValue("@presetId", Guid.NewGuid());
        command.Parameters.AddWithValue("@userId", user.Value);
        await command.ExecuteNonQueryAsync(Cancellation);
    }
}
