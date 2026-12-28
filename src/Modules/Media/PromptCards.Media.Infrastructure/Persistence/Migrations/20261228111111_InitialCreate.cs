using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCards.Media.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228111111_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "media");

        migrationBuilder.CreateTable(
            name: "Media",
            schema: "media",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Sha256 = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                Mime = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Size = table.Column<long>(type: "bigint", nullable: false),
                BlobPath = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Media", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Media_UserId_Sha256",
            schema: "media",
            table: "Media",
            columns: new[] { "UserId", "Sha256" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Media",
            schema: "media");
    }
}
