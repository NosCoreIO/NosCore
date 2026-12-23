using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261223142848_StoryRunLevels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte>(
            name: "JobLevel",
            table: "ScriptRunReward",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Level",
            table: "ScriptRunReward",
            type: "smallint",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "JobLevel",
            table: "ScriptRunReward");

        migrationBuilder.DropColumn(
            name: "Level",
            table: "ScriptRunReward");
    }
}
