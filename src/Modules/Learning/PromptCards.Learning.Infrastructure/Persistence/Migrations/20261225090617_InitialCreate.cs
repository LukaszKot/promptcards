using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCards.Learning.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225090617_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF DATABASE_PRINCIPAL_ID(N'id-promptcards-api') IS NOT NULL
            BEGIN
                EXEC (N'ALTER ROLE db_datareader ADD MEMBER [id-promptcards-api]');
                EXEC (N'ALTER ROLE db_datawriter ADD MEMBER [id-promptcards-api]');
            END
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF DATABASE_PRINCIPAL_ID(N'id-promptcards-api') IS NOT NULL
            BEGIN
                EXEC (N'ALTER ROLE db_datawriter DROP MEMBER [id-promptcards-api]');
                EXEC (N'ALTER ROLE db_datareader DROP MEMBER [id-promptcards-api]');
            END
            """);
    }
}
