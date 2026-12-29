using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Domain.Entities;
using Assessment.Domain.Repositories;

namespace Assessment.Application.Services;

public interface IFeedbackService
{
    Task<FeedbackDto> CreateAsync(CreateFeedbackRequest request, UserContext user, CancellationToken ct = default);
    Task<IReadOnlyList<FeedbackDto>> GetForAttemptAsync(Guid attemptId, UserContext user, CancellationToken ct = default);
    Task<IReadOnlyList<FeedbackDto>> GetForSubmissionAsync(Guid submissionId, UserContext user, CancellationToken ct = default);
}

/// <summary>
/// Retroalimentación { strengths, improvements, nextSteps }. Tutors (IA) o un docente la registran;
/// este servicio nunca modifica notas ni permisos.
/// </summary>
public sealed class FeedbackService(
    IFeedbackRepository feedback,
    IAttemptRepository attempts,
    IChallengeRepository challenges,
    IUnderstandingCheckRepository checks,
    IUnitOfWork uow) : IFeedbackService
{
    public async Task<FeedbackDto> CreateAsync(CreateFeedbackRequest r, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);

        var targets = new[] { r.AttemptId.HasValue, r.SubmissionId.HasValue, r.UnderstandingCheckId.HasValue }.Count(x => x);
        if (targets != 1)
            throw new ValidationException("Indique exactamente un destino: attemptId, submissionId o understandingCheckId.");

        var strengths = Clean(r.Strengths);
        var improvements = Clean(r.Improvements);
        var nextSteps = Clean(r.NextSteps);
        if (strengths.Count + improvements.Count + nextSteps.Count == 0)
            throw new ValidationException("Debe incluir al menos un elemento en strengths, improvements o nextSteps.");

        Guid recipient;
        if (r.AttemptId.HasValue)
        {
            var attempt = await attempts.GetByIdAsync(r.AttemptId.Value, ct)
                ?? throw new NotFoundException("El intento no existe.");
            recipient = attempt.UserId;
        }
        else if (r.SubmissionId.HasValue)
        {
            var submission = await challenges.GetSubmissionByIdAsync(r.SubmissionId.Value, ct)
                ?? throw new NotFoundException("La entrega no existe.");
            recipient = submission.UserId;
        }
        else
        {
            if (!r.UnderstandingCheckResponseId.HasValue)
                throw new ValidationException("Con understandingCheckId debe indicar también understandingCheckResponseId.");
            var check = await checks.GetByIdAsync(r.UnderstandingCheckId!.Value, ct)
                ?? throw new NotFoundException("La evaluación de comprensión no existe.");
            var response = await checks.GetResponseByIdAsync(r.UnderstandingCheckResponseId.Value, ct);
            if (response is null || response.UnderstandingCheckId != check.Id)
                throw new NotFoundException("La respuesta indicada no existe para esa evaluación de comprensión.");
            recipient = response.UserId;
        }

        var entry = new FeedbackEntry
        {
            Id = Guid.NewGuid(),
            UserId = recipient,
            AttemptId = r.AttemptId,
            SubmissionId = r.SubmissionId,
            UnderstandingCheckId = r.UnderstandingCheckId,
            UnderstandingCheckResponseId = r.UnderstandingCheckResponseId,
            Strengths = strengths,
            Improvements = improvements,
            NextSteps = nextSteps,
            CreatedBy = user.UserId,
            CreatedAt = DateTime.UtcNow
        };
        await feedback.AddAsync(entry, ct);
        await uow.SaveChangesAsync(ct);
        return Mapper.ToDto(entry);
    }

    public async Task<IReadOnlyList<FeedbackDto>> GetForAttemptAsync(Guid attemptId, UserContext user, CancellationToken ct = default)
    {
        var attempt = await attempts.GetByIdAsync(attemptId, ct);
        if (attempt is null || (attempt.UserId != user.UserId && !user.IsStaff))
            throw new NotFoundException("El intento no existe.");
        var list = await feedback.ListByAttemptAsync(attemptId, ct);
        return list.Select(Mapper.ToDto).ToList();
    }

    public async Task<IReadOnlyList<FeedbackDto>> GetForSubmissionAsync(Guid submissionId, UserContext user, CancellationToken ct = default)
    {
        var submission = await challenges.GetSubmissionByIdAsync(submissionId, ct);
        if (submission is null || (submission.UserId != user.UserId && !user.IsStaff))
            throw new NotFoundException("La entrega no existe.");
        var list = await feedback.ListBySubmissionAsync(submissionId, ct);
        return list.Select(Mapper.ToDto).ToList();
    }

    private static List<string> Clean(List<string>? items) =>
        (items ?? new()).Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()).ToList();
}
