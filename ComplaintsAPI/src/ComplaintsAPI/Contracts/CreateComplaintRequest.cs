using System.ComponentModel.DataAnnotations;

namespace ComplaintsAPI.Contracts;

public sealed class CreateComplaintRequest
{
    [Required(ErrorMessage = "Selecciona el tipo de solicitud.")]
    public string Kind { get; init; } = string.Empty;

    [Required(ErrorMessage = "Describe el problema.")]
    public string Description { get; init; } = string.Empty;

    public Guid? CourseId { get; init; }
}
