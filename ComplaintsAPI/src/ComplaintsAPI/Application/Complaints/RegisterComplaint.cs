using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public sealed class RegisterComplaint(IComplaintRepository repository)
{
    public async Task<RegisterComplaintResult> ExecuteAsync(
        Guid reporterUserId, string kind, string description, Guid? courseId,
        CancellationToken cancellationToken)
    {
        var trimmedDescription = description.Trim();
        var errors = new Dictionary<string, string>();

        if (kind is not ("Queja" or "Reclamo"))
        {
            errors.Add("Kind", "El tipo debe ser Queja o Reclamo.");
        }

        if (trimmedDescription.Length is < 10 or > 1000)
        {
            errors.Add("description", "La descripción debe tener entre 10 y 1000 caracteres.");
        }

        if (courseId == Guid.Empty)
        {
            errors.Add("courseId", "El identificador del curso debe ser un UUID válido.");
        }

        if (errors.Count > 0)
        {
            return new RegisterComplaintResult(null, errors);
        }

        var complaint = Complaint.Receive(reporterUserId, kind, trimmedDescription, courseId);
        var audit = new AuditEvent(Guid.NewGuid(), complaint.Id, reporterUserId, ComplaintStatuses.Received,
            null, complaint.CreatedAt);
        await repository.AddAsync(complaint, audit, cancellationToken);

        return new RegisterComplaintResult(complaint, errors);
    }
}

public sealed record RegisterComplaintResult(
    Complaint? Complaint, IReadOnlyDictionary<string, string> Errors);
