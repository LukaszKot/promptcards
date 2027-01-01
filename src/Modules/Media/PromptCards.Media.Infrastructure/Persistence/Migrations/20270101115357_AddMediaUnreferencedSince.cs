using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCards.Media.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20270101115357_AddMediaUnreferencedSince : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "UnreferencedSince",
            schema: "media",
            table: "Media",
            type: "datetimeoffset",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "UnreferencedSince",
            schema: "media",
            table: "Media");
    }
}
