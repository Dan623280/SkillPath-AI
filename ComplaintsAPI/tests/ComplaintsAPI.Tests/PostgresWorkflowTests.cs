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
            await VerifyRepairExecutionAsync(options, userId, adminId);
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

    private static async Task VerifyRepairExecutionAsync(DbContextOptions<ComplaintsDbContext> options, Guid userId, Guid adminId)
    {
        await using var setup = new ComplaintsDbContext(options);
        var repository = new PostgresComplaintRepository(setup);
        var targets = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var cases = new List<(Complaint Complaint, RepairProposal Proposal)>();
        foreach (var target in targets)
        {
            var complaint = Complaint.Receive(userId, "Queja", "Curso equivocado", "La incidencia se vinculó a otro curso.",
                "Mis solicitudes", target) with { Status = ComplaintStatuses.InProgress };
            var now = complaint.CreatedAt;
            await repository.AddAsync(complaint, new(Guid.NewGuid(), complaint.Id, userId, ComplaintStatuses.Received, null, now), default);
            var proposal = new RepairProposal(Guid.NewGuid(), complaint.Id, "Propuesta", "Asociación errónea",
                "Bajo", complaint.Description, RepairProposal.Pending, 0, now);
            var saved = await repository.SavePendingProposalAsync(proposal,
                new(Guid.NewGuid(), complaint.Id, adminId, GenerateRepairProposal.AuditEventType, null, now), default);
            var result = await new ReviewRepairProposals(repository).DecideAsync(complaint.Id, proposal.Id, adminId,
                RepairProposal.Approved, null, default, RepairOperations.DetachCourse, target);
            Assert.Equal(RepairDecisionOutcome.Saved, result.Outcome);
            cases.Add((complaint, saved!));
        }

        var concurrent = cases[0];
        await using var context1 = new ComplaintsDbContext(options);
        await using var context2 = new ComplaintsDbContext(options);
        var results = await Task.WhenAll(
            new ExecuteRepair(new PostgresComplaintRepository(context1)).ExecuteAsync(
                concurrent.Complaint.Id, concurrent.Proposal.Id, adminId, default, "Se confirmó el curso con el alumno."),
            new ExecuteRepair(new PostgresComplaintRepository(context2)).ExecuteAsync(
                concurrent.Complaint.Id, concurrent.Proposal.Id, Guid.NewGuid(), default, "Se confirmó el curso con el alumno."));
        var created = Assert.Single(results, item => item.Outcome == RepairExecutionOutcome.Saved);
        var reused = Assert.Single(results, item => item.Outcome == RepairExecutionOutcome.AlreadyRecorded);
        Assert.Equal(RepairOperations.Verified, created.Execution!.Status);
        Assert.Equal(created.Execution.Id, reused.Execution!.Id);
        var publicHistory = await new ReadComplaintHistory(repository).ExecuteAsync(concurrent.Complaint.Id, userId, default);
        Assert.Contains(publicHistory!, item => item.EventType == ComplaintStatuses.Resolved
            && item.Details == RepairOperations.VerifiedResolution + "\n\nSe confirmó el curso con el alumno.");

        var stale = cases[1];
        var newCourse = Guid.NewGuid();
        await setup.Complaints.Where(item => item.Id == stale.Complaint.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.CourseId, newCourse));
        var outdated = await new ExecuteRepair(repository).ExecuteAsync(
            stale.Complaint.Id, stale.Proposal.Id, adminId, default, "Contexto de un intento sin verificar.");
        Assert.Equal(RepairOperations.ManualReview, outdated.Execution!.Status);
        Assert.Equal(newCourse, outdated.CourseId);
        var failedHistory = await repository.ReadHistoryAsync(stale.Complaint.Id, default);
        Assert.DoesNotContain(failedHistory, item => item.Details?.Contains("Contexto de un intento sin verificar.") == true);

        var unchanged = cases[2];
        await setup.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION support.keep_course_for_verification_test() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.course_id IS NULL THEN
                    NEW.course_id := OLD.course_id;
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER keep_course_for_verification_test BEFORE UPDATE OF course_id ON support.complaints
            FOR EACH ROW EXECUTE FUNCTION support.keep_course_for_verification_test();
            """);
        var unverified = await new ExecuteRepair(repository).ExecuteAsync(
            unchanged.Complaint.Id, unchanged.Proposal.Id, adminId, default);
        Assert.Equal(RepairOperations.ManualReview, unverified.Execution!.Status);
        Assert.Equal(unchanged.Complaint.CourseId, unverified.CourseId);
        Assert.Equal(ComplaintStatuses.ManualReview, unverified.ComplaintStatus);

        Assert.Equal(3, await setup.Set<RepairExecution>().CountAsync());
        Assert.Equal(3, await setup.Set<AuditEvent>().CountAsync(item => item.EventType == ExecuteRepair.AuditEventType));
        var details = Assert.Single((await new ReviewRepairProposals(repository).ListAsync(concurrent.Complaint.Id, default))!);
        Assert.Equal(created.Execution.Id, details.Execution!.Id);
        Assert.Null((await repository.FindAsync(concurrent.Complaint.Id, null, default))!.CourseId);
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
