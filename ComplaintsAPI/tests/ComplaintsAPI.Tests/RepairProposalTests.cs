using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.Complaints;

namespace ComplaintsAPI.Tests;

public sealed class RepairProposalTests
{
    private const string Description = "La lección inicial del curso no abre desde el catálogo.";
    private static readonly RepairSuggestion Valid = new("Posible enlace incorrecto.", "Revisar el enlace publicado.",
        "Lección inicial del curso", "La lección podría quedar inaccesible durante la corrección.", Description);

    [Fact]
    public async Task ValidSuggestionSavesPendingProposalAndRecordsPrivateAuditWithoutChangingStatus()
    {
        var (repository, complaint) = await SetupAsync();
        var provider = new FakeProposer(report =>
        {
            Assert.Equal(new RepairReport(complaint.Title, complaint.AffectedFunctionality, Description), report);
            return Task.FromResult<RepairSuggestion?>(Valid);
        });
        var administrator = Guid.NewGuid();
        var result = await new GenerateRepairProposal(repository, provider).ExecuteAsync(complaint.Id, administrator, default);

        var saved = Assert.IsType<RepairProposal>(result.Proposal);
        Assert.Equal(ProposalOutcome.Saved, result.Outcome);
        Assert.Equal(RepairProposal.Pending, saved.Status);
        Assert.Equal(1, saved.Version);
        Assert.Equal(Valid.Proposal, saved.Proposal);
        Assert.Equal(Valid.Scope, saved.Scope);
        Assert.Equal(Valid.Evidence, saved.Evidence);
        Assert.Equal(ComplaintStatuses.InProgress, (await repository.FindAsync(complaint.Id, null, default))!.Status);
        var history = new ReadComplaintHistory(repository);
        var administratorHistory = (await history.ExecuteAsync(complaint.Id, null, default))!;
        var audit = Assert.Single(administratorHistory, item => item.EventType == GenerateRepairProposal.AuditEventType);
        Assert.Equal(administrator, audit.ActorUserId);
        Assert.Equal(saved.CreatedAt, audit.CreatedAt);
        Assert.Equal(saved.Id.ToString(), audit.Details);
        Assert.DoesNotContain((await history.ExecuteAsync(complaint.Id, complaint.ReporterUserId, default))!,
            item => item.EventType == GenerateRepairProposal.AuditEventType);

        var duplicate = await new GenerateRepairProposal(repository, UnexpectedProvider()).ExecuteAsync(
            complaint.Id, administrator, default);
        Assert.Equal(ProposalOutcome.Conflict, duplicate.Outcome);
    }

    [Theory]
    [InlineData(ComplaintStatuses.Received)]
    [InlineData(ComplaintStatuses.Classified)]
    [InlineData(ComplaintStatuses.ManualReview)]
    [InlineData(ComplaintStatuses.Resolved)]
    public async Task OtherStatesReturnConflictWithoutCallingProvider(string status)
    {
        var (repository, complaint) = await SetupAsync(status);
        var result = await new GenerateRepairProposal(repository, UnexpectedProvider()).ExecuteAsync(
            complaint.Id, Guid.NewGuid(), default);
        Assert.Equal(ProposalOutcome.Conflict, result.Outcome);
        Assert.False(await repository.HasBlockingProposalAsync(complaint.Id, default));
    }

    [Fact]
    public async Task MissingComplaintReturnsNotFoundWithoutCallingProvider()
    {
        var result = await new GenerateRepairProposal(new InMemoryComplaintStore(), UnexpectedProvider())
            .ExecuteAsync(Guid.NewGuid(), Guid.NewGuid(), default);
        Assert.Equal(ProposalOutcome.NotFound, result.Outcome);
    }

