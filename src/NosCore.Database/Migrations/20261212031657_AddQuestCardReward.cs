using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261212031657_AddQuestCardReward : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "QuestCardReward",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                QuestId = table.Column<short>(type: "smallint", nullable: false),
                CardId = table.Column<short>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuestCardReward", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuestCardReward_Card_CardId",
                    column: x => x.CardId,
                    principalTable: "Card",
                    principalColumn: "CardId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_QuestCardReward_Quest_QuestId",
                    column: x => x.QuestId,
                    principalTable: "Quest",
                    principalColumn: "QuestId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_QuestCardReward_CardId",
            table: "QuestCardReward",
            column: "CardId");

        migrationBuilder.CreateIndex(
            name: "IX_QuestCardReward_QuestId_CardId",
            table: "QuestCardReward",
            columns: new[] { "QuestId", "CardId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "QuestCardReward");
    }
}
