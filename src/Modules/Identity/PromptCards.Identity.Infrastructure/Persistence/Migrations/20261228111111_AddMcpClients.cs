using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCards.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228111111_AddMcpClients : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE [identity].[Users] SET [DisplayName] = NULL WHERE [DisplayName] = N'';");

        migrationBuilder.CreateTable(
            name: "McpClients",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClientId = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                LastUsedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_McpClients", x => x.Id);
                table.ForeignKey(
                    name: "FK_McpClients_Users_UserId",
                    column: x => x.UserId,
                    principalSchema: "identity",
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_McpClients_UserId_ClientId",
            schema: "identity",
            table: "McpClients",
            columns: new[] { "UserId", "ClientId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "McpClients",
            schema: "identity");
    }
}
