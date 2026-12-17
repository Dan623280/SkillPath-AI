using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public sealed class RegisterComplaint(IComplaintRepository repository, IComplaintClassifier? classifier = null)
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

        if (classifier is not null)
        {
            complaint = await ApplyAutomaticClassificationAsync(complaint, classifier, cancellationToken);
        }

        return new RegisterComplaintResult(complaint, errors);
    }

    private async Task<Complaint> ApplyAutomaticClassificationAsync(
        Complaint complaint, IComplaintClassifier activeClassifier, CancellationToken cancellationToken)
    {
        var suggestion = await activeClassifier.ClassifyAsync(complaint.Description, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var classification = suggestion is { IsValid: true }
            ? new Classification(Guid.NewGuid(), complaint.Id, suggestion.Module, complaint.Kind,
                suggestion.Priority, decimal.Round(suggestion.Confidence, 4, MidpointRounding.ToZero), null, now, suggestion.Summary)
            : null;
        var status = ComplaintStatuses.AfterClassification(classification);
        var details = classification is null
            ? "Groq no devolvió una clasificación válida."
            : FormattableString.Invariant(
                $"Sugerencia de IA. Módulo: {classification.Module}. Prioridad: {classification.Priority}. Confianza: {classification.Confidence:0.00}. Resumen: {classification.Summary}");
        var audit = new AuditEvent(Guid.NewGuid(), complaint.Id, null, status, details, now);

        var saved = await repository.SaveClassificationAsync(classification, complaint.Status, audit, cancellationToken);
        if (saved is not null)
        {
            return complaint with { Status = saved.Status };
        }

        // Una clasificación manual puede haberse guardado mientras respondía Groq.
        return await repository.FindAsync(complaint.Id, complaint.ReporterUserId, cancellationToken) ?? complaint;
    }
}

public sealed record RegisterComplaintResult(
    Complaint? Complaint, IReadOnlyDictionary<string, string> Errors);
