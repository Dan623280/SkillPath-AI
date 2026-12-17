using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;

namespace Assessment.Application.Common;

public static class Roles
{
    public const string Alumno = "Alumno";
    public const string Profesor = "Profesor";
    public const string Administrador = "Administrador";
}

/// <summary>Usuario autenticado. <c>UserId</c> proviene siempre del claim <c>sub</c> del JWT.</summary>
public sealed record UserContext(Guid UserId, string Role, string? AccessToken = null)
{
    public bool IsAdmin => Role == Roles.Administrador;
    public bool IsStaff => Role == Roles.Profesor || Role == Roles.Administrador;
    public bool IsStudent => Role == Roles.Alumno;
}

internal static class Guard
{
    public static void RequireStaff(UserContext user)
    {
        if (!user.IsStaff)
            throw new ForbiddenException("Solo Profesor o Administrador pueden realizar esta acción.");
    }

    public static void RequireOwnerOrAdmin(Guid ownerId, UserContext user)
    {
        if (!user.IsAdmin && user.UserId != ownerId)
            throw new ForbiddenException("Solo el autor o un Administrador puede modificar este recurso.");
    }

    /// <summary>Valida inscripción/acceso al curso en Learning (GET /api/courses/{id}/access).</summary>
    public static async Task EnsureCourseAccessAsync(
        ILearningServiceClient learning, Guid courseId, UserContext user, CancellationToken ct)
    {
        var access = await learning.GetCourseAccessAsync(courseId, user.AccessToken, ct);
        if (access is null)
            throw new NotFoundException("El curso no existe.");
        if (!access.Allowed)
            throw new ForbiddenException("No tienes acceso a este curso (inscripción no vigente).");
    }

    public static async Task EnsureLessonExistsAsync(
        ILearningServiceClient learning, Guid lessonId, UserContext user, CancellationToken ct)
    {
        if (await learning.GetLessonAsync(lessonId, user.AccessToken, ct) is null)
            throw new NotFoundException("La lección indicada no existe en Learning.");
    }

    public static string Required(string? value, string field, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ValidationException($"El campo '{field}' es obligatorio.");
        value = value.Trim();
        if (value.Length > maxLength)
            throw new ValidationException($"El campo '{field}' no puede superar {maxLength} caracteres.");
        return value;
    }

    public static void ScoreRange(decimal value, string field)
    {
        if (value < 0 || value > 100)
            throw new ValidationException($"El campo '{field}' debe estar entre 0 y 100.");
    }
}
