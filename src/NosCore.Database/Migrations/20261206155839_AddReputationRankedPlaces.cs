using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261206155839_AddReputationRankedPlaces : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "FirstPlace",
            table: "ReputationLevel",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "LastPlace",
            table: "ReputationLevel",
            type: "smallint",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "FirstPlace",
            table: "ReputationLevel");

        migrationBuilder.DropColumn(
            name: "LastPlace",
            table: "ReputationLevel");
    }
}
