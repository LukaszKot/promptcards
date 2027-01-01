using DotNet.Testcontainers.Builders;

using Microsoft.Data.SqlClient;

namespace PromptCards.IntegrationTests;

public class JobsTests(SqlServerFixture fixture) : IClassFixture<SqlServerFixture>
{
    [Fact]
    public async Task Migrate_grants_the_API_identity_read_and_write()
    {
        var connectionString = await CreateDatabaseAsync("with_api_user", "CREATE USER [id-promptcards-api] WITHOUT LOGIN;");

        Assert.Equal(0, await RunJobsAsync("migrate", fixture.NetworkConnectionString("with_api_user")));

        Assert.True(await HasAppliedMigrationsAsync(connectionString));
        Assert.Equal(1, await ScalarAsync(connectionString, "SELECT IS_ROLEMEMBER(N'db_datareader', N'id-promptcards-api')"));
        Assert.Equal(1, await ScalarAsync(connectionString, "SELECT IS_ROLEMEMBER(N'db_datawriter', N'id-promptcards-api')"));
    }

    [Fact]
    public async Task Migrate_applies_without_the_API_identity()
    {
        var connectionString = await CreateDatabaseAsync("without_api_user");

        Assert.Equal(0, await RunJobsAsync("migrate", fixture.NetworkConnectionString("without_api_user")));

        Assert.True(await HasAppliedMigrationsAsync(connectionString));
    }

    [Fact]
    public async Task Migrate_exits_non_zero_when_it_cannot_migrate()
    {
        await CreateDatabaseAsync("wrong_password");
        var connectionString = new SqlConnectionStringBuilder(fixture.NetworkConnectionString("wrong_password"))
        {
            Password = "not-the-password",
        }.ConnectionString;

        Assert.NotEqual(0, await RunJobsAsync("migrate", connectionString));
    }

    [Fact]
    public async Task Nightly_exits_zero_when_there_is_nothing_to_clean_up()
    {
        await CreateDatabaseAsync("nightly");
        Assert.Equal(0, await RunJobsAsync("migrate", fixture.NetworkConnectionString("nightly")));

        Assert.Equal(0, await RunJobsAsync("nightly", fixture.NetworkConnectionString("nightly")));
    }

    [Fact]
    public async Task Unknown_command_exits_non_zero()
    {
        await CreateDatabaseAsync("unknown_command");

        Assert.NotEqual(0, await RunJobsAsync("unknown", fixture.NetworkConnectionString("unknown_command")));
    }

    private async Task<long> RunJobsAsync(string command, string connectionString)
    {
        await using var jobs = new ContainerBuilder(fixture.JobsImage)
            .WithNetwork(fixture.Network)
            .WithCommand(command)
            .WithEnvironment("ConnectionStrings__PromptCards", connectionString)
            .Build();

        await jobs.StartAsync(TestContext.Current.CancellationToken);

        return await jobs.GetExitCodeAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> CreateDatabaseAsync(string name, string? setup = null)
    {
        await ExecuteAsync(fixture.ConnectionString, $"CREATE DATABASE [{name}];");

        var connectionString = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = name }.ConnectionString;
        if (setup is not null)
        {
            await ExecuteAsync(connectionString, setup);
        }

        return connectionString;
    }

    private static async Task<bool> HasAppliedMigrationsAsync(string connectionString) =>
        await HasAppliedMigrationsAsync(connectionString, "learning")
        && await HasAppliedMigrationsAsync(connectionString, "identity")
        && await HasAppliedMigrationsAsync(connectionString, "media");

    private static async Task<bool> HasAppliedMigrationsAsync(string connectionString, string schema) =>
        await ScalarAsync(connectionString, $"SELECT COUNT(*) FROM sys.tables WHERE name = N'__EFMigrationsHistory' AND SCHEMA_NAME(schema_id) = N'{schema}'") == 1
        && await ScalarAsync(connectionString, $"SELECT COUNT(*) FROM [{schema}].[__EFMigrationsHistory]") > 0;

    private static async Task<int> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);

        return Convert.ToInt32(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
