using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCards.Learning.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228111242_AddCardsPromptsAndEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "DesiredRetention",
            schema: "learning",
            table: "Presets",
            type: "float",
            nullable: false,
            defaultValue: 0.9);

        migrationBuilder.AddColumn<string>(
            name: "FsrsParams",
            schema: "learning",
            table: "Presets",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "[0.212,1.2931,2.3065,8.2956,6.4133,0.8334,3.0194,0.001,1.8722,0.1666,0.796,1.4835,0.0614,0.2629,1.6483,0.6014,1.8729,0.5425,0.0912,0.0658,0.1542]");

        migrationBuilder.AddColumn<bool>(
            name: "IsDefault",
            schema: "learning",
            table: "Presets",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "OptionsJson",
            schema: "learning",
            table: "Presets",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: """{"BuryInterdayLearning":true,"BuryNew":true,"BuryReviews":true,"InterdayLearningMix":"Mixed","LeechAction":"TagAndSuspend","LeechThreshold":8,"MaximumInterval":36500,"NewIgnoresReviewLimit":false,"NewMix":"Mixed","NewPerDay":20,"ReviewsPerDay":200,"LearningSteps":["0:01:00","0:10:00"],"RelearningSteps":["0:10:00"]}""");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CreatedAt",
            schema: "learning",
            table: "Decks",
            type: "datetimeoffset",
            nullable: false,
            defaultValueSql: "SYSDATETIMEOFFSET()");

        migrationBuilder.AddColumn<string>(
            name: "Description",
            schema: "learning",
            table: "Decks",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsDefault",
            schema: "learning",
            table: "Decks",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "ParentId",
            schema: "learning",
            table: "Decks",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.Sql("UPDATE [learning].[Presets] SET [IsDefault] = 1 WHERE [Name] = N'Default';");
        migrationBuilder.Sql("UPDATE [learning].[Decks] SET [IsDefault] = 1 WHERE [Name] = N'Default';");

        migrationBuilder.CreateTable(
            name: "AuditEntries",
            schema: "learning",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ActorType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                ActorId = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                ActorName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DiffJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Cards",
            schema: "learning",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DeckId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                FirstFieldHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                Source = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                FieldsJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Cards", x => x.Id);
                table.ForeignKey(
                    name: "FK_Cards_Decks_DeckId",
                    column: x => x.DeckId,
                    principalSchema: "learning",
                    principalTable: "Decks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CardTags",
            schema: "learning",
            columns: table => new
            {
                CardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Tag = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CardTags", x => new { x.CardId, x.Tag });
                table.ForeignKey(
                    name: "FK_CardTags_Cards_CardId",
                    column: x => x.CardId,
                    principalSchema: "learning",
                    principalTable: "Cards",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Prompts",
            schema: "learning",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Ordinal = table.Column<int>(type: "int", nullable: false),
                ContentVersion = table.Column<int>(type: "int", nullable: false),
                QuestionHtml = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AnswerHtml = table.Column<string>(type: "nvarchar(max)", nullable: false),
                State = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Step = table.Column<int>(type: "int", nullable: true),
                DueAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ScheduledDays = table.Column<int>(type: "int", nullable: false),
                Stability = table.Column<double>(type: "float", nullable: true),
                Difficulty = table.Column<double>(type: "float", nullable: true),
                LastReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Reps = table.Column<int>(type: "int", nullable: false),
                Lapses = table.Column<int>(type: "int", nullable: false),
                NewPosition = table.Column<int>(type: "int", nullable: true),
                Suspended = table.Column<bool>(type: "bit", nullable: false),
                BuriedUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Flag = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Prompts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Prompts_Cards_CardId",
                    column: x => x.CardId,
                    principalSchema: "learning",
                    principalTable: "Cards",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReviewEvents",
            schema: "learning",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PromptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ContentVersion = table.Column<int>(type: "int", nullable: false),
                Kind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                Rating = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                AnsweredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DurationMs = table.Column<int>(type: "int", nullable: true),
                DeviceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                ClientEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                StateAfterJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                StateBeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReviewEvents_Prompts_PromptId",
                    column: x => x.PromptId,
                    principalSchema: "learning",
                    principalTable: "Prompts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Presets_UserId_Default",
            schema: "learning",
            table: "Presets",
            column: "UserId",
            unique: true,
            filter: "[IsDefault] = 1");

        migrationBuilder.CreateIndex(
            name: "IX_Decks_ParentId",
            schema: "learning",
            table: "Decks",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_Decks_UserId_Default",
            schema: "learning",
            table: "Decks",
            column: "UserId",
            unique: true,
            filter: "[IsDefault] = 1");

        migrationBuilder.CreateIndex(
            name: "IX_Decks_UserId_ParentId_Name",
            schema: "learning",
            table: "Decks",
            columns: new[] { "UserId", "ParentId", "Name" },
            unique: true,
            filter: "[DeletedAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_UserId_At",
            schema: "learning",
            table: "AuditEntries",
            columns: new[] { "UserId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_Cards_DeckId",
            schema: "learning",
            table: "Cards",
            column: "DeckId");

        migrationBuilder.CreateIndex(
            name: "IX_Cards_UserId_Type_FirstFieldHash",
            schema: "learning",
            table: "Cards",
            columns: new[] { "UserId", "Type", "FirstFieldHash" });

        migrationBuilder.CreateIndex(
            name: "IX_CardTags_UserId_Tag",
            schema: "learning",
            table: "CardTags",
            columns: new[] { "UserId", "Tag" });

        migrationBuilder.CreateIndex(
            name: "IX_Prompts_CardId_Ordinal",
            schema: "learning",
            table: "Prompts",
            columns: new[] { "CardId", "Ordinal" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Prompts_UserId_Suspended_State_DueAt",
            schema: "learning",
            table: "Prompts",
            columns: new[] { "UserId", "Suspended", "State", "DueAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ReviewEvents_PromptId_AnsweredAt",
            schema: "learning",
            table: "ReviewEvents",
            columns: new[] { "PromptId", "AnsweredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ReviewEvents_UserId_ClientEventId",
            schema: "learning",
            table: "ReviewEvents",
            columns: new[] { "UserId", "ClientEventId" },
            unique: true,
            filter: "[ClientEventId] IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_Decks_Decks_ParentId",
            schema: "learning",
            table: "Decks",
            column: "ParentId",
            principalSchema: "learning",
            principalTable: "Decks",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Decks_Decks_ParentId",
            schema: "learning",
            table: "Decks");

        migrationBuilder.DropTable(
            name: "AuditEntries",
            schema: "learning");

        migrationBuilder.DropTable(
            name: "CardTags",
            schema: "learning");

        migrationBuilder.DropTable(
            name: "ReviewEvents",
            schema: "learning");

        migrationBuilder.DropTable(
            name: "Prompts",
            schema: "learning");

        migrationBuilder.DropTable(
            name: "Cards",
            schema: "learning");

        migrationBuilder.DropIndex(
            name: "IX_Presets_UserId_Default",
            schema: "learning",
            table: "Presets");

        migrationBuilder.DropIndex(
            name: "IX_Decks_ParentId",
            schema: "learning",
            table: "Decks");

        migrationBuilder.DropIndex(
            name: "IX_Decks_UserId_Default",
            schema: "learning",
            table: "Decks");

        migrationBuilder.DropIndex(
            name: "IX_Decks_UserId_ParentId_Name",
            schema: "learning",
            table: "Decks");

        migrationBuilder.DropColumn(
            name: "DesiredRetention",
            schema: "learning",
            table: "Presets");

        migrationBuilder.DropColumn(
            name: "FsrsParams",
            schema: "learning",
            table: "Presets");

        migrationBuilder.DropColumn(
            name: "IsDefault",
            schema: "learning",
            table: "Presets");

        migrationBuilder.DropColumn(
            name: "OptionsJson",
            schema: "learning",
            table: "Presets");

        migrationBuilder.DropColumn(
            name: "CreatedAt",
            schema: "learning",
            table: "Decks");

        migrationBuilder.DropColumn(
            name: "Description",
            schema: "learning",
            table: "Decks");

        migrationBuilder.DropColumn(
            name: "IsDefault",
            schema: "learning",
            table: "Decks");

        migrationBuilder.DropColumn(
            name: "ParentId",
            schema: "learning",
            table: "Decks");
    }
}
