using System.ComponentModel.DataAnnotations;

namespace ComplaintsAPI.Contracts;

public sealed class ChangeComplaintStatusRequest
{
    [Required]
    public string Status { get; init; } = string.Empty;

    public string? Resolution { get; init; }
}
