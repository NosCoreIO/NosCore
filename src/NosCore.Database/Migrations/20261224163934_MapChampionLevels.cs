using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261224163934_MapChampionLevels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte>(
            name: "MaximumHeroLevel",
            table: "Map",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "MinimumHeroLevel",
            table: "Map",
            type: "smallint",
            nullable: false,
            defaultValue: (byte)0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MaximumHeroLevel",
            table: "Map");

        migrationBuilder.DropColumn(
            name: "MinimumHeroLevel",
            table: "Map");
    }
}
