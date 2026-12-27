using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261227095939_LargeTableIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_FamilyLog_FamilyId",
            table: "FamilyLog");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerActionLog_Time",
            table: "PlayerActionLog",
            column: "Time");

        migrationBuilder.CreateIndex(
            name: "IX_Mail_Date",
            table: "Mail",
            column: "Date",
            filter: "\"BoxNumber\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_FamilyLog_FamilyId_Timestamp",
            table: "FamilyLog",
            columns: new[] { "FamilyId", "Timestamp" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_PlayerActionLog_Time",
            table: "PlayerActionLog");

        migrationBuilder.DropIndex(
            name: "IX_Mail_Date",
            table: "Mail");

        migrationBuilder.DropIndex(
            name: "IX_FamilyLog_FamilyId_Timestamp",
            table: "FamilyLog");

        migrationBuilder.CreateIndex(
            name: "IX_FamilyLog_FamilyId",
            table: "FamilyLog",
            column: "FamilyId");
    }
}
