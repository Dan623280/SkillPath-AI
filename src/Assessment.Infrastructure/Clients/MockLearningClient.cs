using Assessment.Application.Interfaces;
using Microsoft.Extensions.Options;

namespace Assessment.Infrastructure.Clients;

/// <summary>Configuración del mock (sección <c>Services:Learning:Mock</c>).</summary>
public sealed class MockLearningOptions
{
    /// <summary>Resultado de <c>allowed</c>/<c>enrolled</c> para cursos no listados explícitamente.</summary>
    public bool DefaultAllowed { get; set; } = true;
    /// <summary>Cursos para los que el mock responde allowed=false.</summary>
    public List<Guid> DeniedCourseIds { get; set; } = new();
    /// <summary>Cursos que el mock considera inexistentes (404).</summary>
    public List<Guid> UnknownCourseIds { get; set; } = new();
    /// <summary>Lecciones inexistentes (404).</summary>
    public List<Guid> UnknownLessonIds { get; set; } = new();
    /// <summary>Curso que devuelve el mock para cualquier lección.</summary>
    public Guid LessonCourseId { get; set; } = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
}

/// <summary>Sustituto local de Learning para desarrollar/probar mientras el servicio real no esté listo.</summary>
public sealed class MockLearningClient(IOptions<MockLearningOptions> options) : ILearningServiceClient
{
    private readonly MockLearningOptions _o = options.Value;

    public Task<CourseAccessDto?> GetCourseAccessAsync(Guid courseId, string? bearerToken, CancellationToken ct = default)
    {
        if (_o.UnknownCourseIds.Contains(courseId)) return Task.FromResult<CourseAccessDto?>(null);
        var allowed = _o.DefaultAllowed && !_o.DeniedCourseIds.Contains(courseId);
        return Task.FromResult<CourseAccessDto?>(new CourseAccessDto(courseId, allowed, allowed));
    }

    public Task<LessonInfoDto?> GetLessonAsync(Guid lessonId, string? bearerToken, CancellationToken ct = default)
    {
        if (_o.UnknownLessonIds.Contains(lessonId)) return Task.FromResult<LessonInfoDto?>(null);
        return Task.FromResult<LessonInfoDto?>(new LessonInfoDto(lessonId, _o.LessonCourseId, null));
    }
}
