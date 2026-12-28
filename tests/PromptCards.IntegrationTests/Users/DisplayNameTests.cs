using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Identity.Infrastructure.Persistence;
using PromptCards.SharedKernel.Users;

namespace PromptCards.IntegrationTests.Users;

[Collection<IsolationCollection>]
public class DisplayNameTests(IsolationFixture fixture)
{
    private const string PreviousMigration = "20261227192251_InitialCreate";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static TheoryData<string> Unusable => ["", " ", new string('a', 257)];

    [Fact]
    public async Task The_name_from_the_token_is_kept()
    {
        var user = new UserId(Guid.NewGuid());

        await fixture.ProvisionAsync(user, "Ada Lovelace");

        Assert.Equal("Ada Lovelace", await ReadNameAsync(user));
    }

    [Theory]
    [MemberData(nameof(Unusable))]
    public async Task A_name_that_cannot_be_used_does_not_block_the_user(string name)
    {
        var user = new UserId(Guid.NewGuid());

        await fixture.ProvisionAsync(user, name);

        Assert.Null(await ReadNameAsync(user));
    }

    [Fact]
    public async Task Blank_names_from_the_previous_version_are_cleared()
    {
        var connectionString = fixture.ConnectionStringFor("identity-upgrade");
        await using var services = ModuleServices.Create(connectionString);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await db.Database.MigrateAsync(PreviousMigration, Cancellation);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO [identity].[Users] ([Id], [DisplayName], [TimeZone], [DayStartHour]) VALUES (NEWID(), N' ', N'UTC', 4), (NEWID(), N'Ada', N'UTC', 4);",
            Cancellation);

        await db.Database.MigrateAsync(Cancellation);

        var names = await db.Users.IgnoreQueryFilters().Select(user => user.DisplayName).ToListAsync(Cancellation);
        Assert.Equal([null, "Ada"], names.Select(name => name?.Value).Order());
    }

    private Task<string?> ReadNameAsync(UserId user) => fixture.AsUserAsync(user, async services =>
        (await services.GetRequiredService<IdentityDbContext>().Users.SingleAsync(Cancellation)).DisplayName?.Value);
}
