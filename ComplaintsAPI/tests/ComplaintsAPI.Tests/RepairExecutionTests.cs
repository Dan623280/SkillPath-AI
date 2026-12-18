using System.Text.Json;
using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.Complaints;

namespace ComplaintsAPI.Tests;

public sealed class RepairExecutionTests
{
    [Fact]
    public async Task RequiresAnApprovedOperationOnTheSameComplaint()
    {
        var (store, complaint, proposal) = await SetupAsync();
        var admin = Guid.NewGuid();
        var execute = new ExecuteRepair(store);
        Assert.Equal(RepairExecutionOutcome.NotFound, (await execute.ExecuteAsync(Guid.NewGuid(), proposal.Id, admin, default)).Outcome);
        Assert.Equal(RepairExecutionOutcome.Conflict, (await execute.ExecuteAsync(complaint.Id, proposal.Id, admin, default)).Outcome);

        var decisions = new ReviewRepairProposals(store);
        var approval = await decisions.DecideAsync(complaint.Id, proposal.Id, admin, RepairProposal.Approved, null, default);
        Assert.Equal(RepairDecisionOutcome.Saved, approval.Outcome);
        Assert.Equal(RepairExecutionOutcome.Conflict, (await execute.ExecuteAsync(complaint.Id, proposal.Id, admin, default)).Outcome);
        Assert.Null(Assert.Single((await decisions.ListAsync(complaint.Id, default))!).Execution);
    }

    [Theory]
    [InlineData(RepairProposal.Rejected)]
    [InlineData(RepairProposal.HumanReview)]
    public async Task NeverExecutesARejectedOrReferredProposal(string decision)
    {
        var (store, complaint, proposal) = await SetupAsync();
        var admin = Guid.NewGuid();
        var review = new ReviewRepairProposals(store);
        Assert.Equal(RepairDecisionOutcome.Saved, (await review.DecideAsync(
            complaint.Id, proposal.Id, admin, decision, "Revisar alcance", default)).Outcome);
        Assert.Equal(RepairExecutionOutcome.Conflict,
            (await new ExecuteRepair(store).ExecuteAsync(complaint.Id, proposal.Id, admin, default)).Outcome);
    }

    [Fact]
    public async Task RejectsUnknownOperationsAndAChangedOrMissingTarget()
    {
        var (store, complaint, proposal) = await SetupAsync();
        var admin = Guid.NewGuid();
        var review = new ReviewRepairProposals(store);
        Assert.Equal(RepairDecisionOutcome.Invalid, (await review.DecideAsync(complaint.Id, proposal.Id, admin,
            RepairProposal.Approved, null, default, "operacion-ajena", complaint.CourseId)).Outcome);
        Assert.Equal(RepairDecisionOutcome.Invalid, (await review.DecideAsync(complaint.Id, proposal.Id, admin,
            RepairProposal.Approved, null, default, RepairOperations.DetachCourse)).Outcome);
        Assert.Equal(RepairDecisionOutcome.Conflict, (await review.DecideAsync(complaint.Id, proposal.Id, admin,
            RepairProposal.Approved, null, default, RepairOperations.DetachCourse, Guid.NewGuid())).Outcome);
        Assert.Equal(RepairProposal.Pending, Assert.Single((await review.ListAsync(complaint.Id, default))!).Proposal.Status);
    }

    [Fact]
    public async Task DetachesOnlyApprovedCourseAndRecordsOneVerifiedExecution()
    {
        var (store, complaint, proposal) = await SetupAsync();
        var approver = Guid.NewGuid();
        var operatorId = Guid.NewGuid();
        var review = new ReviewRepairProposals(store);
        var approved = await review.DecideAsync(complaint.Id, proposal.Id, approver,
            RepairProposal.Approved, null, default, RepairOperations.DetachCourse, complaint.CourseId);
        var approval = Assert.IsType<RepairApproval>(approved.Review?.Decision);
        var execute = new ExecuteRepair(store);
        var first = await execute.ExecuteAsync(complaint.Id, proposal.Id, operatorId, default);
        var replay = await execute.ExecuteAsync(complaint.Id, proposal.Id, Guid.NewGuid(), default);

        Assert.Equal(RepairExecutionOutcome.Saved, first.Outcome);
        Assert.Equal(RepairExecutionOutcome.AlreadyRecorded, replay.Outcome);
        var execution = Assert.IsType<RepairExecution>(first.Execution);
        Assert.Equal(execution.Id, replay.Execution!.Id);
        Assert.Equal(RepairOperations.Verified, execution.Status);
        Assert.Equal(approval.Id, execution.RepairApprovalId);
        Assert.Equal(approver, approval.AdministratorUserId);
        Assert.Equal(operatorId, execution.ExecutedByUserId);
        Assert.Equal(RepairOperations.DetachCourse, execution.Operation);
        using var before = JsonDocument.Parse(execution.BeforeState!);
        using var after = JsonDocument.Parse(execution.AfterState!);
        Assert.Equal(complaint.CourseId, before.RootElement.GetProperty("courseId").GetGuid());
        Assert.Equal(JsonValueKind.Null, after.RootElement.GetProperty("courseId").ValueKind);
        Assert.Equal(ComplaintStatuses.Resolved, after.RootElement.GetProperty("status").GetString());
        Assert.Equal(complaint with { CourseId = null, Status = ComplaintStatuses.Resolved },
            await store.FindAsync(complaint.Id, null, default));

        var history = new ReadComplaintHistory(store);
        var adminEvents = await history.ExecuteAsync(complaint.Id, null, default);
        Assert.Single(adminEvents!, item => item.EventType == ExecuteRepair.AuditEventType);
        var authorEvents = await history.ExecuteAsync(complaint.Id, complaint.ReporterUserId, default);
        Assert.DoesNotContain(authorEvents!, item => item.EventType == ExecuteRepair.AuditEventType);
        Assert.Contains(authorEvents!, item => item.EventType == ComplaintStatuses.Resolved
            && item.Details == RepairOperations.VerifiedResolution);
    }

