using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261226113048_FamilyRankingWinners : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ExperienceLeadMonths",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "PvpLeadMonths",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Instant>(
            name: "RankingClosedAt",
            table: "Family",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: NodaTime.Instant.FromUnixTimeTicks(0L));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ExperienceLeadMonths",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "PvpLeadMonths",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "RankingClosedAt",
            table: "Family");
    }
}