    [Theory]
    [InlineData("unconfigured")]
    [InlineData("provider error")]
    [InlineData("diagnosis")]
    [InlineData("proposal")]
    [InlineData("scope")]
    [InlineData("risk")]
    [InlineData("evidence")]
    [InlineData("fabricated")]
    [InlineData("overlong")]
    [InlineData("single character")]
    [InlineData("nine characters")]
    public async Task UnavailableOrInvalidProviderWritesNothing(string scenario)
    {
        var (repository, complaint) = await SetupAsync();
        var suggestion = scenario switch
        {
            "diagnosis" => Valid with { Diagnosis = "" },
            "proposal" => Valid with { Proposal = "" },
            "scope" => Valid with { Scope = "" },
            "risk" => Valid with { Risk = "" },
            "evidence" => Valid with { Evidence = "   " },
            "fabricated" => Valid with { Evidence = "Verifiqué el video y confirmé un error HTTP." },
            "overlong" => Valid with { Scope = new string('x', 2001) },
            "single character" => Valid with { Evidence = "a" },
            "nine characters" => Valid with { Evidence = "La lecció" },
            _ => null,
        };
        IRepairProposer? provider = scenario == "unconfigured" ? null : new FakeProposer(_ => Task.FromResult(suggestion));
        var result = await new GenerateRepairProposal(repository, provider).ExecuteAsync(complaint.Id, Guid.NewGuid(), default);
        Assert.Equal(ProposalOutcome.Unavailable, result.Outcome);
        Assert.False(await repository.HasBlockingProposalAsync(complaint.Id, default));
        Assert.Single(await repository.ReadHistoryAsync(complaint.Id, default));
    }

    [Fact]
    public async Task AcceptsTenLiteralEvidenceCharactersAfterTrimming()
    {
        var (repository, complaint) = await SetupAsync();
        var provider = new FakeProposer(_ => Task.FromResult<RepairSuggestion?>(Valid with { Evidence = "  La lección  " }));
        var result = await new GenerateRepairProposal(repository, provider).ExecuteAsync(complaint.Id, Guid.NewGuid(), default);
        Assert.Equal(ProposalOutcome.Saved, result.Outcome);
        Assert.Equal("La lección", result.Proposal!.Evidence);
    }

    [Fact]
    public async Task TwoInFlightGenerationsCanSaveOnlyOnePendingProposal()
    {
        var (repository, complaint) = await SetupAsync();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = 0;
        var provider = new FakeProposer(async _ =>
        {
            if (Interlocked.Increment(ref entered) == 2) ready.SetResult();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            return Valid;
        });
        var generate = new GenerateRepairProposal(repository, provider);
        var results = await Task.WhenAll(generate.ExecuteAsync(complaint.Id, Guid.NewGuid(), default),
            generate.ExecuteAsync(complaint.Id, Guid.NewGuid(), default));

        Assert.Single(results, item => item.Outcome == ProposalOutcome.Saved);
        Assert.Single(results, item => item.Outcome == ProposalOutcome.Conflict);
        Assert.Single(await repository.ReadHistoryAsync(complaint.Id, default),
            item => item.EventType == GenerateRepairProposal.AuditEventType);
    }

    [Fact]
    public async Task ClosingComplaintWhileProviderIsRunningPreventsSaving()
    {
        var (repository, complaint) = await SetupAsync();
        var provider = new FakeProposer(async _ =>
        {
            await new ChangeComplaintStatus(repository).ExecuteAsync(
                complaint.Id, Guid.NewGuid(), ComplaintStatuses.Resolved, "Se corrigió el enlace.", default);
            return Valid;
        });

        var result = await new GenerateRepairProposal(repository, provider).ExecuteAsync(complaint.Id, Guid.NewGuid(), default);
        Assert.Equal(ProposalOutcome.Conflict, result.Outcome);
        Assert.False(await repository.HasBlockingProposalAsync(complaint.Id, default));
    }

    private static async Task<(InMemoryComplaintStore, Complaint)> SetupAsync(string status = ComplaintStatuses.InProgress)
    {
        var repository = new InMemoryComplaintStore();
        var complaint = Complaint.Receive(Guid.NewGuid(), "Queja", "Curso sin acceso", Description, "Catálogo", null)
            with { Status = status };
        await repository.AddAsync(complaint, new AuditEvent(Guid.NewGuid(), complaint.Id, complaint.ReporterUserId,
            ComplaintStatuses.Received, null, complaint.CreatedAt), default);
        return (repository, complaint);
    }

    private static FakeProposer UnexpectedProvider() => new(_ => throw new InvalidOperationException("Llamada inesperada a Groq."));

    private sealed class FakeProposer(Func<RepairReport, Task<RepairSuggestion?>> propose) : IRepairProposer
    {
        public Task<RepairSuggestion?> ProposeAsync(RepairReport report, CancellationToken cancellationToken) => propose(report);
    }
}