    [Fact]
    public async Task OptionalContextIsTrimmedAndReplayingDoesNotAlterThePublicResolution()
    {
        var (store, complaint, proposal) = await SetupAsync();
        var admin = Guid.NewGuid();
        await new ReviewRepairProposals(store).DecideAsync(complaint.Id, proposal.Id, admin,
            RepairProposal.Approved, null, default, RepairOperations.DetachCourse, complaint.CourseId);

        var action = new ExecuteRepair(store);
        var invalid = await action.ExecuteAsync(complaint.Id, proposal.Id, admin, default, new string('x', 1001));
        Assert.Equal(RepairExecutionOutcome.InvalidContext, invalid.Outcome);
        Assert.Equal(ComplaintStatuses.InProgress, (await store.FindAsync(complaint.Id, null, default))!.Status);

        var first = await action.ExecuteAsync(complaint.Id, proposal.Id, admin, default, "  A solicitud del alumno.  ");
        var replay = await action.ExecuteAsync(complaint.Id, proposal.Id, admin, default, "Otro motivo.");
        Assert.Equal(RepairExecutionOutcome.Saved, first.Outcome);
        Assert.Equal(first.Execution!.Id, replay.Execution!.Id);
        Assert.Equal(RepairOperations.VerifiedResolution, first.Execution.Verification);

        var history = await new ReadComplaintHistory(store).ExecuteAsync(complaint.Id, complaint.ReporterUserId, default);
        var resolved = Assert.Single(history!, item => item.EventType == ComplaintStatuses.Resolved);
        Assert.Equal(RepairOperations.VerifiedResolution + "\n\nA solicitud del alumno.", resolved.Details);
    }

    [Fact]
    public async Task BlocksFirstExecutionAfterManualClosure()
    {
        var (store, complaint, proposal) = await SetupAsync();
        var admin = Guid.NewGuid();
        await new ReviewRepairProposals(store).DecideAsync(complaint.Id, proposal.Id, admin,
            RepairProposal.Approved, null, default, RepairOperations.DetachCourse, complaint.CourseId);
        await new ChangeComplaintStatus(store).ExecuteAsync(complaint.Id, admin, ComplaintStatuses.Resolved, "Cierre manual.", default);

        Assert.Equal(RepairExecutionOutcome.Conflict,
            (await new ExecuteRepair(store).ExecuteAsync(complaint.Id, proposal.Id, admin, default)).Outcome);
        Assert.Equal(complaint.CourseId, (await store.FindAsync(complaint.Id, null, default))!.CourseId);
    }

    private static async Task<(InMemoryComplaintStore, Complaint, RepairProposal)> SetupAsync()
    {
        var store = new InMemoryComplaintStore();
        var complaint = Complaint.Receive(Guid.NewGuid(), "Queja", "Asociación equivocada",
            "La incidencia quedó asociada a otro curso.", "Mis solicitudes", Guid.NewGuid())
            with { Status = ComplaintStatuses.InProgress };
        var now = complaint.CreatedAt;
        await store.AddAsync(complaint, new(Guid.NewGuid(), complaint.Id, complaint.ReporterUserId,
            ComplaintStatuses.Received, null, now), default);
        var proposal = new RepairProposal(Guid.NewGuid(), complaint.Id, "Propuesta", "Asociación equivocada",
            "Bajo", complaint.Description, RepairProposal.Pending, 0, now);
        var saved = await store.SavePendingProposalAsync(proposal,
            new(Guid.NewGuid(), complaint.Id, Guid.NewGuid(), GenerateRepairProposal.AuditEventType, null, now), default);
        return (store, complaint, Assert.IsType<RepairProposal>(saved));
    }
}
