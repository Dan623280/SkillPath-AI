using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.LocalIdentity;
using Microsoft.EntityFrameworkCore;

namespace ComplaintsAPI.Infrastructure.Complaints;

public sealed class ComplaintsDbContext(DbContextOptions<ComplaintsDbContext> options)
    : DbContext(options)
{
    public const string Schema = "support";

    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<LocalAccount> LocalAccounts => Set<LocalAccount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {

        var account = modelBuilder.Entity<LocalAccount>();
        account.ToTable("local_accounts", Schema);
        account.HasKey(item => item.Id);
        account.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        account.Property(item => item.Email).HasColumnName("email").HasMaxLength(254).IsRequired();
        account.Property(item => item.NormalizedEmail).HasColumnName("normalized_email").HasMaxLength(254).IsRequired();
        account.Property(item => item.PasswordHash).HasColumnName("password_hash").IsRequired();
        account.Property(item => item.Role).HasColumnName("role").HasMaxLength(32).IsRequired();
        account.Property(item => item.CreatedAt).HasColumnName("created_at");
        account.HasIndex(item => item.NormalizedEmail).HasDatabaseName(LocalIdentity.LocalAccounts.EmailIndex).IsUnique();

        var complaint = modelBuilder.Entity<Complaint>();
        complaint.ToTable("complaints", Schema);
        complaint.HasKey(item => item.Id);
        complaint.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        complaint.Property(item => item.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        complaint.Property(item => item.Description).HasColumnName("description").HasMaxLength(1000).IsRequired();
        complaint.Property(item => item.Title).HasColumnName("title").HasMaxLength(Complaint.MaxTitleLength);
        complaint.Property(item => item.AffectedFunctionality).HasColumnName("affected_functionality")
            .HasMaxLength(Complaint.MaxAffectedFunctionalityLength);
        complaint.Property(item => item.CourseId).HasColumnName("course_id");
        complaint.Property(item => item.ReporterUserId).HasColumnName("reporter_user_id");
        complaint.Property(item => item.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        complaint.Property(item => item.CreatedAt).HasColumnName("created_at");
        complaint.HasIndex(item => new { item.ReporterUserId, item.CreatedAt, item.Id })
            .IsDescending(false, true, true);

        var classification = modelBuilder.Entity<Classification>();
        classification.ToTable("classifications", Schema);
        classification.HasKey(item => item.Id);
        classification.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        classification.Property(item => item.ComplaintId).HasColumnName("complaint_id");
        classification.Property(item => item.Module).HasColumnName("module").HasMaxLength(64).IsRequired();
        classification.Property(item => item.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        classification.Property(item => item.Priority).HasColumnName("priority").HasMaxLength(32).IsRequired();
        classification.Property(item => item.Confidence).HasColumnName("confidence").HasPrecision(5, 4);
        classification.Property(item => item.ClassifiedByUserId).HasColumnName("classified_by_user_id");
        classification.Property(item => item.CreatedAt).HasColumnName("created_at");
        classification.Property(item => item.Summary).HasColumnName("summary").HasMaxLength(200);
        classification.HasIndex(item => new { item.ComplaintId, item.CreatedAt });
        classification.HasOne<Complaint>().WithMany().HasForeignKey(item => item.ComplaintId)
            .OnDelete(DeleteBehavior.Restrict);

        var proposal = modelBuilder.Entity<RepairProposal>();
        proposal.ToTable("repair_proposals", Schema);
        proposal.HasKey(item => item.Id);
        proposal.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        proposal.Property(item => item.ComplaintId).HasColumnName("complaint_id");
        proposal.Property(item => item.Action).HasColumnName("action").HasMaxLength(100).IsRequired();
        proposal.Property(item => item.Diagnosis).HasColumnName("diagnosis").IsRequired();
        proposal.Property(item => item.Risk).HasColumnName("risk").IsRequired();
        proposal.Property(item => item.Evidence).HasColumnName("evidence").IsRequired();
        proposal.Property(item => item.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        proposal.Property(item => item.Version).HasColumnName("version");
        proposal.Property(item => item.CreatedAt).HasColumnName("created_at");
        proposal.Property(item => item.Proposal).HasColumnName("proposal");
        proposal.Property(item => item.Scope).HasColumnName("scope");
        proposal.HasIndex(item => new { item.ComplaintId, item.Version }).IsUnique();
        proposal.HasIndex(item => item.ComplaintId).IsUnique().HasFilter("status = 'Pendiente'");
        proposal.HasOne<Complaint>().WithMany().HasForeignKey(item => item.ComplaintId)
            .OnDelete(DeleteBehavior.Restrict);

        var approval = modelBuilder.Entity<RepairApproval>();
        approval.ToTable("repair_approvals", Schema);
        approval.HasKey(item => item.Id);
        approval.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        approval.Property(item => item.RepairProposalId).HasColumnName("repair_proposal_id");
        approval.Property(item => item.AdministratorUserId).HasColumnName("administrator_user_id");
        approval.Property(item => item.Decision).HasColumnName("decision").HasMaxLength(32).IsRequired();
        approval.Property(item => item.Reason).HasColumnName("reason");
        approval.Property(item => item.CreatedAt).HasColumnName("created_at");
        approval.Property(item => item.Operation).HasColumnName("operation").HasMaxLength(64);
        approval.Property(item => item.TargetCourseId).HasColumnName("target_course_id");
        approval.HasOne<RepairProposal>().WithOne().HasForeignKey<RepairApproval>(item => item.RepairProposalId)
            .OnDelete(DeleteBehavior.Restrict);

        var execution = modelBuilder.Entity<RepairExecution>();
        execution.ToTable("repair_executions", Schema);
        execution.HasKey(item => item.Id);
        execution.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        execution.Property(item => item.RepairApprovalId).HasColumnName("repair_approval_id");
        execution.Property(item => item.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        execution.Property(item => item.BeforeState).HasColumnName("before_state");
        execution.Property(item => item.AfterState).HasColumnName("after_state");
        execution.Property(item => item.Verification).HasColumnName("verification");
        execution.Property(item => item.StartedAt).HasColumnName("started_at");
        execution.Property(item => item.CompletedAt).HasColumnName("completed_at");
        execution.Property(item => item.Operation).HasColumnName("operation").HasMaxLength(64);
        execution.Property(item => item.ExecutedByUserId).HasColumnName("executed_by_user_id");
        execution.HasOne<RepairApproval>().WithOne().HasForeignKey<RepairExecution>(item => item.RepairApprovalId)
            .OnDelete(DeleteBehavior.Restrict);

        var auditEvent = modelBuilder.Entity<AuditEvent>();
        auditEvent.ToTable("audit_events", Schema);
        auditEvent.HasKey(item => item.Id);
        auditEvent.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        auditEvent.Property(item => item.ComplaintId).HasColumnName("complaint_id");
        auditEvent.Property(item => item.ActorUserId).HasColumnName("actor_user_id");
        auditEvent.Property(item => item.EventType).HasColumnName("event_type").HasMaxLength(80).IsRequired();
        auditEvent.Property(item => item.Details).HasColumnName("details");
        auditEvent.Property(item => item.CreatedAt).HasColumnName("created_at");
        auditEvent.HasIndex(item => new { item.ComplaintId, item.CreatedAt });
        auditEvent.HasOne<Complaint>().WithMany().HasForeignKey(item => item.ComplaintId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
