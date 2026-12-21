using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261221011405_TimeSpaceSpecialistsAndExchangeBonus : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "BonusAmount",
            table: "NpcExchange",
            type: "smallint",
            nullable: false,
            defaultValue: (short)0);

        migrationBuilder.AddColumn<short>(
            name: "BonusItemVNum",
            table: "NpcExchange",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "TransformsOnlyInTimeSpace",
            table: "Item",
            type: "smallint",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BonusAmount",
            table: "NpcExchange");

        migrationBuilder.DropColumn(
            name: "BonusItemVNum",
            table: "NpcExchange");

        migrationBuilder.DropColumn(
            name: "TransformsOnlyInTimeSpace",
            table: "Item");
    }
}
