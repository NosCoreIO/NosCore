using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261212083842_AddScriptRunReward : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ScriptRunReward",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ScriptId = table.Column<Guid>(type: "uuid", nullable: false),
                Order = table.Column<byte>(type: "smallint", nullable: false),
                SkillVNum = table.Column<short>(type: "smallint", nullable: true),
                ItemVNum = table.Column<short>(type: "smallint", nullable: true),
                Amount = table.Column<short>(type: "smallint", nullable: false),
                Rare = table.Column<short>(type: "smallint", nullable: false),
                Upgrade = table.Column<byte>(type: "smallint", nullable: false),
                Line = table.Column<short>(type: "smallint", nullable: true),
                Notice = table.Column<short>(type: "smallint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScriptRunReward", x => x.Id);
                table.ForeignKey(
                    name: "FK_ScriptRunReward_Item_ItemVNum",
                    column: x => x.ItemVNum,
                    principalTable: "Item",
                    principalColumn: "VNum",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScriptRunReward_Script_ScriptId",
                    column: x => x.ScriptId,
                    principalTable: "Script",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScriptRunReward_Skill_SkillVNum",
                    column: x => x.SkillVNum,
                    principalTable: "Skill",
                    principalColumn: "SkillVNum",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ScriptRunReward_ItemVNum",
            table: "ScriptRunReward",
            column: "ItemVNum");

        migrationBuilder.CreateIndex(
            name: "IX_ScriptRunReward_ScriptId",
            table: "ScriptRunReward",
            column: "ScriptId");

        migrationBuilder.CreateIndex(
            name: "IX_ScriptRunReward_SkillVNum",
            table: "ScriptRunReward",
            column: "SkillVNum");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ScriptRunReward");
    }
}
