using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261224103213_AddLandOfLifeTime : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "LandOfLifeMinutes",
            table: "Character",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Instant>(
            name: "LandOfLifeResetAt",
            table: "Character",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: NodaTime.Instant.FromUnixTimeTicks(0L));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LandOfLifeMinutes",
            table: "Character");

        migrationBuilder.DropColumn(
            name: "LandOfLifeResetAt",
            table: "Character");
    }
}
