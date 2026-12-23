using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261223113227_MinigameBoxes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MinigameBox",
            columns: table => new
            {
                MinigameBoxId = table.Column<short>(type: "smallint", nullable: false),
                MinigameVNum = table.Column<short>(type: "smallint", nullable: false),
                Level = table.Column<byte>(type: "smallint", nullable: false),
                DurabilityCost = table.Column<short>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MinigameBox", x => x.MinigameBoxId);
                table.ForeignKey(
                    name: "FK_MinigameBox_Item_MinigameVNum",
                    column: x => x.MinigameVNum,
                    principalTable: "Item",
                    principalColumn: "VNum",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MinigameBox_MinigameVNum",
            table: "MinigameBox",
            column: "MinigameVNum");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MinigameBox");
    }
}
