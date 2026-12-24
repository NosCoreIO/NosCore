using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261224143312_HandledReport : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "HandledReport",
            columns: table => new
            {
                ReportId = table.Column<Guid>(type: "uuid", nullable: false),
                HandledAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HandledReport", x => x.ReportId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HandledReport_HandledAt",
            table: "HandledReport",
            column: "HandledAt");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "HandledReport");
    }
}
