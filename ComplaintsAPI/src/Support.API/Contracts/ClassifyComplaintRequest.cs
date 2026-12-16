using System.ComponentModel.DataAnnotations;

namespace ComplaintsAPI.Contracts;

public sealed class ClassifyComplaintRequest
{
    [Required]
    public string Module { get; init; } = string.Empty;

    [Required]
    public string Priority { get; init; } = string.Empty;
}
