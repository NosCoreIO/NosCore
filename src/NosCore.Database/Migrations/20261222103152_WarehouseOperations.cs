using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261222103152_WarehouseOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WarehouseOperation",
            columns: table => new
            {
                WarehouseOperationId = table.Column<Guid>(type: "uuid", nullable: false),
                Amount = table.Column<short>(type: "smallint", nullable: false),
                CreatedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WarehouseOperation", x => x.WarehouseOperationId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WarehouseOperation_CreatedAt",
            table: "WarehouseOperation",
            column: "CreatedAt");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WarehouseOperation");
    }
}
