using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.Complaints;

namespace ComplaintsAPI.Tests;

public sealed class AutomaticClassificationTests
{
    private const string Description = "El curso de Python no aparece en el catálogo.";
    private readonly Guid author = Guid.NewGuid();
    private readonly InMemoryComplaintStore repository = new();

    [Theory]
    [InlineData("Learning", 92, ComplaintStatuses.Classified)]
    [InlineData("Learning", 70, ComplaintStatuses.Classified)]
    [InlineData("Learning", 69, ComplaintStatuses.ManualReview)]
    [InlineData("Otro", 95, ComplaintStatuses.ManualReview)]
    public async Task SuggestionIsSavedAfterRegistrationAndUsesTheDomainRule(string module, int confidence,
        string expectedStatus)
    {
        var suggestion = new ComplaintSuggestion(module, "Media", confidence / 100m, "El curso falta del catálogo.");
        var result = await RegisterAsync(suggestion);
        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(expectedStatus,
            (await repository.FindAsync(result.Id, author, CancellationToken.None))!.Status);
        Assert.Single(await new ListComplaints(repository).ForAdministrationAsync(
            0, 10, new(Priority: "Media"), CancellationToken.None));
        var history = await new ReadComplaintHistory(repository).ExecuteAsync(result.Id, null, CancellationToken.None);
        Assert.Equal(new[] { ComplaintStatuses.Received, expectedStatus }, history!.Select(entry => entry.EventType));
        Assert.Null(history![1].ActorUserId);
        Assert.Contains(suggestion.Summary, history[1].Details!);
    }

    [Fact]
    public async Task MissingSuggestionPreservesTheComplaintAndManualCorrectionIsVisibleToItsAuthor()
    {
        var complaint = await RegisterAsync(null);
        Assert.Equal(ComplaintStatuses.ManualReview, complaint.Status);
        Assert.Empty(await new ListComplaints(repository).ForAdministrationAsync(
            0, 10, new(Priority: "Media"), CancellationToken.None));

        var admin = Guid.NewGuid();
        var correction = await new ClassifyComplaint(repository).ExecuteAsync(
            complaint.Id, admin, "Learning", "Alta", CancellationToken.None);
        Assert.Equal(ClassificationOutcome.Saved, correction.Outcome);
        Assert.Equal(admin, correction.Classification!.ClassifiedByUserId);
        Assert.Equal(ComplaintStatuses.Classified,
            (await repository.FindAsync(complaint.Id, author, CancellationToken.None))!.Status);
        var ownHistory = await new ReadComplaintHistory(repository).ExecuteAsync(complaint.Id, author, CancellationToken.None);
        Assert.Equal(new[] { ComplaintStatuses.Received, ComplaintStatuses.ManualReview, ComplaintStatuses.Classified },
            ownHistory!.Select(entry => entry.EventType));
        Assert.All(ownHistory!, entry => Assert.Null(entry.Details));
    }

    [Fact]
    public async Task AManualClassificationDuringTheAiCallIsNotOverwritten()
    {
        var classifier = new FakeClassifier(async (description, cancellationToken) =>
        {
            var saved = Assert.Single(await repository.ListAsync(author, 0, 10, null, cancellationToken));
            Assert.Equal(ComplaintStatuses.Received, saved.Status);
            var decision = await new ClassifyComplaint(repository).ExecuteAsync(
                saved.Id, Guid.NewGuid(), "Learning", "Alta", cancellationToken);
            Assert.Equal(ClassificationOutcome.Saved, decision.Outcome);

            return new("Otro", "Baja", 0.10m, "Una sugerencia que llegó tarde.");
        });

        var result = await new RegisterComplaint(repository, classifier).ExecuteAsync(
            author, "Queja", "Curso ausente", Description, "Catálogo de cursos", null, CancellationToken.None);
        Assert.Equal(ComplaintStatuses.Classified, result.Complaint!.Status);
        Assert.Empty(await new ListComplaints(repository).ForAdministrationAsync(
            0, 10, new(Priority: "Baja"), CancellationToken.None));
        Assert.Equal(2, (await repository.ReadHistoryAsync(result.Complaint.Id, CancellationToken.None)).Count);
    }

    private async Task<Complaint> RegisterAsync(ComplaintSuggestion? suggestion)
    {
        var classifier = new FakeClassifier(async (description, cancellationToken) =>
        {
            Assert.Equal(Description, description);
            var saved = Assert.Single(await repository.ListAsync(author, 0, 10, null, cancellationToken));
            Assert.Equal(ComplaintStatuses.Received, saved.Status);
            Assert.Single(await repository.ReadHistoryAsync(saved.Id, cancellationToken));
            return suggestion;
        });
        var result = await new RegisterComplaint(repository, classifier).ExecuteAsync(
            author, "Queja", "Curso ausente", Description, "Catálogo de cursos", null, CancellationToken.None);
        return Assert.IsType<Complaint>(result.Complaint);
    }

    private sealed class FakeClassifier(Func<string, CancellationToken, Task<ComplaintSuggestion?>> classify)
        : IComplaintClassifier
    {
        public Task<ComplaintSuggestion?> ClassifyAsync(string description, CancellationToken cancellationToken)
            => classify(description, cancellationToken);
    }
}
