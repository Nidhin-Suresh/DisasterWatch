using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DisasterWatch.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Alerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SavedLocationId = table.Column<int>(type: "INTEGER", nullable: false),
                    DisasterEventId = table.Column<int>(type: "INTEGER", nullable: false),
                    DistanceKm = table.Column<double>(type: "REAL", nullable: false),
                    IsRead = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Alerts_DisasterEvents_DisasterEventId",
                        column: x => x.DisasterEventId,
                        principalTable: "DisasterEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Alerts_SavedLocations_SavedLocationId",
                        column: x => x.SavedLocationId,
                        principalTable: "SavedLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_DisasterEventId",
                table: "Alerts",
                column: "DisasterEventId");

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_SavedLocationId_DisasterEventId",
                table: "Alerts",
                columns: new[] { "SavedLocationId", "DisasterEventId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Alerts");
        }
    }
}
