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
        migrationBuilder.Sql("""
            DELETE FROM "RecipeItem" WHERE "RecipeId" IN (SELECT "RecipeId" FROM "Recipe" WHERE "StationVNum" IS NOT NULL);
            DELETE FROM "Recipe" WHERE "StationVNum" IS NOT NULL;
            """);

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
