using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261218231003_QuestRolledAmountsAndClassLinks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "ArcherNextQuestId",
            table: "Quest",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "MageNextQuestId",
            table: "Quest",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "MartialArtistNextQuestId",
            table: "Quest",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "SwordsmanNextQuestId",
            table: "Quest",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "RolledAmount",
            table: "CharacterQuestObjective",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ArcherNextQuestId",
            table: "Quest");

        migrationBuilder.DropColumn(
            name: "MageNextQuestId",
            table: "Quest");

        migrationBuilder.DropColumn(
            name: "MartialArtistNextQuestId",
            table: "Quest");

        migrationBuilder.DropColumn(
            name: "SwordsmanNextQuestId",
            table: "Quest");

        migrationBuilder.DropColumn(
            name: "RolledAmount",
            table: "CharacterQuestObjective");
    }
}
