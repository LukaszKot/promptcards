using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCards.Learning.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261227192251_AddDecksPresetsAndInbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "learning");

        migrationBuilder.CreateTable(
            name: "InboxMessages",
            schema: "learning",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Handler = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                ProcessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InboxMessages", x => new { x.MessageId, x.Handler });
            });

        migrationBuilder.CreateTable(
            name: "Presets",
            schema: "learning",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Presets", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Decks",
            schema: "learning",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                PresetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Decks", x => x.Id);
                table.ForeignKey(
                    name: "FK_Decks_Presets_PresetId",
                    column: x => x.PresetId,
                    principalSchema: "learning",
                    principalTable: "Presets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Decks_PresetId",
            schema: "learning",
            table: "Decks",
            column: "PresetId");

        migrationBuilder.CreateIndex(
            name: "IX_Decks_UserId",
            schema: "learning",
            table: "Decks",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Presets_UserId",
            schema: "learning",
            table: "Presets",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Decks",
            schema: "learning");

        migrationBuilder.DropTable(
            name: "InboxMessages",
            schema: "learning");

        migrationBuilder.DropTable(
            name: "Presets",
            schema: "learning");
    }
}
