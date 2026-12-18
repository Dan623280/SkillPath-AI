using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.Complaints;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace ComplaintsAPI.Tests;

public sealed class PostgresWorkflowTests
{
    [LocalPostgresFact]
    public async Task WorkflowCommitsTogetherAndRollsBackIfAuditCannotBeSaved()
    {
        var connection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable(LocalPostgresFactAttribute.ConnectionVariable)!);
        await using var admin = new NpgsqlConnection(connection.ConnectionString);
        await admin.OpenAsync();
        var testDatabase = $"support_workflow_test_{Guid.NewGuid():N}";
        await ExecuteAsync(admin, $"""CREATE DATABASE "{testDatabase}" """);

        try
        {
            connection.Database = testDatabase;
            connection.Pooling = false;
            var options = new DbContextOptionsBuilder<ComplaintsDbContext>()
                .UseNpgsql(connection.ConnectionString, postgres =>
                    postgres.MigrationsHistoryTable("__EFMigrationsHistory", ComplaintsDbContext.Schema))
                .Options;
            var userId = Guid.NewGuid();
            var adminId = Guid.NewGuid();
            Complaint first;
            Complaint second;
            Guid receivedAuditId;

            await using (var setup = new ComplaintsDbContext(options))
            {
                var legacyId = Guid.NewGuid();
                var migrator = setup.GetService<IMigrator>();
                await migrator.MigrateAsync("20261216235643_AddClassificationSummary");
                await setup.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO support.complaints (id, kind, description, status, created_at, reporter_user_id)
                    VALUES ({legacyId}, {"Queja"}, {"Incidencia creada antes de HU-26."},
                            {ComplaintStatuses.Received}, {DateTimeOffset.UtcNow}, {userId})
                    """);
                await migrator.MigrateAsync("20261217013225_AddRepairProposalContent");
                var orphanedComplaintId = Guid.NewGuid();
                var orphanedProposalId = Guid.NewGuid();
                await setup.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO support.complaints (id, kind, description, status, created_at, reporter_user_id)
                    VALUES ({orphanedComplaintId}, {"Queja"}, {"Incidencia resuelta antes del cierre de propuestas."},
                            {ComplaintStatuses.Resolved}, {DateTimeOffset.UtcNow}, {userId});
                    INSERT INTO support.repair_proposals (id, complaint_id, action, diagnosis, risk, evidence, status, version, created_at)
                    VALUES ({orphanedProposalId}, {orphanedComplaintId}, {"Revisión"}, {"Posible error"}, {"Bajo"}, {"Incidencia"},
                            {RepairProposal.Pending}, {1}, {DateTimeOffset.UtcNow});
                    """);
                await setup.Database.MigrateAsync();
                var backfilled = await setup.Set<RepairProposal>().AsNoTracking().SingleAsync(item => item.Id == orphanedProposalId);
                Assert.Equal(RepairProposal.ClosedWithoutDecision, backfilled.Status);
                var legacy = await setup.Complaints.AsNoTracking().SingleAsync(item => item.Id == legacyId);
                Assert.Equal("Incidencia creada antes de HU-26.", legacy.Description);
                Assert.Null(legacy.Title);
                Assert.Null(legacy.AffectedFunctionality);
                var repository = new PostgresComplaintRepository(setup);
                var register = new RegisterComplaint(repository);
                first = Assert.IsType<Complaint>((await register.ExecuteAsync(
                    userId, "Queja", "Primer curso", "El primer curso aparece vacío en el catálogo.", "Catálogo", null, CancellationToken.None)).Complaint);
                second = Assert.IsType<Complaint>((await register.ExecuteAsync(
                    userId, "Queja", "Segundo curso", "El segundo curso aparece vacío en el catálogo.", "Catálogo", null, CancellationToken.None)).Complaint);
                receivedAuditId = Assert.Single(await repository.ReadHistoryAsync(second.Id, CancellationToken.None)).Id;
            }

            await using (var context = new ComplaintsDbContext(options))
            {
                var repository = new PostgresComplaintRepository(context);
                var result = await new ClassifyComplaint(repository).ExecuteAsync(
                    first.Id, adminId, "Learning", "Alta", CancellationToken.None);
                Assert.Equal(ClassificationOutcome.Saved, result.Outcome);
            }

            await using (var context = new ComplaintsDbContext(options))
            {
                var repository = new PostgresComplaintRepository(context);
                var now = DateTimeOffset.UtcNow;
                var classification = new Classification(
                    Guid.NewGuid(), second.Id, "Learning", "Queja", "Alta", null, adminId, now);
                var duplicateAudit = new AuditEvent(receivedAuditId, second.Id, adminId,
                    ComplaintStatuses.Classified, null, now);

                await Assert.ThrowsAsync<DbUpdateException>(() => repository.SaveClassificationAsync(
                    classification, ComplaintStatuses.Received, duplicateAudit, CancellationToken.None));
            }

