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
                await setup.Database.MigrateAsync();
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
                var resolved = await change.ExecuteAsync(first.Id, adminId, ComplaintStatuses.Resolved,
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
                Assert.Equal(4, history.Count);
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
        }
        finally
        {
            await ExecuteAsync(admin, $"""DROP DATABASE "{testDatabase}" """);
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
