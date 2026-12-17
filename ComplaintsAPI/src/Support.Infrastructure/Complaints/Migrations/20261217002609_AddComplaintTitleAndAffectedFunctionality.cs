using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Support.Infrastructure.Complaints.Migrations
{
    /// <inheritdoc />
    public partial class AddComplaintTitleAndAffectedFunctionality : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "affected_functionality",
                schema: "support",
                table: "complaints",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "title",
                schema: "support",
                table: "complaints",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "affected_functionality",
                schema: "support",
                table: "complaints");

            migrationBuilder.DropColumn(
                name: "title",
                schema: "support",
                table: "complaints");
        }
    }
}