            await using (var context = new ComplaintsDbContext(options))
            {
                var repository = new PostgresComplaintRepository(context);
                var change = new ChangeComplaintStatus(repository);
                var started = await change.ExecuteAsync(first.Id, adminId, ComplaintStatuses.InProgress, null, default);
                Assert.Equal(StatusChangeOutcome.Saved, started.Outcome);
                var now = DateTimeOffset.UtcNow;
                context.Set<RepairProposal>().Add(new RepairProposal(Guid.NewGuid(), first.Id, "Revisión",
                    "Posible error", "Bajo", first.Description, RepairProposal.Pending, 1, now));
                await context.SaveChangesAsync();
                var duplicateClose = new AuditEvent(receivedAuditId, first.Id, adminId,
                    ComplaintStatuses.Resolved, "Cierre de prueba", now);
                await Assert.ThrowsAsync<DbUpdateException>(() => repository.SaveStatusChangeAsync(
                    ComplaintStatuses.InProgress, ComplaintStatuses.Resolved, duplicateClose, default));
            }

            await using (var context = new ComplaintsDbContext(options))
            {
                var repository = new PostgresComplaintRepository(context);
                Assert.Equal(ComplaintStatuses.InProgress, (await repository.FindAsync(first.Id, null, default))!.Status);
                var pendingProposal = Assert.Single(await repository.ListProposalsAsync(first.Id, default));
                Assert.Equal(RepairProposal.Pending, pendingProposal.Proposal.Status);
                var resolved = await new ChangeComplaintStatus(repository).ExecuteAsync(first.Id, adminId, ComplaintStatuses.Resolved,
                    "Se restauró el curso en el catálogo.", default);
                Assert.Equal(StatusChangeOutcome.Saved, resolved.Outcome);
            }

            await using (var context = new ComplaintsDbContext(options))
            {
                var repository = new PostgresComplaintRepository(context);
                var duplicateAudit = new AuditEvent(receivedAuditId, second.Id, adminId,
                    ComplaintStatuses.InProgress, null, DateTimeOffset.UtcNow);

                await Assert.ThrowsAsync<DbUpdateException>(() => repository.SaveStatusChangeAsync(
                    ComplaintStatuses.Received, ComplaintStatuses.InProgress, duplicateAudit, default));
            }

            await using (var verification = new ComplaintsDbContext(options))
            {
                var repository = new PostgresComplaintRepository(verification);
                Assert.Equal(ComplaintStatuses.Resolved,
                    (await repository.FindAsync(first.Id, userId, CancellationToken.None))!.Status);
                var history = await repository.ReadHistoryAsync(first.Id, default);
                Assert.Equal(5, history.Count);
                var closed = Assert.Single(await repository.ListProposalsAsync(first.Id, default));
                Assert.Equal(RepairProposal.ClosedWithoutDecision, closed.Proposal.Status);
                Assert.Null(closed.Decision);
                Assert.Contains(history, entry => entry.EventType == RepairProposal.ClosedAuditEventType && entry.ActorUserId == adminId);
                var resolved = Assert.Single(history, entry => entry.EventType == ComplaintStatuses.Resolved);
                Assert.Equal(adminId, resolved.ActorUserId);
                Assert.Equal("Se restauró el curso en el catálogo.", resolved.Details);
                Assert.True(resolved.CreatedAt >= first.CreatedAt);
                Assert.Single(await verification.Set<Classification>().Where(item => item.ComplaintId == first.Id).ToListAsync());
                var stored = await repository.FindAsync(first.Id, userId, CancellationToken.None);
                Assert.Equal("Primer curso", stored!.Title);
                Assert.Equal("Catálogo", stored.AffectedFunctionality);
                Assert.Equal(ComplaintStatuses.Received,
                    (await repository.FindAsync(second.Id, userId, CancellationToken.None))!.Status);
                Assert.Single(await repository.ReadHistoryAsync(second.Id, CancellationToken.None));
                Assert.False(await verification.Set<Classification>().AnyAsync(item => item.ComplaintId == second.Id));
            }

