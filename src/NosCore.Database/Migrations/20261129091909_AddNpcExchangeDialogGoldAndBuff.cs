using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261129091909_AddNpcExchangeDialogGoldAndBuff : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "CardId",
            table: "NpcExchange",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "Dialog",
            table: "NpcExchange",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "Gold",
            table: "NpcExchange",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CardId",
            table: "NpcExchange");

        migrationBuilder.DropColumn(
            name: "Dialog",
            table: "NpcExchange");

        migrationBuilder.DropColumn(
            name: "Gold",
            table: "NpcExchange");
    }
}
