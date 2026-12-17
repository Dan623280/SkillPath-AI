using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.Complaints;

namespace ComplaintsAPI.Tests;

public sealed class ComplaintStatusTests
{
    [Theory]
    [InlineData(ComplaintStatuses.Received)]
    [InlineData(ComplaintStatuses.Classified)]
    [InlineData(ComplaintStatuses.ManualReview)]
    public async Task IntakeStatesCanEnterAttentionAndBeResolved(string initialStatus)
    {
        var (repository, complaint) = await CreateCaseAsync(initialStatus);
        var action = new ChangeComplaintStatus(repository);
        var administratorId = Guid.NewGuid();

        var started = await action.ExecuteAsync(complaint.Id, administratorId, ComplaintStatuses.InProgress, null, default);
        var resolved = await action.ExecuteAsync(complaint.Id, administratorId, ComplaintStatuses.Resolved,
            "  Se restauró el acceso al catálogo.  ", default);

        Assert.Equal(StatusChangeOutcome.Saved, started.Outcome);
        Assert.Equal(ComplaintStatuses.InProgress, started.Complaint!.Status);
        Assert.Equal(StatusChangeOutcome.Saved, resolved.Outcome);
        Assert.Equal(ComplaintStatuses.Resolved, (await repository.FindAsync(complaint.Id, null, default))!.Status);

        var history = new ReadComplaintHistory(repository);
        var administrator = Assert.IsAssignableFrom<IReadOnlyList<ComplaintHistoryEntry>>(
            await history.ExecuteAsync(complaint.Id, null, default));
        var author = Assert.IsAssignableFrom<IReadOnlyList<ComplaintHistoryEntry>>(
            await history.ExecuteAsync(complaint.Id, complaint.ReporterUserId, default));
        Assert.Contains(author, item => item.EventType == ComplaintStatuses.InProgress);
        var resolution = Assert.Single(author, item => item.EventType == ComplaintStatuses.Resolved);
        Assert.Equal("Se restauró el acceso al catálogo.", resolution.Details);
        Assert.True(resolution.CreatedAt >= complaint.CreatedAt);
        Assert.Null(resolution.ActorUserId);
        Assert.Contains(administrator, item => item.EventType == ComplaintStatuses.Resolved
            && item.ActorUserId == administratorId && item.CreatedAt == resolution.CreatedAt);
        Assert.Null(await history.ExecuteAsync(complaint.Id, Guid.NewGuid(), default));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t  ")]
    public async Task ResolutionRequiresAnExplanation(string? note)
    {
        var (repository, complaint) = await CreateCaseAsync(ComplaintStatuses.InProgress);

        var result = await new ChangeComplaintStatus(repository).ExecuteAsync(
            complaint.Id, Guid.NewGuid(), ComplaintStatuses.Resolved, note, default);

        Assert.Equal(StatusChangeOutcome.InvalidResolution, result.Outcome);
        Assert.Equal(ComplaintStatuses.InProgress, (await repository.FindAsync(complaint.Id, null, default))!.Status);
        Assert.Single(await repository.ReadHistoryAsync(complaint.Id, default));
    }

    [Theory]
    [InlineData(ComplaintStatuses.Received, ComplaintStatuses.Resolved, StatusChangeOutcome.StateConflict)]
    [InlineData(ComplaintStatuses.InProgress, ComplaintStatuses.InProgress, StatusChangeOutcome.StateConflict)]
    [InlineData(ComplaintStatuses.Resolved, ComplaintStatuses.InProgress, StatusChangeOutcome.StateConflict)]
    [InlineData(ComplaintStatuses.Resolved, ComplaintStatuses.Resolved, StatusChangeOutcome.StateConflict)]
    [InlineData(ComplaintStatuses.Resolved, ComplaintStatuses.Received, StatusChangeOutcome.InvalidStatus)]
    public async Task InvalidTransitionsPreserveTheStatusAndHistory(string current, string target, StatusChangeOutcome outcome)
    {
        var (repository, complaint) = await CreateCaseAsync(current);
        var note = target == ComplaintStatuses.Resolved ? "Se verificó el acceso." : null;

        var result = await new ChangeComplaintStatus(repository).ExecuteAsync(
            complaint.Id, Guid.NewGuid(), target, note, default);

        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(current, (await repository.FindAsync(complaint.Id, null, default))!.Status);
        Assert.Single(await repository.ReadHistoryAsync(complaint.Id, default));
    }

    private static async Task<(InMemoryComplaintStore Repository, Complaint Complaint)> CreateCaseAsync(string status)
    {
        var repository = new InMemoryComplaintStore();
        var authorId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var complaint = new Complaint(Guid.NewGuid(), "Queja", "El catálogo dejó de mostrar el curso.", null,
            status, now, authorId);
        await repository.AddAsync(complaint, new AuditEvent(Guid.NewGuid(), complaint.Id, authorId,
            ComplaintStatuses.Received, null, now), default);
        return (repository, complaint);
    }
}
