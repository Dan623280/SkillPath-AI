using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.Complaints;

namespace ComplaintsAPI.Tests;

public sealed class RepairProposalDecisionTests
{
    [Theory]
    [InlineData(RepairProposal.Approved, null, false)]
    [InlineData(RepairProposal.Rejected, "  Falta información.  ", true)]
    [InlineData(RepairProposal.HumanReview, "Debe revisarlo soporte.", true)]
    public async Task RecordsDecisionWithActorAndControlsNewVersions(string decision, string? reason, bool canRegenerate)
    {
        var (store, complaint, proposal) = await SetupAsync();
        var admin = Guid.NewGuid();
        var review = new ReviewRepairProposals(store);

        var result = await review.DecideAsync(complaint.Id, proposal.Id, admin, decision, reason, default);
        Assert.Equal(RepairDecisionOutcome.Saved, result.Outcome);
        var saved = Assert.Single((await review.ListAsync(complaint.Id, default))!);
        Assert.Equal(decision, saved.Proposal.Status);
        Assert.Equal(admin, saved.Decision!.AdministratorUserId);
        Assert.Equal(reason?.Trim(), saved.Decision.Reason);
        Assert.True(saved.Decision.CreatedAt >= proposal.CreatedAt);
        Assert.Equal(ComplaintStatuses.InProgress, (await store.FindAsync(complaint.Id, null, default))!.Status);
        Assert.Equal(RepairDecisionOutcome.Conflict,
            (await review.DecideAsync(complaint.Id, proposal.Id, admin, RepairProposal.Approved, null, default)).Outcome);
        var history = new ReadComplaintHistory(store);
        Assert.DoesNotContain((await history.ExecuteAsync(complaint.Id, complaint.ReporterUserId, default))!,
            entry => entry.EventType == ReviewRepairProposals.AuditEventType);
        Assert.Contains((await history.ExecuteAsync(complaint.Id, null, default))!,
            entry => entry.EventType == ReviewRepairProposals.AuditEventType && entry.ActorUserId == admin);

        var next = await new GenerateRepairProposal(store, new FakeProvider()).ExecuteAsync(complaint.Id, admin, default);
        Assert.Equal(canRegenerate ? ProposalOutcome.Saved : ProposalOutcome.Conflict, next.Outcome);
        if (canRegenerate) Assert.Equal(2, next.Proposal!.Version);
    }

    [Theory]
    [InlineData("Sí", null)]
    [InlineData(RepairProposal.Rejected, null)]
    [InlineData(RepairProposal.HumanReview, "   ")]
    public async Task InvalidDecisionLeavesProposalPending(string decision, string? reason)
    {
        var (store, complaint, proposal) = await SetupAsync();
        var review = new ReviewRepairProposals(store);
        var result = await review.DecideAsync(complaint.Id, proposal.Id, Guid.NewGuid(), decision, reason, default);
        Assert.Equal(RepairDecisionOutcome.Invalid, result.Outcome);
        var saved = Assert.Single((await review.ListAsync(complaint.Id, default))!);
        Assert.Equal(RepairProposal.Pending, saved.Proposal.Status);
        Assert.Null(saved.Decision);
    }

    [Fact]
    public async Task RejectsWrongComplaintAndDecisionsAfterClosing()
    {
        var (store, complaint, proposal) = await SetupAsync();
        var admin = Guid.NewGuid();
        var review = new ReviewRepairProposals(store);
        Assert.Equal(RepairDecisionOutcome.NotFound, (await review.DecideAsync(
            Guid.NewGuid(), proposal.Id, admin, RepairProposal.Approved, null, default)).Outcome);
        await new ChangeComplaintStatus(store).ExecuteAsync(
            complaint.Id, admin, ComplaintStatuses.Resolved, "Se corrigió el enlace.", default);
        var closed = Assert.Single((await review.ListAsync(complaint.Id, default))!);
        Assert.Equal(RepairProposal.ClosedWithoutDecision, closed.Proposal.Status);
        Assert.Null(closed.Decision);
        var history = new ReadComplaintHistory(store);
        Assert.Contains((await history.ExecuteAsync(complaint.Id, null, default))!, entry =>
            entry.EventType == RepairProposal.ClosedAuditEventType && entry.ActorUserId == admin);
        Assert.DoesNotContain((await history.ExecuteAsync(complaint.Id, complaint.ReporterUserId, default))!, entry =>
            entry.EventType == RepairProposal.ClosedAuditEventType);
        Assert.Equal(RepairDecisionOutcome.Conflict, (await review.DecideAsync(
            complaint.Id, proposal.Id, admin, RepairProposal.Approved, null, default)).Outcome);
    }

    private static async Task<(InMemoryComplaintStore, Complaint, RepairProposal)> SetupAsync()
    {
        var store = new InMemoryComplaintStore();
        var complaint = Complaint.Receive(Guid.NewGuid(), "Queja", "Curso sin acceso",
            "La lección no abre desde el catálogo.", "Catálogo", null) with { Status = ComplaintStatuses.InProgress };
        await store.AddAsync(complaint, new AuditEvent(Guid.NewGuid(), complaint.Id, complaint.ReporterUserId,
            ComplaintStatuses.Received, null, complaint.CreatedAt), default);
        var generated = await new GenerateRepairProposal(store, new FakeProvider()).ExecuteAsync(complaint.Id, Guid.NewGuid(), default);
        return (store, complaint, Assert.IsType<RepairProposal>(generated.Proposal));
    }

    private sealed class FakeProvider : IRepairProposer
    {
        public Task<RepairSuggestion?> ProposeAsync(RepairReport report, CancellationToken cancellationToken) =>
            Task.FromResult<RepairSuggestion?>(new("Posible enlace inválido.", "Revisar el enlace.", "Catálogo", "Bajo", report.Description));
    }
}
