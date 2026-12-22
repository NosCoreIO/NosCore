using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261222063945_AppliedBazaarOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AppliedBazaarOperation",
            columns: table => new
            {
                BazaarOperationId = table.Column<Guid>(type: "uuid", nullable: false),
                CharacterId = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppliedBazaarOperation", x => x.BazaarOperationId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BazaarOperation_State_CreatedAt",
            table: "BazaarOperation",
            columns: new[] { "State", "CreatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AppliedBazaarOperation");

        migrationBuilder.DropIndex(
            name: "IX_BazaarOperation_State_CreatedAt",
            table: "BazaarOperation");
    }
}
