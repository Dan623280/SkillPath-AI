using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Domain.Entities;
using Assessment.Domain.Enums;
using Assessment.Domain.Repositories;

namespace Assessment.Application.Services;

public interface IChallengeService
{
    Task<ChallengeDto> CreateAsync(CreateChallengeRequest request, UserContext user, CancellationToken ct = default);
    Task<IReadOnlyList<ChallengeDto>> GetByCourseAsync(Guid courseId, UserContext user, CancellationToken ct = default);
    Task<SubmissionDto> SubmitAsync(Guid challengeId, CreateSubmissionRequest request, UserContext user, CancellationToken ct = default);
    Task<IReadOnlyList<SubmissionDto>> GetMySubmissionsAsync(Guid? challengeId, UserContext user, CancellationToken ct = default);
    Task<IReadOnlyList<SubmissionDto>> GetChallengeSubmissionsAsync(Guid challengeId, UserContext user, CancellationToken ct = default);
    Task<SubmissionDto> EvaluateAsync(Guid submissionId, EvaluateSubmissionRequest request, UserContext user, CancellationToken ct = default);
}

public sealed class ChallengeService(
    IChallengeRepository challenges,
    IUnitOfWork uow,
    ILearningServiceClient learning) : IChallengeService
{
    public async Task<ChallengeDto> CreateAsync(CreateChallengeRequest r, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);
        if (r.CourseId == Guid.Empty) throw new ValidationException("El campo 'courseId' es obligatorio.");
        var title = Guard.Required(r.Title, "title", 200);
        var instructions = Guard.Required(r.Instructions, "instructions", 10000);
        Guard.ScoreRange(r.PassingScore, "passingScore");

        var criteria = r.EvaluationCriteria ?? new();
        if (criteria.Count == 0)
            throw new ValidationException("Debe definir al menos un criterio de evaluación.");
        if (criteria.Any(c => c.MaxPoints <= 0))
            throw new ValidationException("Cada criterio debe tener 'maxPoints' mayor que 0.");
        var names = criteria.Select(c => Guard.Required(c.Name, "evaluationCriteria.name", 200)).ToList();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
            throw new ValidationException("Los nombres de criterios no pueden repetirse.");

        var status = r.Status ?? ChallengeStatus.Published;
        if (!Enum.IsDefined(status)) throw new ValidationException("Estado inválido.");
        if (r.LessonId.HasValue)
            await Guard.EnsureLessonExistsAsync(learning, r.LessonId.Value, user, ct);

        var now = DateTime.UtcNow;
        var challenge = new Challenge
        {
            Id = Guid.NewGuid(),
            CourseId = r.CourseId,
            ModuleId = r.ModuleId,
            LessonId = r.LessonId,
            Title = title,
            Description = r.Description?.Trim(),
            Instructions = instructions,
            Objectives = (r.Objectives ?? new()).Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim()).ToList(),
            EvaluationCriteria = criteria.Select((c, i) => new ChallengeCriterion
            {
                Name = names[i],
                Description = c.Description?.Trim(),
                MaxPoints = c.MaxPoints
            }).ToList(),
            PassingScore = r.PassingScore,
            Status = status,
            CreatedBy = user.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        await challenges.AddAsync(challenge, ct);
        await uow.SaveChangesAsync(ct);
        return Mapper.ToDto(challenge);
    }

    public async Task<IReadOnlyList<ChallengeDto>> GetByCourseAsync(Guid courseId, UserContext user, CancellationToken ct = default)
    {
        if (!user.IsStaff)
            await Guard.EnsureCourseAccessAsync(learning, courseId, user, ct);
        var list = await challenges.ListByCourseAsync(courseId, onlyPublished: !user.IsStaff, ct);
        return list.Select(Mapper.ToDto).ToList();
    }

    public async Task<SubmissionDto> SubmitAsync(Guid challengeId, CreateSubmissionRequest r, UserContext user, CancellationToken ct = default)
    {
        if (!user.IsStudent)
            throw new ForbiddenException("Solo un Alumno puede registrar entregas.");
        var challenge = await challenges.GetByIdAsync(challengeId, ct)
            ?? throw new NotFoundException("El reto no existe.");
        if (challenge.Status != ChallengeStatus.Published)
            throw new ConflictException("El reto no está disponible.");

        var content = string.IsNullOrWhiteSpace(r.Content) ? null : r.Content.Trim();
        var url = string.IsNullOrWhiteSpace(r.Url) ? null : r.Url.Trim();
        if (content is null && url is null)
            throw new ValidationException("Debe enviar 'content' o 'url'.");
        if (content is { Length: > 20000 })
            throw new ValidationException("'content' no puede superar 20000 caracteres.");
        if (url is not null && (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
            throw new ValidationException("'url' debe ser una URL http(s) válida.");

        await Guard.EnsureCourseAccessAsync(learning, challenge.CourseId, user, ct);

        var submission = new Submission
        {
            Id = Guid.NewGuid(),
            ChallengeId = challenge.Id,
            UserId = user.UserId,
            Content = content,
            Url = url,
            Status = SubmissionStatus.Pending,
            SubmittedAt = DateTime.UtcNow
        };
        await challenges.AddSubmissionAsync(submission, ct);
        await uow.SaveChangesAsync(ct);
        return Mapper.ToDto(submission);
    }

    public async Task<IReadOnlyList<SubmissionDto>> GetMySubmissionsAsync(Guid? challengeId, UserContext user, CancellationToken ct = default)
    {
        var list = await challenges.ListSubmissionsByUserAsync(user.UserId, challengeId, ct);
        return list.OrderByDescending(s => s.SubmittedAt).Select(Mapper.ToDto).ToList();
    }

    public async Task<IReadOnlyList<SubmissionDto>> GetChallengeSubmissionsAsync(Guid challengeId, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);
        _ = await challenges.GetByIdAsync(challengeId, ct) ?? throw new NotFoundException("El reto no existe.");
        var list = await challenges.ListSubmissionsByChallengeAsync(challengeId, ct);
        return list.Select(Mapper.ToDto).ToList();
    }

    public async Task<SubmissionDto> EvaluateAsync(Guid submissionId, EvaluateSubmissionRequest r, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);
        var submission = await challenges.GetSubmissionByIdAsync(submissionId, ct)
            ?? throw new NotFoundException("La entrega no existe.");
        var challenge = submission.Challenge ?? await challenges.GetByIdAsync(submission.ChallengeId, ct)
            ?? throw new NotFoundException("El reto no existe.");
        Guard.RequireOwnerOrAdmin(challenge.CreatedBy, user);

        var scores = r.Scores ?? new();
        if (scores.Count != challenge.EvaluationCriteria.Count
            || scores.Select(s => s.Name.Trim().ToLowerInvariant()).Distinct().Count() != scores.Count)
            throw new ValidationException("Debe calificar exactamente cada criterio del reto una sola vez.");

        var applied = new List<CriterionScore>();
        foreach (var criterion in challenge.EvaluationCriteria)
        {
            var s = scores.FirstOrDefault(x => string.Equals(x.Name?.Trim(), criterion.Name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ValidationException($"Falta la calificación del criterio '{criterion.Name}'.");
            if (s.Points < 0 || s.Points > criterion.MaxPoints)
                throw new ValidationException($"Los puntos del criterio '{criterion.Name}' deben estar entre 0 y {criterion.MaxPoints}.");
            applied.Add(new CriterionScore { Name = criterion.Name, Points = s.Points });
        }

        var max = challenge.EvaluationCriteria.Sum(c => c.MaxPoints);
        var score = Math.Round(applied.Sum(a => a.Points) / max * 100m, 2);

        submission.CriteriaScores = applied;
        submission.Score = score;
        submission.Passed = score >= challenge.PassingScore;
        submission.Status = SubmissionStatus.Evaluated;
        submission.EvaluatorComment = r.Comment?.Trim();
        submission.EvaluatedBy = user.UserId;
        submission.EvaluatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Mapper.ToDto(submission);
    }
}
