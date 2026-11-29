using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261201095635_AddFamilyQuestBonus : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte>(
            name: "Bonus",
            table: "FamilyQuest",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "BonusItemVNum",
            table: "FamilyQuest",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "BonusLevel",
            table: "FamilyQuest",
            type: "smallint",
            nullable: false,
            defaultValue: (byte)0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Bonus",
            table: "FamilyQuest");

        migrationBuilder.DropColumn(
            name: "BonusItemVNum",
            table: "FamilyQuest");

        migrationBuilder.DropColumn(
            name: "BonusLevel",
            table: "FamilyQuest");
    }
}
