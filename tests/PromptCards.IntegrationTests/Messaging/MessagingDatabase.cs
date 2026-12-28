using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.IntegrationTests.Messaging;

internal sealed class MessagingDatabase
{
    private readonly string _connectionString;

    private MessagingDatabase(string connectionString) => _connectionString = connectionString;

    public static async Task<MessagingDatabase> CreateAsync(SqlServerFixture sqlServer)
    {
        var database = new MessagingDatabase(new SqlConnectionStringBuilder(sqlServer.ConnectionString)
        {
            InitialCatalog = $"messaging_{Guid.NewGuid():N}",
        }.ConnectionString);
        await using var services = database.CreateServices();
        await services.WidgetsAsync(context => context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken));
        await services.JournalAsync(async context =>
        {
            await context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(TestContext.Current.CancellationToken);
            return true;
        });

        return database;
    }

    public ServiceProvider CreateServices(
        Action<IServiceCollection>? configureServices = null,
        Action<DbContextOptionsBuilder>? configureOptions = null) =>
        TestModuleServices.Create(
            options =>
            {
                options.UseSqlServer(_connectionString, sql => sql.EnableRetryOnFailure());
                configureOptions?.Invoke(options);
            },
            configureServices);
}
