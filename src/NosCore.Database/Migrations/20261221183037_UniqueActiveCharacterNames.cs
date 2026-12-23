using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261221183037_UniqueActiveCharacterNames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Character_AccountId",
            table: "Character");

        migrationBuilder.CreateIndex(
            name: "IX_Character_AccountId_ServerId_Slot",
            table: "Character",
            columns: new[] { "AccountId", "ServerId", "Slot" },
            unique: true,
            filter: "\"State\" = 1");

        migrationBuilder.CreateIndex(
            name: "IX_Character_ServerId_Name",
            table: "Character",
            columns: new[] { "ServerId", "Name" },
            unique: true,
            filter: "\"State\" = 1");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Character_AccountId_ServerId_Slot",
            table: "Character");

        migrationBuilder.DropIndex(
            name: "IX_Character_ServerId_Name",
            table: "Character");

        migrationBuilder.CreateIndex(
            name: "IX_Character_AccountId",
            table: "Character",
            column: "AccountId");
    }
}
