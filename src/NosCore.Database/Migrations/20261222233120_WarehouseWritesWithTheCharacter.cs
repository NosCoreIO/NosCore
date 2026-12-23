using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261222233120_WarehouseWritesWithTheCharacter : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WarehouseOperation");

        migrationBuilder.DropIndex(
            name: "IX_WarehouseItem_WarehouseId",
            table: "WarehouseItem");

        migrationBuilder.DropIndex(
            name: "IX_Warehouse_CharacterId",
            table: "Warehouse");

        migrationBuilder.DropIndex(
            name: "IX_Warehouse_FamilyId",
            table: "Warehouse");

        migrationBuilder.AddColumn<uint>(
            name: "xmin",
            table: "ItemInstance",
            type: "xid",
            rowVersion: true,
            nullable: false,
            defaultValue: 0u);

        migrationBuilder.CreateIndex(
            name: "IX_WarehouseItem_WarehouseId_Slot",
            table: "WarehouseItem",
            columns: new[] { "WarehouseId", "Slot" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Warehouse_CharacterId_Type",
            table: "Warehouse",
            columns: new[] { "CharacterId", "Type" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Warehouse_FamilyId_Type",
            table: "Warehouse",
            columns: new[] { "FamilyId", "Type" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WarehouseItem_WarehouseId_Slot",
            table: "WarehouseItem");

        migrationBuilder.DropIndex(
            name: "IX_Warehouse_CharacterId_Type",
            table: "Warehouse");

        migrationBuilder.DropIndex(
            name: "IX_Warehouse_FamilyId_Type",
            table: "Warehouse");

        migrationBuilder.DropColumn(
            name: "xmin",
            table: "ItemInstance");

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
            name: "IX_WarehouseItem_WarehouseId",
            table: "WarehouseItem",
            column: "WarehouseId");

        migrationBuilder.CreateIndex(
            name: "IX_Warehouse_CharacterId",
            table: "Warehouse",
            column: "CharacterId");

        migrationBuilder.CreateIndex(
            name: "IX_Warehouse_FamilyId",
            table: "Warehouse",
            column: "FamilyId");

        migrationBuilder.CreateIndex(
            name: "IX_WarehouseOperation_CreatedAt",
            table: "WarehouseOperation",
            column: "CreatedAt");
    }
}
