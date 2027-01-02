using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCards.Learning.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20270102114418_AddCardSearchText : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SearchText",
            schema: "learning",
            table: "Cards",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql(
            """
            UPDATE card
            SET SearchText = CONCAT_WS(NCHAR(10), fields.Front, fields.Back, fields.Text, fields.Extra)
            FROM learning.Cards card
            CROSS APPLY OPENJSON(card.FieldsJson) WITH (
                Front nvarchar(max), Back nvarchar(max), Text nvarchar(max), Extra nvarchar(max)) fields;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SearchText",
            schema: "learning",
            table: "Cards");
    }
}
