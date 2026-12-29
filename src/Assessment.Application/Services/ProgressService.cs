using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Domain.Entities;
using Assessment.Domain.Repositories;

namespace Assessment.Application.Services;

public sealed record CompleteLessonResult(LessonProgressDto Progress, bool Created);

public interface IProgressService
{
    Task<CompleteLessonResult> CompleteLessonAsync(Guid lessonId, CompleteLessonRequest? request, UserContext user, CancellationToken ct = default);
    Task<MyProgressDto> GetMyProgressAsync(UserContext user, CancellationToken ct = default);
    Task<CourseProgressDto> GetCourseProgressAsync(Guid courseId, UserContext user, CancellationToken ct = default);
    Task<CompletionRuleDto> SetCompletionRuleAsync(Guid moduleId, SetCompletionRuleRequest request, UserContext user, CancellationToken ct = default);
    Task<ApprovalStatusDto> GetApprovalStatusAsync(Guid moduleId, UserContext user, CancellationToken ct = default);
}

/// <summary>
/// El progreso pertenece al usuario (sub) y es independiente del plan de Billing:
/// nunca se consulta ni se borra por cambios de suscripción.
/// </summary>
public sealed class ProgressService(
    IProgressRepository progress,
    IEvaluationRepository evaluations,
    IAttemptRepository attempts,
    IUnitOfWork uow,
    ILearningServiceClient learning) : IProgressService
{
    public async Task<CompleteLessonResult> CompleteLessonAsync(Guid lessonId, CompleteLessonRequest? request, UserContext user, CancellationToken ct = default)
    {
        if (lessonId == Guid.Empty) throw new ValidationException("Identificador de lección inválido.");

        var lesson = await learning.GetLessonAsync(lessonId, user.AccessToken, ct)
            ?? throw new NotFoundException("La lección no existe en Learning.");
        var courseId = lesson.CourseId ?? request?.CourseId
            ?? throw new ValidationException("No se pudo determinar el curso de la lección; envíe 'courseId'.");

        await Guard.EnsureCourseAccessAsync(learning, courseId, user, ct);

        var existing = await progress.GetLessonProgressAsync(user.UserId, lessonId, ct);
        if (existing is not null)
            return new CompleteLessonResult(ToDto(existing), Created: false);

        var entity = new LessonProgress
        {
            Id = Guid.NewGuid(),
            UserId = user.UserId,
            CourseId = courseId,
            LessonId = lessonId,
            CompletedAt = DateTime.UtcNow
        };
        if (await progress.TryAddLessonProgressAsync(entity, ct))
            return new CompleteLessonResult(ToDto(entity), Created: true);

        // Carrera: otra petición lo insertó primero (índice único user_id + lesson_id).
        existing = await progress.GetLessonProgressAsync(user.UserId, lessonId, ct) ?? entity;
        return new CompleteLessonResult(ToDto(existing), Created: false);
    }

    public async Task<MyProgressDto> GetMyProgressAsync(UserContext user, CancellationToken ct = default)
    {
        var lessons = await progress.ListLessonProgressAsync(user.UserId, null, ct);
        var userAttempts = await attempts.ListByUserAsync(user.UserId, null, ct);
        var courseIds = lessons.Select(l => l.CourseId)
            .Concat(userAttempts.Where(a => a.Evaluation is not null).Select(a => a.Evaluation!.CourseId))
            .Distinct().ToList();

        var courses = new List<CourseProgressDto>();
        foreach (var id in courseIds)
            courses.Add(await BuildCourseProgressAsync(id, user, ct));
        return new MyProgressDto(user.UserId, courses);
    }

    public Task<CourseProgressDto> GetCourseProgressAsync(Guid courseId, UserContext user, CancellationToken ct = default)
        => BuildCourseProgressAsync(courseId, user, ct);

    public async Task<CompletionRuleDto> SetCompletionRuleAsync(Guid moduleId, SetCompletionRuleRequest r, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);
        if (moduleId == Guid.Empty || r.CourseId == Guid.Empty)
            throw new ValidationException("'moduleId' y 'courseId' son obligatorios.");
        Guard.ScoreRange(r.MinimumScore, "minimumScore");
        var lessonIds = (r.RequiredLessonIds ?? new()).Distinct().ToList();
        var evaluationIds = (r.RequiredEvaluationIds ?? new()).Distinct().ToList();
        if (lessonIds.Count == 0 && evaluationIds.Count == 0)
            throw new ValidationException("Debe exigir al menos una lección o una evaluación.");

        var rule = await progress.GetRuleByModuleAsync(moduleId, ct);
        if (rule is null)
        {
            rule = new ModuleCompletionRule { Id = Guid.NewGuid(), ModuleId = moduleId };
            await progress.AddRuleAsync(rule, ct);
        }
        else if (rule.CourseId != r.CourseId)
        {
            throw new ConflictException("El módulo ya tiene una regla asociada a otro curso.");
        }

        rule.CourseId = r.CourseId;
        rule.RequiredLessonIds = lessonIds;
        rule.RequiredEvaluationIds = evaluationIds;
        rule.MinimumScore = r.MinimumScore;
        rule.UpdatedBy = user.UserId;
        rule.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Mapper.ToDto(rule);
    }

    public async Task<ApprovalStatusDto> GetApprovalStatusAsync(Guid moduleId, UserContext user, CancellationToken ct = default)
    {
        var rule = await progress.GetRuleByModuleAsync(moduleId, ct)
            ?? throw new NotFoundException("El módulo no tiene regla de aprobación configurada.");
        return await EvaluateRuleAsync(rule, user.UserId, ct);
    }

    // ---------------------------------------------------------------

    private async Task<ApprovalStatusDto> EvaluateRuleAsync(ModuleCompletionRule rule, Guid userId, CancellationToken ct)
    {
        var done = (await progress.ListLessonProgressAsync(userId, rule.CourseId, ct)).Select(l => l.LessonId).ToHashSet();
        var pending = rule.RequiredLessonIds.Where(l => !done.Contains(l)).ToList();

        var best = rule.RequiredEvaluationIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : (await attempts.GetBestScoresAsync(userId, rule.RequiredEvaluationIds, ct))
                .ToDictionary(k => k.Key, v => v.Value);
        var reqs = rule.RequiredEvaluationIds.Select(id =>
        {
            decimal? score = best.TryGetValue(id, out var s) ? s : null;
            return new EvaluationRequirementDto(id, score, score.HasValue && score.Value >= rule.MinimumScore);
        }).ToList();

        var approved = pending.Count == 0 && reqs.All(r => r.Met);
        var completion = await progress.GetCompletionAsync(userId, rule.ModuleId, ct);
        if (approved && completion is null)
        {
            completion = new ModuleCompletion
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                CourseId = rule.CourseId,
                ModuleId = rule.ModuleId,
                CompletedAt = DateTime.UtcNow
            };
            await progress.AddCompletionAsync(completion, ct);
            await uow.SaveChangesAsync(ct);
        }

        // La aprobación registrada se conserva aunque cambien las reglas posteriormente.
        return new ApprovalStatusDto(rule.ModuleId, rule.CourseId, approved || completion is not null,
            rule.MinimumScore, pending, reqs, completion?.CompletedAt);
    }

    /// <summary>
    /// % de avance = (lecciones completadas + evaluaciones aprobadas) / (lecciones y evaluaciones rastreadas),
    /// donde se rastrean las lecciones exigidas por reglas de módulo, las evaluaciones publicadas del curso
    /// y todo lo ya completado/aprobado por el usuario.
    /// </summary>
    private async Task<CourseProgressDto> BuildCourseProgressAsync(Guid courseId, UserContext user, CancellationToken ct)
    {
        var lessons = await progress.ListLessonProgressAsync(user.UserId, courseId, ct);
        var rules = await progress.ListRulesByCourseAsync(courseId, ct);
        var published = (await evaluations.ListByCourseAsync(courseId, onlyPublished: true, ct)).Select(e => e.Id).ToList();
        var passed = (await attempts.GetPassedEvaluationIdsAsync(user.UserId, courseId, ct)).ToHashSet();

        var completedIds = lessons.Select(l => l.LessonId).Distinct().ToList();
        var trackedLessons = rules.SelectMany(r => r.RequiredLessonIds).Concat(completedIds).Distinct().Count();
        var trackedEvaluations = published.Concat(passed).Distinct().Count();
        var total = trackedLessons + trackedEvaluations;
        var percent = total == 0 ? 0m : Math.Round((completedIds.Count + passed.Count) / (decimal)total * 100m, 2);

        var approvedModules = 0;
        foreach (var rule in rules)
            if ((await EvaluateRuleAsync(rule, user.UserId, ct)).Approved) approvedModules++;

        var attemptsInCourse = (await attempts.ListByUserAsync(user.UserId, null, ct))
            .Where(a => a.Evaluation?.CourseId == courseId && a.SubmittedAt.HasValue)
            .Select(a => a.SubmittedAt!.Value);
        DateTime? last = lessons.Select(l => (DateTime?)l.CompletedAt).Concat(attemptsInCourse.Select(d => (DateTime?)d)).Max();

        return new CourseProgressDto(courseId, completedIds.Count, completedIds, published.Count, passed.Count,
            rules.Count, approvedModules, percent, last);
    }

    private static LessonProgressDto ToDto(LessonProgress p) => new(p.Id, p.CourseId, p.LessonId, p.CompletedAt);
}
