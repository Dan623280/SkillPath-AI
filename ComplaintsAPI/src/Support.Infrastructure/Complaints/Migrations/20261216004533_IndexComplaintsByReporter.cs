using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplaintsAPI.Infrastructure.Complaints.Migrations
{
    /// <inheritdoc />
    public partial class IndexComplaintsByReporter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_complaints_reporter_user_id_created_at_id",
                schema: "support",
                table: "complaints",
                columns: new[] { "reporter_user_id", "created_at", "id" },
                descending: new[] { false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_complaints_reporter_user_id_created_at_id",
                schema: "support",
                table: "complaints");
        }
    }
}
