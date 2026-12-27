using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261227121600_SingleMapDrops : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "MapId",
            table: "Drop",
            type: "smallint",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Drop_MapId",
            table: "Drop",
            column: "MapId");

        migrationBuilder.AddForeignKey(
            name: "FK_Drop_Map_MapId",
            table: "Drop",
            column: "MapId",
            principalTable: "Map",
            principalColumn: "MapId",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Drop_Map_MapId",
            table: "Drop");

        migrationBuilder.DropIndex(
            name: "IX_Drop_MapId",
            table: "Drop");

        migrationBuilder.DropColumn(
            name: "MapId",
            table: "Drop");
    }
}
