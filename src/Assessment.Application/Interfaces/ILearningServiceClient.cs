using Assessment.Application.Common;

namespace Assessment.Application.Interfaces;

public sealed record CourseAccessDto(Guid CourseId, bool Enrolled, bool Allowed);

/// <summary>Datos mínimos de una lección en Learning. <c>CourseId</c> puede venir nulo si Learning no lo expone.</summary>
public sealed record LessonInfoDto(Guid Id, Guid? CourseId, Guid? ModuleId);

/// <summary>
/// Cliente hacia el microservicio Learning (http://learning-api:5003).
/// Implementaciones: <c>LearningHttpClient</c> (real) y <c>MockLearningClient</c> (desarrollo local).
/// Las implementaciones lanzan <see cref="Exceptions.ServiceUnavailableException"/> si Learning no responde.
/// </summary>
public interface ILearningServiceClient
{
    /// <summary>GET /api/courses/{id}/access. Devuelve <c>null</c> si el curso no existe.</summary>
    Task<CourseAccessDto?> GetCourseAccessAsync(Guid courseId, string? bearerToken, CancellationToken ct = default);

    /// <summary>GET /api/lessons/{id}. Devuelve <c>null</c> si la lección no existe.</summary>
    Task<LessonInfoDto?> GetLessonAsync(Guid lessonId, string? bearerToken, CancellationToken ct = default);
}
