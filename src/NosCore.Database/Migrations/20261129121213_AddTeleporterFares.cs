using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261129121213_AddTeleporterFares : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "Fare",
            table: "Teleporter",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<short>(
            name: "FareItemVNum",
            table: "Teleporter",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "MinimumHeroLevel",
            table: "Teleporter",
            type: "smallint",
            nullable: false,
            defaultValue: (byte)0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Fare",
            table: "Teleporter");

        migrationBuilder.DropColumn(
            name: "FareItemVNum",
            table: "Teleporter");

        migrationBuilder.DropColumn(
            name: "MinimumHeroLevel",
            table: "Teleporter");
    }
}