            await VerifyProposalPersistenceAsync(options, second, adminId, receivedAuditId);
        }
        finally
        {
            await ExecuteAsync(admin, $"""DROP DATABASE "{testDatabase}" """);
        }
    }

    private static async Task VerifyProposalPersistenceAsync(DbContextOptions<ComplaintsDbContext> options,
        Complaint complaint, Guid adminId, Guid existingAuditId)
    {
        var now = DateTimeOffset.UtcNow;
        var historical = new RepairProposal(Guid.NewGuid(), complaint.Id, "Revisión anterior",
            "Histórico", "Bajo", complaint.Description, "Archivada", 2, now);
        await using (var setup = new ComplaintsDbContext(options))
        {
            var repo = new PostgresComplaintRepository(setup);
            Assert.Equal(StatusChangeOutcome.Saved, (await new ChangeComplaintStatus(repo).ExecuteAsync(
                complaint.Id, adminId, ComplaintStatuses.InProgress, null, default)).Outcome);
            setup.Set<RepairProposal>().Add(historical);
            await setup.SaveChangesAsync();
        }

        await using (var failed = new ComplaintsDbContext(options))
        {
            var repo = new PostgresComplaintRepository(failed);
            var pending = historical with { Id = Guid.NewGuid(), Status = RepairProposal.Pending };
            var duplicateAudit = new AuditEvent(existingAuditId, complaint.Id, adminId,
                GenerateRepairProposal.AuditEventType, null, now);
            await Assert.ThrowsAsync<DbUpdateException>(() => repo.SavePendingProposalAsync(pending, duplicateAudit, default));
        }

        await using var first = new ComplaintsDbContext(options);
        await using var second = new ComplaintsDbContext(options);
        var proposer = new ConcurrentProposer();
        var action1 = new GenerateRepairProposal(new PostgresComplaintRepository(first), proposer);
        var action2 = new GenerateRepairProposal(new PostgresComplaintRepository(second), proposer);
        var results = await Task.WhenAll(action1.ExecuteAsync(complaint.Id, adminId, default),
            action2.ExecuteAsync(complaint.Id, adminId, default));

        Assert.Single(results, item => item.Outcome == ProposalOutcome.Saved);
        Assert.Single(results, item => item.Outcome == ProposalOutcome.Conflict);
        await using var verification = new ComplaintsDbContext(options);
        var saved = await verification.Set<RepairProposal>().SingleAsync(item => item.Status == RepairProposal.Pending);
        Assert.Equal(3, saved.Version);
        Assert.Equal("Revisar el catálogo.", saved.Proposal);
        Assert.Equal("Catálogo", saved.Scope);
        var audit = await verification.Set<AuditEvent>().SingleAsync(item => item.EventType == GenerateRepairProposal.AuditEventType);
        Assert.Equal(adminId, audit.ActorUserId);
        Assert.Equal(saved.CreatedAt, audit.CreatedAt);
        Assert.Equal(ComplaintStatuses.InProgress, (await verification.Complaints.FindAsync(complaint.Id))!.Status);

        await using (var failed = new ComplaintsDbContext(options))
        {
            var repository = new PostgresComplaintRepository(failed);
            var approval = new RepairApproval(Guid.NewGuid(), saved.Id, adminId, RepairProposal.Approved, null, now);
            var duplicateAudit = new AuditEvent(existingAuditId, complaint.Id, adminId,
                ReviewRepairProposals.AuditEventType, null, now);
            await Assert.ThrowsAsync<DbUpdateException>(
                () => repository.SaveProposalDecisionAsync(complaint.Id, approval, duplicateAudit, default));
        }

        var afterRollback = await new ReviewRepairProposals(new PostgresComplaintRepository(verification)).ListAsync(complaint.Id, default);
        Assert.Equal(RepairProposal.Pending, afterRollback![0].Proposal.Status);
        Assert.Null(afterRollback[0].Decision);

        var decision1 = new ReviewRepairProposals(new PostgresComplaintRepository(first));
        var decision2 = new ReviewRepairProposals(new PostgresComplaintRepository(second));
        var decisions = await Task.WhenAll(
            decision1.DecideAsync(complaint.Id, saved.Id, adminId, RepairProposal.Approved, null, default),
            decision2.DecideAsync(complaint.Id, saved.Id, adminId, RepairProposal.Rejected, "Requiere correcciones", default));
        var winner = Assert.Single(decisions, item => item.Outcome == RepairDecisionOutcome.Saved);
        Assert.Single(decisions, item => item.Outcome == RepairDecisionOutcome.Conflict);

        var storedReviews = await new ReviewRepairProposals(new PostgresComplaintRepository(verification))
            .ListAsync(complaint.Id, default);
        Assert.Equal(winner.Review!.Proposal.Status, storedReviews![0].Proposal.Status);
        var storedDecision = Assert.IsType<RepairApproval>(storedReviews[0].Decision);
        Assert.Equal(adminId, storedDecision.AdministratorUserId);
        Assert.Single(await verification.Set<RepairApproval>().ToListAsync());
        Assert.Single(await verification.Set<AuditEvent>().Where(item => item.EventType == ReviewRepairProposals.AuditEventType).ToListAsync());
        Assert.False(await verification.Set<RepairExecution>().AnyAsync());
    }

    private sealed class ConcurrentProposer : IRepairProposer
    {
        private readonly TaskCompletionSource bothEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int calls;

        public async Task<RepairSuggestion?> ProposeAsync(RepairReport report, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref calls) == 2) bothEntered.SetResult();
            await bothEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return new("Posible incidencia en el catálogo.", "Revisar el catálogo.", "Catálogo",
                "Riesgo de ocultar otro curso.", report.Description);
        }
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class LocalPostgresFactAttribute : FactAttribute
{
    public const string ConnectionVariable = "SUPPORT_TEST_POSTGRES";

    public LocalPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            Skip = $"Configura {ConnectionVariable} para ejecutar la prueba con PostgreSQL.";
    }
}
