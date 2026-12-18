namespace ComplaintsAPI.Application.Complaints;

public sealed record RepairReport(string? Title, string? AffectedFunctionality, string Description);

public sealed record RepairSuggestion(string Diagnosis, string Proposal, string Scope, string Risk, string Evidence);

public interface IRepairProposer
{
    Task<RepairSuggestion?> ProposeAsync(RepairReport report, CancellationToken cancellationToken);
}
