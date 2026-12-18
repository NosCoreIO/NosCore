using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261218140743_AddInstantCombatPrizeRequirement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "InstantCombatPrizeRequirement",
            columns: table => new
            {
                InstantCombatPrizeRequirementId = table.Column<short>(type: "smallint", nullable: false),
                LevelMinimum = table.Column<byte>(type: "smallint", nullable: false),
                Wave = table.Column<byte>(type: "smallint", nullable: false),
                RequiredDamage = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InstantCombatPrizeRequirement", x => x.InstantCombatPrizeRequirementId);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InstantCombatPrizeRequirement");
    }
}
