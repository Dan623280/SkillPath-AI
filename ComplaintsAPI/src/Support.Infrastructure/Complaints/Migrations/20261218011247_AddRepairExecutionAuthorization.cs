using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Support.Infrastructure.Complaints.Migrations
{
    /// <inheritdoc />
    public partial class AddRepairExecutionAuthorization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "executed_by_user_id",
                schema: "support",
                table: "repair_executions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "operation",
                schema: "support",
                table: "repair_executions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "operation",
                schema: "support",
                table: "repair_approvals",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "target_course_id",
                schema: "support",
                table: "repair_approvals",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "executed_by_user_id",
                schema: "support",
                table: "repair_executions");

            migrationBuilder.DropColumn(
                name: "operation",
                schema: "support",
                table: "repair_executions");

            migrationBuilder.DropColumn(
                name: "operation",
                schema: "support",
                table: "repair_approvals");

            migrationBuilder.DropColumn(
                name: "target_course_id",
                schema: "support",
                table: "repair_approvals");
        }
    }
}
