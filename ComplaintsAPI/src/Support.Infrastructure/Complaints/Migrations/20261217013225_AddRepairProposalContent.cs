using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Support.Infrastructure.Complaints.Migrations
{
    /// <inheritdoc />
    public partial class AddRepairProposalContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "proposal",
                schema: "support",
                table: "repair_proposals",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scope",
                schema: "support",
                table: "repair_proposals",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_repair_proposals_complaint_id",
                schema: "support",
                table: "repair_proposals",
                column: "complaint_id",
                unique: true,
                filter: "status = 'Pendiente'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_repair_proposals_complaint_id",
                schema: "support",
                table: "repair_proposals");

            migrationBuilder.DropColumn(
                name: "proposal",
                schema: "support",
                table: "repair_proposals");

            migrationBuilder.DropColumn(
                name: "scope",
                schema: "support",
                table: "repair_proposals");
        }
    }
}
