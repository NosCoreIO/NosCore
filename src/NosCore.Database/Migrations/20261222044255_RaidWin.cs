using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261222044255_RaidWin : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RaidWin",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CharacterId = table.Column<long>(type: "bigint", nullable: false),
                RaidId = table.Column<short>(type: "smallint", nullable: false),
                LastWonAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                Wins = table.Column<byte>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RaidWin", x => x.Id);
                table.ForeignKey(
                    name: "FK_RaidWin_Character_CharacterId",
                    column: x => x.CharacterId,
                    principalTable: "Character",
                    principalColumn: "CharacterId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RaidWin_CharacterId_RaidId",
            table: "RaidWin",
            columns: new[] { "CharacterId", "RaidId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RaidWin");
    }
}
