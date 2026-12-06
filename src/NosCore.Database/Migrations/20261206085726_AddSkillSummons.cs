using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261206085726_AddSkillSummons : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SkillSummon",
            columns: table => new
            {
                SkillSummonId = table.Column<int>(type: "integer", nullable: false),
                SkillVNum = table.Column<short>(type: "smallint", nullable: false),
                NpcMonsterVNum = table.Column<short>(type: "smallint", nullable: false),
                Weight = table.Column<byte>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SkillSummon", x => x.SkillSummonId);
                table.ForeignKey(
                    name: "FK_SkillSummon_NpcMonster_NpcMonsterVNum",
                    column: x => x.NpcMonsterVNum,
                    principalTable: "NpcMonster",
                    principalColumn: "NpcMonsterVNum",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SkillSummon_Skill_SkillVNum",
                    column: x => x.SkillVNum,
                    principalTable: "Skill",
                    principalColumn: "SkillVNum",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SkillSummon_NpcMonsterVNum",
            table: "SkillSummon",
            column: "NpcMonsterVNum");

        migrationBuilder.CreateIndex(
            name: "IX_SkillSummon_SkillVNum",
            table: "SkillSummon",
            column: "SkillVNum");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SkillSummon");
    }
}
