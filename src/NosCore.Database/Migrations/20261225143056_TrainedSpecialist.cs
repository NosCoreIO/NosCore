using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261225143056_TrainedSpecialist : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TrainedSpecialist",
            columns: table => new
            {
                ItemVNum = table.Column<short>(type: "smallint", nullable: false),
                SpLevel = table.Column<byte>(type: "smallint", nullable: false),
                Upgrade = table.Column<byte>(type: "smallint", nullable: false),
                SlDamage = table.Column<short>(type: "smallint", nullable: false),
                SlDefence = table.Column<short>(type: "smallint", nullable: false),
                SlElement = table.Column<short>(type: "smallint", nullable: false),
                SlHp = table.Column<short>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TrainedSpecialist", x => x.ItemVNum);
                table.ForeignKey(
                    name: "FK_TrainedSpecialist_Item_ItemVNum",
                    column: x => x.ItemVNum,
                    principalTable: "Item",
                    principalColumn: "VNum",
                    onDelete: ReferentialAction.Restrict);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TrainedSpecialist");
    }
}
