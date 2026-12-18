using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Support.Infrastructure.Complaints.Migrations
{
    /// <inheritdoc />
    public partial class ClosePendingProposalsOfResolvedComplaints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE support.repair_proposals AS proposal
                SET status = 'Cerrada sin decisión'
                FROM support.complaints AS complaint
                WHERE proposal.complaint_id = complaint.id
                    AND proposal.status = 'Pendiente'
                    AND complaint.status = 'Resuelta';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE support.repair_proposals AS proposal
                SET status = 'Pendiente'
                FROM support.complaints AS complaint
                WHERE proposal.complaint_id = complaint.id
                    AND proposal.status = 'Cerrada sin decisión'
                    AND complaint.status = 'Resuelta';
                """);
        }
    }
}
