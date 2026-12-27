using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261227154638_RankingMonthPrizes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "ClosesMonth",
            table: "CharacterRanking",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "LastMonthAct4Points",
            table: "Character",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<short>(
            name: "LastMonthCompliment",
            table: "Character",
            type: "smallint",
            nullable: false,
            defaultValue: (short)0);

        migrationBuilder.AddColumn<long>(
            name: "LastMonthReputation",
            table: "Character",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<int>(
            name: "MonthlyAct4Points",
            table: "Character",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ClosesMonth",
            table: "CharacterRanking");

        migrationBuilder.DropColumn(
            name: "LastMonthAct4Points",
            table: "Character");

        migrationBuilder.DropColumn(
            name: "LastMonthCompliment",
            table: "Character");

        migrationBuilder.DropColumn(
            name: "LastMonthReputation",
            table: "Character");

        migrationBuilder.DropColumn(
            name: "MonthlyAct4Points",
            table: "Character");
    }
}
