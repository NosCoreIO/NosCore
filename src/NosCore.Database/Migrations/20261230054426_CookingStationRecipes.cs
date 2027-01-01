using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261230054426_CookingStationRecipes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte>(
            name: "StationSlot",
            table: "Recipe",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "StationVNum",
            table: "Recipe",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "CookingDialog",
            table: "NpcMonster",
            type: "smallint",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "StationSlot",
            table: "Recipe");

        migrationBuilder.DropColumn(
            name: "StationVNum",
            table: "Recipe");

        migrationBuilder.DropColumn(
            name: "CookingDialog",
            table: "NpcMonster");
    }
}
