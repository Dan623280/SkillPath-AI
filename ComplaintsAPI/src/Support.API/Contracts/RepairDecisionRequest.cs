using System.ComponentModel.DataAnnotations;

namespace ComplaintsAPI.Contracts;

public sealed class RepairDecisionRequest
{
    [Required]
    public string Decision { get; init; } = string.Empty;

    public string? Reason { get; init; }
    public string? Operation { get; init; }
    public Guid? TargetCourseId { get; init; }
}
