using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261222193735_EquipmentSet : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "EquipmentSetId",
            table: "BCard",
            type: "smallint",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "EquipmentSet",
            columns: table => new
            {
                EquipmentSetId = table.Column<short>(type: "smallint", nullable: false),
                RecoveryChance = table.Column<byte>(type: "smallint", nullable: false),
                RecoveryPercent = table.Column<byte>(type: "smallint", nullable: false),
                RecoveryMinDamagePercent = table.Column<byte>(type: "smallint", nullable: false),
                SplashChance = table.Column<byte>(type: "smallint", nullable: false),
                SplashCardId = table.Column<short>(type: "smallint", nullable: true),
                SplashPercent = table.Column<byte>(type: "smallint", nullable: false),
                SplashRadius = table.Column<byte>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EquipmentSet", x => x.EquipmentSetId);
            });

        migrationBuilder.CreateTable(
            name: "EquipmentSetPiece",
            columns: table => new
            {
                EquipmentSetPieceId = table.Column<short>(type: "smallint", nullable: false),
                EquipmentSetId = table.Column<short>(type: "smallint", nullable: false),
                ItemVNum = table.Column<short>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EquipmentSetPiece", x => x.EquipmentSetPieceId);
                table.ForeignKey(
                    name: "FK_EquipmentSetPiece_EquipmentSet_EquipmentSetId",
                    column: x => x.EquipmentSetId,
                    principalTable: "EquipmentSet",
                    principalColumn: "EquipmentSetId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EquipmentSetPiece_Item_ItemVNum",
                    column: x => x.ItemVNum,
                    principalTable: "Item",
                    principalColumn: "VNum",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BCard_EquipmentSetId",
            table: "BCard",
            column: "EquipmentSetId");

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentSetPiece_EquipmentSetId",
            table: "EquipmentSetPiece",
            column: "EquipmentSetId");

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentSetPiece_ItemVNum",
            table: "EquipmentSetPiece",
            column: "ItemVNum");

        migrationBuilder.AddForeignKey(
            name: "FK_BCard_EquipmentSet_EquipmentSetId",
            table: "BCard",
            column: "EquipmentSetId",
            principalTable: "EquipmentSet",
            principalColumn: "EquipmentSetId",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_BCard_EquipmentSet_EquipmentSetId",
            table: "BCard");

        migrationBuilder.DropTable(
            name: "EquipmentSetPiece");

        migrationBuilder.DropTable(
            name: "EquipmentSet");

        migrationBuilder.DropIndex(
            name: "IX_BCard_EquipmentSetId",
            table: "BCard");

        migrationBuilder.DropColumn(
            name: "EquipmentSetId",
            table: "BCard");
    }
}
