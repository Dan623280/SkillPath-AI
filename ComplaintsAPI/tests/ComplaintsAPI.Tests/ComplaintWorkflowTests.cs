using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.Complaints;

namespace ComplaintsAPI.Tests;

public sealed class ComplaintWorkflowTests
{
    private readonly InMemoryComplaintStore repository = new();
    private readonly Guid author = Guid.NewGuid();
    private readonly Guid administrator = Guid.NewGuid();
    private CancellationToken Cancellation => CancellationToken.None;

    [Fact]
    public async Task RegistrationAndClassificationRecordHistoryAndScope()
    {
        var complaint = await RegisterAsync();
        var classification = await new ClassifyComplaint(repository).ExecuteAsync(
            complaint.Id, administrator, "Learning", "Alta", Cancellation);
        Assert.Equal(ClassificationOutcome.Saved, classification.Outcome);
        Assert.Equal(administrator, classification.Classification!.ClassifiedByUserId);
        Assert.Null(classification.Classification.Confidence);
        Assert.Equal(ComplaintStatuses.Classified, (await repository.FindAsync(complaint.Id, author, Cancellation))!.Status);

        var history = new ReadComplaintHistory(repository);
        var own = await history.ExecuteAsync(complaint.Id, author, Cancellation);
        Assert.Collection(own!,
            entry => Assert.Equal(ComplaintStatuses.Received, entry.EventType),
            entry => Assert.Equal(ComplaintStatuses.Classified, entry.EventType));
        Assert.All(own!, entry => { Assert.Null(entry.ActorUserId); Assert.Null(entry.Details); });
        Assert.Null(await history.ExecuteAsync(complaint.Id, Guid.NewGuid(), Cancellation));
        var admin = await history.ExecuteAsync(complaint.Id, null, Cancellation);
        Assert.Equal(administrator, admin![1].ActorUserId);
        Assert.Contains("Learning", admin[1].Details);
    }

    [Fact]
    public async Task ChangingPriorityUsesOnlyTheLatestClassificationInFilters()
    {
        var complaint = await RegisterAsync();
        var useCase = new ClassifyComplaint(repository);
        await useCase.ExecuteAsync(complaint.Id, administrator, "Learning", "Alta", Cancellation);
        var revised = await useCase.ExecuteAsync(complaint.Id, administrator, "Support", "Baja", Cancellation);
        Assert.Equal(ClassificationOutcome.Saved, revised.Outcome);

        var list = new ListComplaints(repository);
        Assert.Empty(await list.ForAdministrationAsync(0, 10, new(Priority: "Alta"), Cancellation));
        Assert.Equal(complaint.Id,
            Assert.Single(await list.ForAdministrationAsync(0, 10, new(Priority: "Baja"), Cancellation)).Id);
    }

    [Fact]
    public async Task InvalidClassificationDoesNotChangeStateOrAudit()
    {
        var complaint = await RegisterAsync();
        var useCase = new ClassifyComplaint(repository);
        Assert.Equal(ClassificationOutcome.InvalidInput,
            (await useCase.ExecuteAsync(complaint.Id, administrator, "Learning", "Urgente", Cancellation)).Outcome);
        Assert.Equal(ClassificationOutcome.NotFound,
            (await useCase.ExecuteAsync(Guid.NewGuid(), administrator, "Learning", "Alta", Cancellation)).Outcome);
        Assert.Equal(ComplaintStatuses.Received, (await repository.FindAsync(complaint.Id, author, Cancellation))!.Status);
        Assert.Single(await repository.ReadHistoryAsync(complaint.Id, Cancellation));
    }

    [Fact]
    public async Task AStaleStateCannotWriteClassificationOrAnExtraAuditEvent()
    {
        var complaint = await RegisterAsync();
        var useCase = new ClassifyComplaint(repository);
        var first = await useCase.ExecuteAsync(complaint.Id, administrator, "Learning", "Alta", Cancellation);
        var stale = await repository.SaveClassificationAsync(first.Classification! with { Id = Guid.NewGuid() },
            ComplaintStatuses.Received,
            new AuditEvent(Guid.NewGuid(), complaint.Id, administrator, "Prueba", null, DateTimeOffset.UtcNow),
            Cancellation);
        Assert.Null(stale);
        Assert.Equal(2, (await repository.ReadHistoryAsync(complaint.Id, Cancellation)).Count);
    }

    private async Task<Complaint> RegisterAsync()
    {
        var result = await new RegisterComplaint(repository).ExecuteAsync(
            author, "Queja", "Curso ausente", "El curso publicado no aparece en el catálogo.", "Catálogo", null, Cancellation);
        return Assert.IsType<Complaint>(result.Complaint);
    }
}
