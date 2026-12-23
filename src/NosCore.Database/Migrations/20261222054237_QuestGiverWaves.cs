using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261222054237_QuestGiverWaves : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte>(
            name: "QuestWaveSize",
            table: "NpcMonster",
            type: "smallint",
            nullable: false,
            defaultValue: (byte)0);

        migrationBuilder.AddColumn<short>(
            name: "SummonsForQuestId",
            table: "NpcMonster",
            type: "smallint",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "QuestWaveSize",
            table: "NpcMonster");

        migrationBuilder.DropColumn(
            name: "SummonsForQuestId",
            table: "NpcMonster");
    }
}
