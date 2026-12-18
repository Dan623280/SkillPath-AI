using System.Text.Json;

namespace ComplaintsAPI.Domain.Complaints;

public static class RepairOperations
{
    public const string DetachCourse = "desvincular-curso-incidencia";
    public const string Verified = "Verificada";
    public const string ManualReview = "Revisión manual";
    public const string VerifiedResolution = "Se retiró de la incidencia la asociación al curso incorrecto.";

    public static bool IsAuthorized(RepairProposal proposal, RepairApproval? approval) =>
        proposal.Status == RepairProposal.Approved &&
        approval is { Decision: RepairProposal.Approved, Operation: DetachCourse, TargetCourseId: not null }
        && approval.TargetCourseId != Guid.Empty;

    public static string DescribeResolution(string? context) =>
        string.IsNullOrEmpty(context) ? VerifiedResolution : $"{VerifiedResolution}\n\n{context}";

    public static string Snapshot(Complaint complaint) =>
        JsonSerializer.Serialize(new { courseId = complaint.CourseId, status = complaint.Status });
}
