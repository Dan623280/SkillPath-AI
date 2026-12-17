namespace ComplaintsAPI.Application.Complaints;

public interface IComplaintClassifier
{
    Task<ComplaintSuggestion?> ClassifyAsync(string description, CancellationToken cancellationToken);
}

public sealed record ComplaintSuggestion(string Module, string Priority, decimal Confidence, string Summary)
{
    public const int MaximumSummaryLength = 200;

    public static IReadOnlyList<string> Modules { get; } =
        Array.AsReadOnly(new[] { "Identity", "Billing", "Learning", "Assessment", "Tutors", "Support", "Otro" });

    public static IReadOnlyList<string> Priorities { get; } = Array.AsReadOnly(new[] { "Baja", "Media", "Alta" });

    public bool IsValid => Modules.Contains(Module) && Priorities.Contains(Priority)
        && Confidence is >= 0m and <= 1m
        && !string.IsNullOrWhiteSpace(Summary) && Summary.Length <= MaximumSummaryLength;
}
