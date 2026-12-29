using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Domain.Entities;
using Assessment.Domain.Enums;
using Assessment.Domain.Repositories;

namespace Assessment.Application.Services;

public interface IAttemptService
{
    Task<AttemptDto> StartAsync(Guid evaluationId, UserContext user, CancellationToken ct = default);
    Task<AttemptDto> SubmitAsync(Guid attemptId, SubmitAttemptRequest request, UserContext user, CancellationToken ct = default);
    Task<IReadOnlyList<AttemptSummaryDto>> GetMineAsync(Guid? evaluationId, UserContext user, CancellationToken ct = default);
    Task<AttemptDto> GetByIdAsync(Guid attemptId, UserContext user, CancellationToken ct = default);
}

public sealed class AttemptService(
    IEvaluationRepository evaluations,
    IAttemptRepository attempts,
    IUnitOfWork uow,
    ILearningServiceClient learning) : IAttemptService
{
    public async Task<AttemptDto> StartAsync(Guid evaluationId, UserContext user, CancellationToken ct = default)
    {
        if (!user.IsStudent)
            throw new ForbiddenException("Solo un Alumno puede presentar evaluaciones.");

        var evaluation = await evaluations.GetByIdAsync(evaluationId, ct)
            ?? throw new NotFoundException("La evaluación no existe.");
        if (evaluation.Status != EvaluationStatus.Published)
            throw new ConflictException("La evaluación no está disponible (no está publicada).");

        // HU-18: validar inscripción/acceso en Learning antes de iniciar.
        await Guard.EnsureCourseAccessAsync(learning, evaluation.CourseId, user, ct);

        var inProgress = await attempts.GetInProgressAsync(evaluationId, user.UserId, ct);
        var used = await attempts.CountAsync(evaluationId, user.UserId, ct);
        if (inProgress is not null)
        {
            inProgress.Evaluation = evaluation;
            return ToDto(inProgress, used, includeQuestions: true);
        }

        if (used >= evaluation.MaxAttempts)
            throw new ConflictException($"Has alcanzado el máximo de {evaluation.MaxAttempts} intento(s) para esta evaluación.");

        var attempt = new Attempt
        {
            Id = Guid.NewGuid(),
            EvaluationId = evaluation.Id,
            UserId = user.UserId,
            AttemptNumber = used + 1,
            Status = AttemptStatus.InProgress,
            StartedAt = DateTime.UtcNow,
            Evaluation = evaluation
        };
        await attempts.AddAsync(attempt, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(attempt, used + 1, includeQuestions: true);
    }

    public async Task<AttemptDto> SubmitAsync(Guid attemptId, SubmitAttemptRequest request, UserContext user, CancellationToken ct = default)
    {
        var attempt = await LoadOwnAttemptAsync(attemptId, user, allowStaff: false, ct);
        if (attempt.Status != AttemptStatus.InProgress)
            throw new ConflictException("El intento ya fue enviado.");
        var evaluation = attempt.Evaluation ?? throw new InvalidOperationException("Evaluación no cargada.");

        var selections = new Dictionary<Guid, List<Guid>>();
        foreach (var a in request?.Answers ?? new())
        {
            var question = evaluation.Questions.FirstOrDefault(q => q.Id == a.QuestionId)
                ?? throw new ValidationException($"La pregunta {a.QuestionId} no pertenece a la evaluación.");
            var selected = (a.SelectedOptionIds ?? new()).Distinct().ToList();
            if (selected.Any(id => question.Options.All(o => o.Id != id)))
                throw new ValidationException($"Hay opciones que no pertenecen a la pregunta {a.QuestionId}.");
            if (!selections.TryAdd(a.QuestionId, selected))
                throw new ValidationException($"La pregunta {a.QuestionId} fue respondida más de una vez.");
        }

        var result = AttemptGrader.Grade(evaluation, selections);

        attempt.Status = AttemptStatus.Submitted;
        attempt.SubmittedAt = DateTime.UtcNow;
        attempt.Score = result.Score;
        attempt.EarnedPoints = result.EarnedPoints;
        attempt.TotalPoints = result.TotalPoints;
        attempt.Passed = result.Passed;
        attempt.TopicsToReinforce = result.TopicsToReinforce;
        foreach (var g in result.Answers)
        {
            attempt.Answers.Add(new AttemptAnswer
            {
                Id = Guid.NewGuid(),
                AttemptId = attempt.Id,
                QuestionId = g.QuestionId,
                SelectedOptionIds = g.SelectedOptionIds,
                IsCorrect = g.IsCorrect,
                PointsAwarded = g.PointsAwarded
            });
        }

        await uow.SaveChangesAsync(ct);
        var used = await attempts.CountAsync(evaluation.Id, user.UserId, ct);
        return ToDto(attempt, used, includeQuestions: false);
    }

    public async Task<IReadOnlyList<AttemptSummaryDto>> GetMineAsync(Guid? evaluationId, UserContext user, CancellationToken ct = default)
    {
        // Aislamiento: siempre filtrado por el sub del token.
        var list = await attempts.ListByUserAsync(user.UserId, evaluationId, ct);
        return list.OrderByDescending(a => a.StartedAt).Select(Mapper.ToSummary).ToList();
    }

    public async Task<AttemptDto> GetByIdAsync(Guid attemptId, UserContext user, CancellationToken ct = default)
    {
        var attempt = await LoadOwnAttemptAsync(attemptId, user, allowStaff: true, ct);
        var used = await attempts.CountAsync(attempt.EvaluationId, attempt.UserId, ct);
        return ToDto(attempt, used, includeQuestions: false);
    }

    /// <summary>
    /// Devuelve 404 (no 403) cuando el intento es de otro usuario para no revelar su existencia.
    /// </summary>
    private async Task<Attempt> LoadOwnAttemptAsync(Guid attemptId, UserContext user, bool allowStaff, CancellationToken ct)
    {
        var attempt = await attempts.GetByIdAsync(attemptId, ct);
        if (attempt is null || (attempt.UserId != user.UserId && !(allowStaff && user.IsStaff)))
            throw new NotFoundException("El intento no existe.");
        return attempt;
    }

    private static AttemptDto ToDto(Attempt a, int attemptsUsed, bool includeQuestions)
    {
        var e = a.Evaluation!;
        var remaining = Math.Max(0, e.MaxAttempts - attemptsUsed);
        var submitted = a.Status == AttemptStatus.Submitted;

        List<AttemptAnswerDto>? answers = null;
        if (submitted)
        {
            answers = a.Answers.Select(x =>
            {
                var q = e.Questions.FirstOrDefault(q => q.Id == x.QuestionId);
                return new AttemptAnswerDto(x.QuestionId, q?.Text ?? string.Empty, q?.Topic,
                    x.SelectedOptionIds.ToList(), x.IsCorrect, x.PointsAwarded);
            }).ToList();
        }

        return new AttemptDto(
            a.Id, a.EvaluationId, a.AttemptNumber, a.Status, a.StartedAt, a.SubmittedAt,
            a.Score, a.EarnedPoints, a.TotalPoints, a.Passed, e.PassingScore,
            a.TopicsToReinforce.ToList(), e.MaxAttempts, remaining,
            CanRetry: submitted && remaining > 0 && e.Status == EvaluationStatus.Published,
            Questions: includeQuestions
                ? e.Questions.OrderBy(q => q.Order).Select(q => Mapper.ToDto(q, revealCorrect: false)).ToList()
                : null,
            Answers: answers);
    }
}
