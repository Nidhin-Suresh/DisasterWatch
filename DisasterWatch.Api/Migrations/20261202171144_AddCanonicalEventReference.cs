using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DisasterWatch.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCanonicalEventReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CanonicalEventId",
                table: "DisasterEvents",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DisasterEvents_CanonicalEventId",
                table: "DisasterEvents",
                column: "CanonicalEventId");

            migrationBuilder.AddForeignKey(
                name: "FK_DisasterEvents_DisasterEvents_CanonicalEventId",
                table: "DisasterEvents",
                column: "CanonicalEventId",
                principalTable: "DisasterEvents",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DisasterEvents_DisasterEvents_CanonicalEventId",
                table: "DisasterEvents");

            migrationBuilder.DropIndex(
                name: "IX_DisasterEvents_CanonicalEventId",
                table: "DisasterEvents");

            migrationBuilder.DropColumn(
                name: "CanonicalEventId",
                table: "DisasterEvents");
        }
    }
}
