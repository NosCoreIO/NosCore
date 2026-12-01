using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261201145117_AddMasterArenaReset : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Instant>(
            name: "MasterArenaResetAt",
            table: "Character",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: NodaTime.Instant.FromUnixTimeTicks(0L));

        migrationBuilder.Sql(@"UPDATE ""Character"" SET ""MasterArenaResetAt"" = now();");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MasterArenaResetAt",
            table: "Character");
    }
}
