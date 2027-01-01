using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCards.Learning.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261231165958_MakeCardFirstFieldUnique : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Cards_UserId_Type_FirstFieldHash",
            schema: "learning",
            table: "Cards");

        migrationBuilder.CreateIndex(
            name: "IX_Cards_UserId_Type_FirstFieldHash",
            schema: "learning",
            table: "Cards",
            columns: new[] { "UserId", "Type", "FirstFieldHash" },
            unique: true,
            filter: "[DeletedAt] IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Cards_UserId_Type_FirstFieldHash",
            schema: "learning",
            table: "Cards");

        migrationBuilder.CreateIndex(
            name: "IX_Cards_UserId_Type_FirstFieldHash",
            schema: "learning",
            table: "Cards",
            columns: new[] { "UserId", "Type", "FirstFieldHash" });
    }
}
