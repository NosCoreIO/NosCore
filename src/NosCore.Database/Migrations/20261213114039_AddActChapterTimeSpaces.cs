using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261213114039_AddActChapterTimeSpaces : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "FirstTimeSpaceId",
            table: "ActPart",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "TimeSpaceCount",
            table: "ActPart",
            type: "smallint",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "FirstTimeSpaceId",
            table: "ActPart");

        migrationBuilder.DropColumn(
            name: "TimeSpaceCount",
            table: "ActPart");
    }
}
