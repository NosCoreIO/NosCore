using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261225112102_MonthlyRankings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Instant>(
            name: "JoinedAt",
            table: "FamilyCharacter",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "LastMonthExperience",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "LastMonthPvpPoints",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "MonthlyExperience",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "MonthlyPvpPoints",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Instant>(
            name: "RankingMonthAt",
            table: "Family",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: NodaTime.Instant.FromUnixTimeTicks(0L));

        migrationBuilder.AddColumn<Instant>(
            name: "LastOnlineAt",
            table: "Character",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "MonthlyReputation",
            table: "Character",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<Instant>(
            name: "RankingMonthAt",
            table: "Character",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: NodaTime.Instant.FromUnixTimeTicks(0L));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "JoinedAt",
            table: "FamilyCharacter");

        migrationBuilder.DropColumn(
            name: "LastMonthExperience",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "LastMonthPvpPoints",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "MonthlyExperience",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "MonthlyPvpPoints",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "RankingMonthAt",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "LastOnlineAt",
            table: "Character");

        migrationBuilder.DropColumn(
            name: "MonthlyReputation",
            table: "Character");

        migrationBuilder.DropColumn(
            name: "RankingMonthAt",
            table: "Character");
    }
}
