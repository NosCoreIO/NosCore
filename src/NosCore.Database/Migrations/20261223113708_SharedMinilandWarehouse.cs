using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261223113708_SharedMinilandWarehouse : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "AccountId",
            table: "Warehouse",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "ServerId",
            table: "Warehouse",
            type: "smallint",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Warehouse_AccountId_ServerId_Type",
            table: "Warehouse",
            columns: new[] { "AccountId", "ServerId", "Type" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Warehouse_Account_AccountId",
            table: "Warehouse",
            column: "AccountId",
            principalTable: "Account",
            principalColumn: "AccountId",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Warehouse_Account_AccountId",
            table: "Warehouse");

        migrationBuilder.DropIndex(
            name: "IX_Warehouse_AccountId_ServerId_Type",
            table: "Warehouse");

        migrationBuilder.DropColumn(
            name: "AccountId",
            table: "Warehouse");

        migrationBuilder.DropColumn(
            name: "ServerId",
            table: "Warehouse");
    }
}
