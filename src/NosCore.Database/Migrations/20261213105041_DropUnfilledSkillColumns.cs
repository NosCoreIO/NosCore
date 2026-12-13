using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261213105041_DropUnfilledSkillColumns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Duration",
            table: "Skill");

        migrationBuilder.DropColumn(
            name: "Level",
            table: "Skill");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "Duration",
            table: "Skill",
            type: "smallint",
            nullable: false,
            defaultValue: (short)0);

        migrationBuilder.AddColumn<byte>(
            name: "Level",
            table: "Skill",
            type: "smallint",
            nullable: false,
            defaultValue: (byte)0);
    }
}
